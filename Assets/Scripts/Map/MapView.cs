using System;
using System.Collections.Generic;
using Mothlight.Core;
using Mothlight.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mothlight.Map
{
    public class MapView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private const int MaxTileZoom = 19;
        private const float MouseWheelStep = 0.0025f;
        private const int MaxActiveTiles = 90;

        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform content;
        [SerializeField] private RectTransform tileLayer;
        [SerializeField] private MapTileProvider tileProvider;
        [SerializeField] private Material tileMaterial;

        [Header("Масштаб")]
        [SerializeField] private float zoom = 17f;
        [SerializeField] private float minZoom = 14f;
        [SerializeField] private float maxZoom = 19.5f;
        [SerializeField] private float tileDisplaySize = 384f;
        [Tooltip("Сколько тайлов догружать за краем экрана.")]
        [SerializeField] private int marginTiles = 1;
        [Tooltip("Плавность зума кнопками: чем больше, тем быстрее.")]
        [SerializeField] private float zoomSharpness = 12f;

        [Header("Прокрутка")]
        [Tooltip("Как быстро затухает инерция после броска, 1/с.")]
        [SerializeField] private float inertiaDecay = 4.5f;
        [SerializeField] private float inertiaStopSpeed = 12f;
        [SerializeField] private float reOriginTiles = 3f;

        [Header("Подкраска по времени суток")]
        [SerializeField] private Color dayTint = new(0.96f, 0.95f, 0.92f, 1f);
        [SerializeField] private Color nightTint = new(0.34f, 0.40f, 0.62f, 1f);
        [SerializeField] private Color twilightTint = new(0.90f, 0.58f, 0.60f, 1f);
        [Range(0f, 1f)]
        [SerializeField] private float twilightStrength = 0.45f;

        [Header("Фон без сети")]
        [SerializeField] private Color fallbackBackground = new(0.07f, 0.08f, 0.14f, 1f);
        [SerializeField] private Color fallbackGrid = new(0.12f, 0.14f, 0.24f, 1f);
        [SerializeField] private int fallbackGridStep = 32;

        private sealed class TileView
        {
            public RawImage Image;
            public int Zoom;
            public int X;
            public int Y;
            public long Key;
            public bool Loaded;
        }

        private readonly Dictionary<long, TileView> activeTiles = new();
        private readonly HashSet<long> neededKeys = new();
        private readonly List<TileView> releaseBuffer = new();
        private readonly Stack<RawImage> pool = new();

        private Texture2D fallbackTexture;
        private Color currentTint;
        private Canvas rootCanvas;
        private GeoCoordinate center;
        private GeoCoordinate origin;
        private double originPixelX;
        private double originPixelY;
        private bool hasCenter;
        private float zoomTarget;
        private bool smoothZoom;
        private int tileZoom;
        private int rangeMinX = int.MinValue;
        private int rangeMaxX;
        private int rangeMinY;
        private int rangeMaxY;
        private int rangeZoom = -1;

        private bool dragging;
        private int activeDragPointerId = int.MinValue;
        private bool pinching;
        private bool isUpdatingTiles;
        private Vector2 velocity;
        private float lastPinchDistance;

        public event Action Panned;

        public event Action<GeoCoordinate> Tapped;

        public event Action ViewChanged;

        public bool ZoomAroundCenter { get; set; } = true;

        public float Zoom => zoom;
        public GeoCoordinate Center => center;

        private float PixelScale => tileDisplaySize / WebMercator.TileSize;

        private void Awake()
        {
            rootCanvas = GetComponentInParent<Canvas>().rootCanvas;
            fallbackTexture = CreateFallbackTexture();
            zoom = Mathf.Clamp(zoom, minZoom, maxZoom);
            zoomTarget = zoom;
            tileZoom = Mathf.Clamp(Mathf.RoundToInt(zoom), 0, MaxTileZoom);
            currentTint = nightTint;
            if (tileProvider != null)
            {
                tileProvider.TextureEvicted += OnTileTextureEvicted;
            }
        }

        private void OnDestroy()
        {
            if (tileProvider != null)
            {
                tileProvider.TextureEvicted -= OnTileTextureEvicted;
            }

            Destroy(fallbackTexture);
        }

        private void OnTileTextureEvicted(Texture2D evicted)
        {
            if (evicted == null)
            {
                return;
            }

            foreach (TileView tile in activeTiles.Values)
            {
                if (tile.Image != null && tile.Image.texture == evicted)
                {
                    tile.Image.texture = fallbackTexture;
                    tile.Image.uvRect = new Rect(0f, 0f, 1f, 1f);
                    tile.Loaded = false;
                }
            }
        }

        public void SetCenter(GeoCoordinate newCenter)
        {
            center = newCenter;
            if (!hasCenter)
            {
                hasCenter = true;
                ReOrigin();
                return;
            }

            ApplyCenter();
        }

        public void SetNightFactor(float nightFactor)
        {
            Color tint = Color.Lerp(dayTint, nightTint, nightFactor);
            float twilight = 4f * nightFactor * (1f - nightFactor);
            tint = Color.Lerp(tint, twilightTint, twilight * twilightStrength);
            currentTint = tint;
            foreach (TileView tile in activeTiles.Values)
            {
                tile.Image.color = tint;
            }
        }

        public void ZoomIn() => SetZoomTarget(Mathf.Round(zoomTarget) + 1f);

        public void ZoomOut() => SetZoomTarget(Mathf.Round(zoomTarget) - 1f);

        public Vector2 GeoToLocal(GeoCoordinate point)
        {
            (double px, double py) = WebMercator.ToGlobalPixel(point, zoom);
            return PixelsToContent(px, py);
        }

        public float MetersToUnits(double meters)
        {
            return (float)(meters / WebMercator.MetersPerPixel(center.Latitude, zoom) * PixelScale);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (activeDragPointerId != int.MinValue && activeDragPointerId != eventData.pointerId)
            {
                return;
            }

            activeDragPointerId = eventData.pointerId;
            dragging = true;
            velocity = Vector2.zero;
            Panned?.Invoke();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!hasCenter || pinching || !dragging || eventData.pointerId != activeDragPointerId)
            {
                return;
            }

            Vector2 delta = eventData.delta / rootCanvas.scaleFactor;
            ShiftCenterByUnits(-delta);

            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            velocity = Vector2.Lerp(velocity, -delta / dt, 0.4f);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == activeDragPointerId)
            {
                dragging = false;
                activeDragPointerId = int.MinValue;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!hasCenter || eventData.dragging)
            {
                return;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, eventData.position,
                    eventData.pressEventCamera, out Vector2 local))
            {
                Vector2 fromCenter = local - viewport.rect.center;
                Tapped?.Invoke(CenterOffsetToGeo(fromCenter));
            }
        }

        private void HandleZoomInput()
        {
            if (GameManager.Instance != null && GameManager.Instance.UI != null && GameManager.Instance.UI.HasOpenWindow)
            {
                pinching = false;
                lastPinchDistance = 0f;
                return;
            }

            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                int touches = 0;
                Vector2 first = default;
                Vector2 second = default;
                foreach (var touch in touchscreen.touches)
                {
                    if (!touch.press.isPressed)
                    {
                        continue;
                    }

                    if (touches == 0)
                    {
                        first = touch.position.ReadValue();
                    }
                    else if (touches == 1)
                    {
                        second = touch.position.ReadValue();
                    }

                    touches++;
                }

                if (touches >= 2)
                {
                    float distance = Vector2.Distance(first, second);
                    if (pinching && lastPinchDistance > 1f && distance > 1f)
                    {
                        float change = Mathf.Log(distance / lastPinchDistance, 2f);
                        ApplyUserZoom(change, (first + second) * 0.5f);
                    }

                    pinching = true;
                    velocity = Vector2.zero;
                    lastPinchDistance = distance;
                    return;
                }
            }

            pinching = false;
            lastPinchDistance = 0f;

            // Колесо мыши - для проверки в редакторе
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                Vector2 mousePos = mouse.position.ReadValue();
                if (Mathf.Abs(scroll) > 0.01f && !PointerOverUi.IsOverUi(mousePos))
                {
                    ApplyUserZoom(scroll * MouseWheelStep, mousePos);
                }
            }
        }

        private void ApplyUserZoom(float change, Vector2 screenPivot)
        {
            float target = Mathf.Clamp(zoom + change, minZoom, maxZoom);
            if (Mathf.Approximately(target, zoom))
            {
                return;
            }

            smoothZoom = false;
            zoomTarget = target;
            ChangeZoom(target, screenPivot, !ZoomAroundCenter);
        }

        private void Update()
        {
            if (!hasCenter)
            {
                return;
            }

            HandleZoomInput();

            if (smoothZoom)
            {
                float next = Mathf.Lerp(zoom, zoomTarget, 1f - Mathf.Exp(-zoomSharpness * Time.unscaledDeltaTime));
                if (Mathf.Abs(next - zoomTarget) < 0.002f)
                {
                    next = zoomTarget;
                    smoothZoom = false;
                }

                ChangeZoom(next, default, false);
            }

            // Инерция после броска
            if (!dragging && !pinching && velocity.sqrMagnitude > inertiaStopSpeed * inertiaStopSpeed)
            {
                ShiftCenterByUnits(velocity * Time.unscaledDeltaTime);
                velocity *= Mathf.Exp(-inertiaDecay * Time.unscaledDeltaTime);
            }
            else if (!dragging)
            {
                velocity = Vector2.zero;
            }

            ReleaseStaleTilesIfReady();
        }

        private void SetZoomTarget(float value)
        {
            zoomTarget = Mathf.Clamp(value, minZoom, maxZoom);
            smoothZoom = true;
        }

        private void ChangeZoom(float newZoom, Vector2 pivotScreen, bool aroundPivot)
        {
            GeoCoordinate pivotGeo = default;
            Vector2 pivotFromCenter = default;
            if (aroundPivot && RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, pivotScreen,
                    null, out Vector2 local))
            {
                pivotFromCenter = local - viewport.rect.center;
                pivotGeo = CenterOffsetToGeo(pivotFromCenter);
            }
            else
            {
                aroundPivot = false;
            }

            zoom = newZoom;

            if (aroundPivot)
            {
                (double px, double py) = WebMercator.ToGlobalPixel(pivotGeo, zoom);
                center = WebMercator.FromGlobalPixel(px - pivotFromCenter.x / PixelScale, py + pivotFromCenter.y / PixelScale, zoom);
            }

            ReOrigin();
        }

        private void ShiftCenterByUnits(Vector2 units)
        {
            (double cx, double cy) = WebMercator.ToGlobalPixel(center, zoom);
            center = WebMercator.FromGlobalPixel(cx + units.x / PixelScale, cy - units.y / PixelScale, zoom);
            ApplyCenter();
        }

        private GeoCoordinate CenterOffsetToGeo(Vector2 fromCenter)
        {
            (double cx, double cy) = WebMercator.ToGlobalPixel(center, zoom);
            return WebMercator.FromGlobalPixel(cx + fromCenter.x / PixelScale, cy - fromCenter.y / PixelScale, zoom);
        }

        private void ApplyCenter()
        {
            (double cx, double cy) = WebMercator.ToGlobalPixel(center, zoom);
            var offset = new Vector2((float)(-(cx - originPixelX) * PixelScale), (float)((cy - originPixelY) * PixelScale));

            if (offset.magnitude > reOriginTiles * tileDisplaySize)
            {
                ReOrigin();
                return;
            }

            content.anchoredPosition = offset;
            UpdateTilesIfRangeChanged();
        }

        private void ReOrigin()
        {
            origin = center;
            (originPixelX, originPixelY) = WebMercator.ToGlobalPixel(origin, zoom);
            content.anchoredPosition = Vector2.zero;
            tileZoom = Mathf.Clamp(Mathf.RoundToInt(zoom), 0, MaxTileZoom);

            foreach (TileView tile in activeTiles.Values)
            {
                PlaceTile(tile);
            }

            UpdateTiles();
            ViewChanged?.Invoke();
        }

        private Vector2 PixelsToContent(double px, double py)
        {
            return new Vector2((float)((px - originPixelX) * PixelScale), (float)(-(py - originPixelY) * PixelScale));
        }

        private void UpdateTilesIfRangeChanged()
        {
            ComputeRange(out int minX, out int maxX, out int minY, out int maxY);
            if (tileZoom == rangeZoom && minX == rangeMinX && maxX == rangeMaxX && minY == rangeMinY && maxY == rangeMaxY)
            {
                return;
            }

            UpdateTiles();
        }

        private void ComputeRange(out int minX, out int maxX, out int minY, out int maxY)
        {
            float tileUnits = tileDisplaySize * Mathf.Pow(2f, zoom - tileZoom);
            (double cx, double cy) = WebMercator.ToGlobalPixel(center, tileZoom);
            double centerTileX = cx / WebMercator.TileSize;
            double centerTileY = cy / WebMercator.TileSize;
            Rect rect = viewport.rect;
            double halfX = rect.width * 0.5 / tileUnits;
            double halfY = rect.height * 0.5 / tileUnits;

            minX = (int)Math.Floor(centerTileX - halfX) - marginTiles;
            maxX = (int)Math.Floor(centerTileX + halfX) + marginTiles;
            minY = (int)Math.Floor(centerTileY - halfY) - marginTiles;
            maxY = (int)Math.Floor(centerTileY + halfY) + marginTiles;
        }

        private void UpdateTiles()
        {
            ComputeRange(out int minX, out int maxX, out int minY, out int maxY);
            rangeZoom = tileZoom;
            rangeMinX = minX;
            rangeMaxX = maxX;
            rangeMinY = minY;
            rangeMaxY = maxY;

            neededKeys.Clear();
            int count = WebMercator.TileCount(tileZoom);
            int clampedMinY = Mathf.Max(0, minY);
            int clampedMaxY = Mathf.Min(count - 1, maxY);

            for (int ty = clampedMinY; ty <= clampedMaxY; ty++)
            {
                for (int tx = minX; tx <= maxX; tx++)
                {
                    int wrappedX = ((tx % count) + count) % count;
                    neededKeys.Add(MapTileProvider.MakeKey(tileZoom, wrappedX, ty));
                }
            }

            isUpdatingTiles = true;
            try
            {
                for (int ty = clampedMinY; ty <= clampedMaxY; ty++)
                {
                    for (int tx = minX; tx <= maxX; tx++)
                    {
                        int wrappedX = ((tx % count) + count) % count;
                        long key = MapTileProvider.MakeKey(tileZoom, wrappedX, ty);
                        if (!activeTiles.ContainsKey(key))
                        {
                            CreateTile(key, tx, wrappedX, ty);
                        }
                    }
                }
            }
            finally
            {
                isUpdatingTiles = false;
            }

            ReleaseStaleTilesIfReady();
        }

        private void CreateTile(long key, int unwrappedX, int wrappedX, int y)
        {
            RawImage image = Acquire();
            var tile = new TileView { Image = image, Zoom = tileZoom, X = unwrappedX, Y = y, Key = key };
            activeTiles[key] = tile;
            PlaceTile(tile);
            image.transform.SetAsLastSibling();
            image.color = currentTint;

            if (tileZoom > 0 && tileProvider.TryGetCached(tileZoom - 1, wrappedX >> 1, y >> 1, out Texture2D parent))
            {
                image.texture = parent;
                image.uvRect = new Rect((wrappedX & 1) * 0.5f, (y & 1) == 0 ? 0.5f : 0f, 0.5f, 0.5f);
            }
            else
            {
                image.texture = fallbackTexture;
                image.uvRect = new Rect(0f, 0f, 1f, 1f);
            }

            tileProvider.Request(tileZoom, wrappedX, y, texture =>
            {
                if (texture == null || !activeTiles.TryGetValue(key, out TileView current) || current != tile)
                {
                    return;
                }

                image.texture = texture;
                image.uvRect = new Rect(0f, 0f, 1f, 1f);
                tile.Loaded = true;
                ReleaseStaleTilesIfReady();
            });
        }

        private void PlaceTile(TileView tile)
        {
            double pixelsPerTile = WebMercator.TileSize * Math.Pow(2, zoom - tile.Zoom);
            Vector2 position = PixelsToContent((tile.X + 0.5) * pixelsPerTile, (tile.Y + 0.5) * pixelsPerTile);
            float size = (float)(pixelsPerTile * PixelScale);
            RectTransform rect = tile.Image.rectTransform;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size + 1f, size + 1f);
        }

        private void ReleaseStaleTilesIfReady()
        {
            if (isUpdatingTiles)
            {
                return;
            }

            bool staleExists = false;
            bool allLoaded = true;
            foreach (KeyValuePair<long, TileView> pair in activeTiles)
            {
                if (neededKeys.Contains(pair.Key))
                {
                    allLoaded &= pair.Value.Loaded;
                }
                else
                {
                    staleExists = true;
                }
            }

            if (!staleExists || (!allLoaded && activeTiles.Count < MaxActiveTiles))
            {
                return;
            }

            releaseBuffer.Clear();
            foreach (KeyValuePair<long, TileView> pair in activeTiles)
            {
                if (!neededKeys.Contains(pair.Key))
                {
                    releaseBuffer.Add(pair.Value);
                }
            }

            foreach (TileView tile in releaseBuffer)
            {
                activeTiles.Remove(tile.Key);
                Release(tile.Image);
            }
        }

        private RawImage Acquire()
        {
            RawImage image;
            if (pool.Count > 0)
            {
                image = pool.Pop();
                image.gameObject.SetActive(true);
            }
            else
            {
                var go = new GameObject("Tile", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(tileLayer, false);
                image = go.GetComponent<RawImage>();
                image.raycastTarget = false;
                if (tileMaterial != null)
                {
                    image.material = tileMaterial;
                }
            }

            return image;
        }

        private void Release(RawImage image)
        {
            image.texture = null;
            image.gameObject.SetActive(false);
            pool.Push(image);
        }

        private Texture2D CreateFallbackTexture()
        {
            int size = WebMercator.TileSize;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool grid = x % fallbackGridStep == 0 || y % fallbackGridStep == 0;
                    pixels[y * size + x] = grid ? fallbackGrid : fallbackBackground;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

    }
}
