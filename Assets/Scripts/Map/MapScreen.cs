using System;
using System.Collections;
using System.Collections.Generic;
using Mothlight.Core;
using Mothlight.Data;
using Mothlight.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Map
{
    public class MapScreen : MonoBehaviour
    {
        [Header("Карта")]
        [SerializeField] private MapView mapView;
        [SerializeField] private RectTransform markerLayer;
        [SerializeField] private SpawnMarkerView markerPrefab;
        [SerializeField] private RectTransform playerMarker;
        [SerializeField] private RectTransform headingArrow;
        [SerializeField] private RectTransform activationRing;
        [SerializeField] private RectTransform lightPool;
        [SerializeField] private float lightPoolScale = 2.4f;

        [Header("Фонарь")]
        [SerializeField] private Button lanternButton;
        [Tooltip("Кольцо заряда света вокруг кнопки фонаря.")]
        [SerializeField] private Image chargeRing;
        [SerializeField] private TMP_Text lanternLabel;
        [Tooltip("Расходящаяся волна света при подъёме фонаря.")]
        [SerializeField] private RectTransform lightWave;
        [SerializeField] private LightTrailGraphic lightTrail;
        [SerializeField] private float waveDuration = 1.4f;
        [Tooltip("Плавность кольца заряда: единиц заряда (доля 0..1) в секунду.")]
        [SerializeField] private float ringSpeed = 1.5f;
        [SerializeField] private float skyFadeSpeed = 0.5f;
        [SerializeField] private Button recenterButton;

        [Header("Верхняя панель")]
        [SerializeField] private TMP_Text lanternText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text refreshText;
        [SerializeField] private Button menuButton;
        [SerializeField] private Button bestiaryButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button zoomInButton;
        [SerializeField] private Button zoomOutButton;

        [Header("Ошибки GPS")]
        [SerializeField] private GameObject gpsErrorPanel;
        [SerializeField] private TMP_Text gpsErrorText;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button debugModeButton;

        [Header("Подсказки")]
        [SerializeField] private TMP_Text toastText;
        [SerializeField] private float toastDuration = 2.5f;

        private readonly Dictionary<string, SpawnMarkerView> markers = new();
        private readonly List<string> removeBuffer = new();
        private readonly List<SpawnMarkerView> markerBuffer = new();
        private readonly List<Rect> placedLabelRects = new();
        private GameManager game;
        private LocationService location;
        private SpawnService spawns;
        private float toastHideTime;
        private bool followPlayer = true;

        [Header("Плавность")]
        [SerializeField] private float followSharpness = 7f;
        [SerializeField] private float snapDistance = 400f;
        [SerializeField] private float textRefreshInterval = 0.25f;

        private GeoCoordinate shownPlayer;
        private bool hasShownPlayer;
        private float nextTextUpdate;
        private float shownCharge = -1f;
        private SkyService sky;
        private float shownNight = -1f;
        private float appliedNight = -1f;
        private float poolBaseAlpha;
        private UIBreathe lightPoolBreathe;
        private float trailBaseAlpha;
        private float smoothHeading;
        private bool hasHeading;
        private Coroutine waveRoutine;

        private void Awake()
        {
            menuButton.onClick.AddListener(() => game.GoToMenu());
            bestiaryButton.onClick.AddListener(() => game.UI.OpenBestiary());
            settingsButton.onClick.AddListener(() => game.UI.OpenSettings());
            zoomInButton.onClick.AddListener(() => mapView.ZoomIn());
            zoomOutButton.onClick.AddListener(() => mapView.ZoomOut());
            recenterButton.onClick.AddListener(Recenter);
            lanternButton.onClick.AddListener(OnLanternClicked);
            lightWave.gameObject.SetActive(false);
            retryButton.onClick.AddListener(() => location.StartTracking());
            debugModeButton.onClick.AddListener(() => game.Settings.DebugGps = true);
            debugModeButton.gameObject.SetActive(DebugTools.Available);
            toastText.gameObject.SetActive(false);
        }

        private void Start()
        {
            game = GameManager.Instance;
            location = game.Location;
            spawns = game.Spawns;
            sky = game.Sky;
            poolBaseAlpha = lightPool.GetComponent<Image>().color.a;
            lightPoolBreathe = lightPool.GetComponent<UIBreathe>();
            trailBaseAlpha = lightTrail.color.a;

            location.StatusChanged += OnStatusChanged;
            location.PositionChanged += OnPositionChanged;
            spawns.PointsChanged += RebuildMarkers;
            game.Trail.PointAdded += OnTrailPointAdded;
            mapView.Panned += OnMapPanned;
            mapView.Tapped += OnMapTapped;
            mapView.ViewChanged += LayoutAll;

            if (location.Status is LocationStatus.Stopped || location.IsFailed)
            {
                location.StartTracking();
            }

            OnStatusChanged(location.Status);
            if (location.HasPosition)
            {
                OnPositionChanged(location.Position);
            }

            Input.compass.enabled = true;
            if (headingArrow != null)
            {
                headingArrow.gameObject.SetActive(false);
            }

            UpdateRecenterButton();
            RebuildMarkers();
        }

        private void OnDestroy()
        {
            Input.compass.enabled = false;

            if (location != null)
            {
                location.StatusChanged -= OnStatusChanged;
                location.PositionChanged -= OnPositionChanged;
            }

            if (spawns != null)
            {
                spawns.PointsChanged -= RebuildMarkers;
            }

            if (game != null && game.Trail != null)
            {
                game.Trail.PointAdded -= OnTrailPointAdded;
            }

            if (mapView != null)
            {
                mapView.Panned -= OnMapPanned;
                mapView.Tapped -= OnMapTapped;
                mapView.ViewChanged -= LayoutAll;
            }
        }

        private void Update()
        {
            if (game == null)
            {
                return;
            }

            if (location.HasPosition)
            {
                spawns.UpdateForPlayer(location.Position);
                SmoothPlayer();
            }

            UpdateLanternRing();
            UpdateSky();
            UpdateHeading();

            if (Time.unscaledTime >= nextTextUpdate)
            {
                nextTextUpdate = Time.unscaledTime + textRefreshInterval;
                UpdateMarkerStates();
                UpdateTexts();
            }

            if (toastText.gameObject.activeSelf && Time.time >= toastHideTime)
            {
                toastText.gameObject.SetActive(false);
            }
        }

        private void OnPositionChanged(GeoCoordinate position)
        {
            if (!hasShownPlayer)
            {
                shownPlayer = position;
                hasShownPlayer = true;
                ApplyShownPlayer();
            }
        }

        private void SmoothPlayer()
        {
            GeoCoordinate target = location.Position;
            if (!hasShownPlayer || shownPlayer.DistanceTo(target) > snapDistance)
            {
                shownPlayer = target;
                hasShownPlayer = true;
                ApplyShownPlayer();
                return;
            }

            double t = 1.0 - Math.Exp(-followSharpness * Time.unscaledDeltaTime);
            var next = new GeoCoordinate(
                shownPlayer.Latitude + (target.Latitude - shownPlayer.Latitude) * t,
                shownPlayer.Longitude + (target.Longitude - shownPlayer.Longitude) * t);

            if (next.DistanceTo(shownPlayer) < 0.005)
            {
                return;
            }

            shownPlayer = next;
            ApplyShownPlayer();
        }

        private void ApplyShownPlayer()
        {
            if (followPlayer)
            {
                mapView.SetCenter(shownPlayer);
            }

            LayoutPlayer();
        }

        private void OnTrailPointAdded(GeoCoordinate point)
        {
            lightTrail.Rebuild();
        }

        private void OnLanternClicked()
        {
            if (!location.HasPosition)
            {
                ShowToast("Нет координат, дождитесь сигнала GPS");
                return;
            }

            bool lured = spawns.TryLure(location.Position, out string message);
            ShowToast(message);
            if (lured)
            {
                game.Audio?.PlayLanternLure();
                game.Settings.Vibrate(HapticPattern.Success);
                if (waveRoutine != null)
                {
                    StopCoroutine(waveRoutine);
                }

                waveRoutine = StartCoroutine(PlayLightWave());
            }
        }

        private IEnumerator PlayLightWave()
        {
            Image image = lightWave.GetComponent<Image>();
            Color color = image.color;
            float fullSize = mapView.MetersToUnits(spawns.LureMaxDistance * 2f);
            lightWave.anchoredPosition = playerMarker.anchoredPosition;
            lightWave.gameObject.SetActive(true);
            lightWave.SetAsLastSibling();

            for (float t = 0f; t < waveDuration; t += Time.unscaledDeltaTime)
            {
                float k = t / waveDuration;
                float size = Mathf.Lerp(fullSize * 0.1f, fullSize, Ease.OutCubic(k));
                lightWave.sizeDelta = new Vector2(size, size);
                color.a = Mathf.Lerp(0.8f, 0f, k);
                image.color = color;
                yield return null;
            }

            lightWave.gameObject.SetActive(false);
            waveRoutine = null;
        }

        private void UpdateSky()
        {
            float target = sky.Current.NightFactor;
            shownNight = shownNight < 0f ? target : Mathf.MoveTowards(shownNight, target, skyFadeSpeed * Time.unscaledDeltaTime);
            if (appliedNight >= 0f && Mathf.Abs(shownNight - appliedNight) < 0.01f)
            {
                return;
            }

            appliedNight = shownNight;
            mapView.SetNightFactor(shownNight);

            Image pool = lightPool.GetComponent<Image>();
            float poolAlpha = poolBaseAlpha * Mathf.Lerp(0.3f, 1f, shownNight);
            if (lightPoolBreathe != null)
            {
                lightPoolBreathe.BaseAlpha = poolAlpha;
            }
            else
            {
                Color poolColor = pool.color;
                poolColor.a = poolAlpha;
                pool.color = poolColor;
            }

            Color trailColor = lightTrail.color;
            trailColor.a = trailBaseAlpha * Mathf.Lerp(0.45f, 1f, shownNight);
            lightTrail.color = trailColor;
        }

        // Кольцо заряда плавно догоняет настоящее значение
        private void UpdateLanternRing()
        {
            float target = game.Lantern.Charge / game.Lantern.MaxCharge;
            shownCharge = shownCharge < 0f ? target : Mathf.MoveTowards(shownCharge, target, ringSpeed * Time.unscaledDeltaTime);
            chargeRing.fillAmount = shownCharge;
        }

        private void OnMapPanned()
        {
            if (followPlayer)
            {
                followPlayer = false;
                UpdateRecenterButton();
                mapView.ZoomAroundCenter = false;
            }
        }

        private void OnMapTapped(GeoCoordinate point)
        {
            if (location.IsDebug)
            {
                location.SetFakePosition(point);
            }
        }

        private void Recenter()
        {
            followPlayer = true;
            UpdateRecenterButton();
            mapView.ZoomAroundCenter = true;
            if (location.HasPosition)
            {
                mapView.SetCenter(hasShownPlayer ? shownPlayer : location.Position);
            }
        }

        private void UpdateRecenterButton()
        {
            recenterButton.gameObject.SetActive(!followPlayer);
        }

        private void OnStatusChanged(LocationStatus status)
        {
            string error = status switch
            {
                LocationStatus.PermissionDenied =>
                    "Нет разрешения на геолокацию. Разрешите доступ к местоположению в настройках телефона и нажмите «Повторить».",
                LocationStatus.ServiceDisabled =>
                    "Геолокация выключена. Включите её в шторке телефона и нажмите «Повторить».",
                LocationStatus.Unavailable =>
                    "Нет сигнала GPS. Выйдите на открытое место и нажмите «Повторить».",
                LocationStatus.Spoofed =>
                    "Обнаружена подмена местоположения. Отключите приложения «фейкового GPS» и нажмите «Повторить».",
                _ => null
            };

            gpsErrorPanel.SetActive(error != null);
            if (error != null)
            {
                gpsErrorText.text = error;
            }
        }

        private void RebuildMarkers()
        {
            removeBuffer.Clear();
            foreach (KeyValuePair<string, SpawnMarkerView> pair in markers)
            {
                if (spawns.GetByKey(pair.Key) == null)
                {
                    removeBuffer.Add(pair.Key);
                }
            }

            foreach (string key in removeBuffer)
            {
                Destroy(markers[key].gameObject);
                markers.Remove(key);
            }

            foreach (SpawnPoint point in spawns.Points)
            {
                if (markers.TryGetValue(point.Key, out SpawnMarkerView existing))
                {
                    if (existing.Point != point)
                    {
                        existing.Bind(point, game.Bestiary.IsUnlocked(point.Creature));
                    }

                    continue;
                }

                SpawnMarkerView marker = Instantiate(markerPrefab, markerLayer);
                marker.Bind(point, game.Bestiary.IsUnlocked(point.Creature));
                marker.Clicked += OnMarkerClicked;
                markers[point.Key] = marker;
            }

            activationRing.SetAsFirstSibling();
            if (lightPool != null)
            {
                lightPool.SetAsFirstSibling(); // пятно света - самое нижнее
            }

            // Тропа света - под пятном света
            if (lightTrail != null)
            {
                lightTrail.transform.SetAsFirstSibling();
            }

            int playerIndex = 1 + (lightPool != null ? 1 : 0) + (lightTrail != null ? 1 : 0);
            playerMarker.SetSiblingIndex(playerIndex);

            LayoutAll();
        }

        private void LayoutAll()
        {
            if (!location.HasPosition)
            {
                return;
            }

            lightTrail.Rebuild();

            foreach (SpawnMarkerView marker in markers.Values)
            {
                ((RectTransform)marker.transform).anchoredPosition = mapView.GeoToLocal(marker.Point.Position);
            }

            ResolveLabelOverlaps();
            LayoutPlayer();
        }

        private void UpdateHeading()
        {
            if (headingArrow == null)
            {
                return;
            }

            if (!Input.compass.enabled || Input.compass.headingAccuracy < 0f || Input.compass.timestamp <= 0.0)
            {
                return;
            }

            float target = Input.compass.trueHeading;
            if (!hasHeading)
            {
                smoothHeading = target;
                hasHeading = true;
            }
            else
            {
                smoothHeading = Mathf.LerpAngle(smoothHeading, target, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            }

            if (!headingArrow.gameObject.activeSelf)
            {
                headingArrow.gameObject.SetActive(true);
            }

            headingArrow.localEulerAngles = new Vector3(0f, 0f, -smoothHeading);
        }

        private static readonly Vector2[] LabelCandidateOffsets =
        {
            new(0f, -64f),
            new(0f, 64f),
            new(-54f, -64f),
            new(54f, -64f),
            new(-54f, 64f),
            new(54f, 64f),
            new(0f, -92f)
        };

        private void ResolveLabelOverlaps()
        {
            if (markers.Count == 0)
            {
                return;
            }

            markerBuffer.Clear();
            foreach (SpawnMarkerView marker in markers.Values)
            {
                markerBuffer.Add(marker);
            }

            markerBuffer.Sort((a, b) =>
            {
                Vector2 pa = ((RectTransform)a.transform).anchoredPosition;
                Vector2 pb = ((RectTransform)b.transform).anchoredPosition;
                int cmpY = pa.y.CompareTo(pb.y);
                return cmpY != 0 ? cmpY : pa.x.CompareTo(pb.x);
            });

            float rightLimit = markerLayer.parent is RectTransform layerParent
                ? layerParent.rect.width * 0.5f - 150f
                : 390f;

            placedLabelRects.Clear();
            foreach (SpawnMarkerView marker in markerBuffer)
            {
                if (marker.LabelRect == null)
                {
                    continue;
                }

                Vector2 pos = ((RectTransform)marker.transform).anchoredPosition;
                Vector2 chosenOffset = LabelCandidateOffsets[0];
                var chosenRect = new Rect(pos.x + chosenOffset.x - 50f, pos.y + chosenOffset.y - 16f, 100f, 32f);

                for (int i = 0; i < LabelCandidateOffsets.Length; i++)
                {
                    Vector2 off = LabelCandidateOffsets[i];
                    var candidate = new Rect(pos.x + off.x - 50f, pos.y + off.y - 16f, 100f, 32f);

                    bool hitsZoomButtons = candidate.xMax > rightLimit && candidate.yMin < 145f && candidate.yMax > -145f;
                    if (hitsZoomButtons)
                    {
                        continue;
                    }

                    bool overlaps = false;
                    for (int j = 0; j < placedLabelRects.Count; j++)
                    {
                        if (placedLabelRects[j].Overlaps(candidate))
                        {
                            overlaps = true;
                            break;
                        }
                    }

                    if (!overlaps)
                    {
                        chosenOffset = off;
                        chosenRect = candidate;
                        break;
                    }
                }

                marker.SetLabelOffset(chosenOffset);
                placedLabelRects.Add(chosenRect);
            }
        }

        private void LayoutPlayer()
        {
            if (!location.HasPosition)
            {
                return;
            }

            playerMarker.anchoredPosition = mapView.GeoToLocal(hasShownPlayer ? shownPlayer : location.Position);
            activationRing.anchoredPosition = playerMarker.anchoredPosition;
            float diameter = mapView.MetersToUnits(game.Lantern.ActivationRadius) * 2f;
            activationRing.sizeDelta = new Vector2(diameter, diameter);

            if (lightPool != null)
            {
                lightPool.anchoredPosition = playerMarker.anchoredPosition;
                lightPool.sizeDelta = new Vector2(diameter * lightPoolScale, diameter * lightPoolScale);
            }
        }

        private void UpdateMarkerStates()
        {
            if (!location.HasPosition)
            {
                return;
            }

            float radius = game.Lantern.ActivationRadius;
            foreach (SpawnMarkerView marker in markers.Values)
            {
                double distance = location.Position.DistanceTo(marker.Point.Position);
                marker.SetState(distance <= radius, distance);
            }
        }

        private void UpdateTexts()
        {
            LanternService lantern = game.Lantern;
            string xp = lantern.IsMaxLevel ? "макс." : $"{lantern.Xp}/{lantern.XpForNextLevel}";
            lanternText.text = $"ур. {lantern.Level}   {xp}   {Mathf.RoundToInt(lantern.ActivationRadius)} м";

            string status = location.Status switch
            {
                LocationStatus.Debug => "Отладка GPS",
                LocationStatus.Starting => "Поиск GPS...",
                LocationStatus.Running when location.Accuracy > game.MaxCatchAccuracy =>
                    $"GPS +-{Mathf.RoundToInt(location.Accuracy)} м",
                _ => string.Empty
            };
            bool showStatus = !string.IsNullOrEmpty(status);
            if (statusText.gameObject.activeSelf != showStatus)
            {
                statusText.gameObject.SetActive(showStatus);
            }
            if (showStatus)
            {
                statusText.text = status;
            }

            TimeSpan left = spawns.TimeUntilRefresh;
            SkyState skyState = sky.Current;
            string period = skyState.PhaseName;
            period = char.ToUpper(period[0]) + period[1..];
            refreshText.text = left > TimeSpan.Zero
                ? $"{period}   {left.Minutes:00}:{left.Seconds:00}"
                : period;

            int charge = Mathf.RoundToInt(lantern.Charge);
            int maxCharge = Mathf.RoundToInt(lantern.MaxCharge);
            if (spawns.IsLureActive)
            {
                TimeSpan lure = spawns.LureTimeLeft;
                lanternLabel.text = $"Зов   {lure.Minutes:00}:{lure.Seconds:00}";
            }
            else if (lantern.CanLure)
            {
                lanternLabel.text = $"Фонарь   {charge}/{maxCharge}";
            }
            else
            {
                lanternLabel.text = $"{charge}/{maxCharge}";
            }
        }

        private void OnMarkerClicked(SpawnPoint point)
        {
            if (point == null)
            {
                return;
            }

            string error = game.TryStartCatch(point);
            if (error != null)
            {
                game.Audio?.PlayCatchMiss();
                game.Settings.Vibrate(HapticPattern.Miss);
                ShowToast(error);
            }
        }

        private void ShowToast(string message)
        {
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            toastHideTime = Time.time + toastDuration;
        }
    }
}
