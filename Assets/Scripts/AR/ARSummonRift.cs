using System;
using System.Collections;
using System.Collections.Generic;
using Mothlight.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using Random = UnityEngine.Random;

namespace Mothlight.AR
{
    public enum RiftLightRequirement
    {
        Any = 0,
        Dark = 1,
        Bright = 2
    }

    public class ARSummonRift : MonoBehaviour
    {
        [SerializeField] private Sprite riftSprite;
        [SerializeField] private Sprite glowSprite;
        [SerializeField] private Sprite sparkSprite;
        [SerializeField] private Sprite pillSprite;
        [SerializeField] private Color riftGlowColor = new(0.56f, 0.34f, 1f, 0.48f);
        [SerializeField] private Color brightRiftGlowColor = new(1f, 0.72f, 0.28f, 0.52f);
        [SerializeField] private Color sparkColor = new(1f, 0.85f, 0.45f, 0.95f);
        [SerializeField] private Vector2 riftSize = new(240f, 340f);
        [SerializeField] private float spatialDistance = 1.4f;
        [SerializeField] private float tapHitPadding = 44f;

        private sealed class RiftNode
        {
            public RectTransform Root;
            public Image Glow;
            public Image Crack;
            public Button Button;
            public RectTransform[] OrbitSparks;
            public Vector3 WorldDir;
            public Vector2 BasePos;
            public float BaseScale;
            public float Phase;
            public bool Opened;
            public bool CenteredOnce;
        }

        private readonly List<RiftNode> nodes = new();
        private readonly List<GameObject> activeSparks = new();
        private readonly List<RaycastResult> uiHits = new();
        private PointerEventData pointerData;
        private RectTransform container;
        private Camera arCamera;
        private Action pendingCallback;
        private bool riftsPlacedInLight;
        private float showStartTime;

        private RectTransform directionHintRect;
        private TMP_Text directionHintText;

        public bool IsActive { get; private set; }

        public RiftLightRequirement LightRequirement { get; private set; }

        public bool IsLightingMet { get; private set; } = true;

        public int TotalCount { get; private set; }

        public int RemainingCount { get; private set; }

        public bool AnyVisibleOnScreen { get; private set; }

        public float NearestOffscreenYawSign { get; private set; }

        private void Awake()
        {
            container = transform as RectTransform;
            EnsureCanvasRaycaster();
            ResolveCamera();
            EnsureDirectionHint();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            ClearNodes();
        }

        private void OnDestroy()
        {
            AREnvironmentLight.Active?.SetRiftRequirement(RiftLightRequirement.Any);
            ClearNodes();
        }

        public void Show(int count, Action onAllOpened)
        {
            Show(count, RiftLightRequirement.Any, onAllOpened);
        }

        public void Show(int count, RiftLightRequirement lightRequirement, Action onAllOpened)
        {
            StopAllCoroutines();
            ClearNodes();

            if (container == null)
            {
                container = transform as RectTransform;
            }

            EnsureCanvasRaycaster();
            ResolveCamera();
            EnsureDirectionHint();

            count = Mathf.Clamp(count, 1, 3);
            TotalCount = count;
            RemainingCount = count;
            pendingCallback = onAllOpened;
            LightRequirement = lightRequirement;
            showStartTime = Time.unscaledTime;
            riftsPlacedInLight = lightRequirement == RiftLightRequirement.Any;
            IsLightingMet = lightRequirement == RiftLightRequirement.Any;
            IsActive = true;
            AnyVisibleOnScreen = false;
            NearestOffscreenYawSign = 0f;

            AREnvironmentLight.Active?.SetRiftRequirement(lightRequirement);

            List<Vector3> dirs = PickWorldDirections(count, false);
            for (int i = 0; i < count; i++)
            {
                nodes.Add(CreateRiftNode(dirs[i], i));
            }

            UpdateLightingGate();
            if (IsLightingMet)
            {
                UpdateProjection();
            }
            else
            {
                HideUnopenedNodes();
                HideDirectionHint();
            }
        }

        private void Update()
        {
            if (!IsActive || nodes.Count == 0)
            {
                HideDirectionHint();
                return;
            }

            UpdateLightingGate();
            if (!IsLightingMet)
            {
                HideUnopenedNodes();
                AnyVisibleOnScreen = false;
                NearestOffscreenYawSign = 0f;
                HideDirectionHint();
                return;
            }

            UpdateProjection();
            PollDirectTap();
        }

        private void UpdateProjection()
        {
            ResolveCamera();
            float t = Time.unscaledTime;
            bool anyVisible = false;
            float bestYawSign = 1f;
            float bestAbsAngle = float.MaxValue;

            Vector3 camPos = arCamera != null ? arCamera.transform.position : Vector3.zero;
            Vector3 camFwd = arCamera != null ? arCamera.transform.forward : Vector3.forward;
            camFwd.y = 0f;
            if (camFwd.sqrMagnitude < Mathf.Epsilon)
            {
                camFwd = Vector3.forward;
            }
            camFwd.Normalize();

            Rect rect = container != null ? container.rect : new Rect(-540f, -960f, 1080f, 1920f);

            for (int i = 0; i < nodes.Count; i++)
            {
                RiftNode node = nodes[i];
                if (node == null || node.Opened || node.Root == null)
                {
                    continue;
                }

                if (arCamera != null)
                {
                    Vector3 worldPos = camPos + node.WorldDir * spatialDistance;
                    Vector3 vp = arCamera.WorldToViewportPoint(worldPos);
                    bool visible = vp.z > 0.1f
                                   && vp.x >= 0.04f && vp.x <= 0.96f
                                   && vp.y >= 0.08f && vp.y <= 0.92f;

                    if (!visible)
                    {
                        if (node.Root.gameObject.activeSelf)
                        {
                            node.Root.gameObject.SetActive(false);
                        }

                        Vector3 flatDir = node.WorldDir;
                        flatDir.y = 0f;
                        if (flatDir.sqrMagnitude > Mathf.Epsilon)
                        {
                            float signed = Vector3.SignedAngle(camFwd, flatDir.normalized, Vector3.up);
                            float abs = Mathf.Abs(signed);
                            if (abs < bestAbsAngle)
                            {
                                bestAbsAngle = abs;
                                bestYawSign = signed >= 0f ? 1f : -1f;
                            }
                        }
                        continue;
                    }

                    if (!node.Root.gameObject.activeSelf)
                    {
                        node.Root.gameObject.SetActive(true);
                    }

                    node.BasePos = new Vector2((vp.x - 0.5f) * rect.width, (vp.y - 0.5f) * rect.height);
                    if (!node.CenteredOnce && vp.x >= 0.25f && vp.x <= 0.75f)
                    {
                        node.CenteredOnce = true;
                        GameManager.Instance?.Settings?.Vibrate(HapticPattern.Tick);
                    }
                }
                else
                {
                    node.BasePos = Vector2.zero;
                }

                anyVisible = true;
                float pulse = 1f + Mathf.Sin(t * 3.1f + node.Phase) * 0.06f;
                node.Root.localScale = Vector3.one * (node.BaseScale * pulse);
                node.Root.anchoredPosition = node.BasePos + new Vector2(0f, Mathf.Sin(t * 2.2f + node.Phase) * 8f);

                if (node.Glow != null)
                {
                    Color activeGlow = ActiveGlowColor();
                    Color g = activeGlow;
                    g.a = activeGlow.a * (0.78f + 0.22f * Mathf.Sin(t * 5.2f + node.Phase));
                    node.Glow.color = g;
                }

                for (int s = 0; s < node.OrbitSparks.Length; s++)
                {
                    RectTransform sp = node.OrbitSparks[s];
                    if (sp == null)
                    {
                        continue;
                    }

                    float ang = t * (1.8f + s * 0.45f) + node.Phase + s * 2.1f;
                    float rx = 56f + s * 14f;
                    float ry = 98f + s * 16f;
                    sp.anchoredPosition = new Vector2(Mathf.Cos(ang) * rx, Mathf.Sin(ang) * ry);
                }
            }

            AnyVisibleOnScreen = anyVisible;
            NearestOffscreenYawSign = anyVisible ? 0f : bestYawSign;

            if (!anyVisible && RemainingCount > 0 && bestAbsAngle < float.MaxValue)
            {
                ShowDirectionHint(bestYawSign, t);
            }
            else
            {
                HideDirectionHint();
            }
        }

        private RiftNode CreateRiftNode(Vector3 worldDir, int index)
        {
            var go = new GameObject($"Rift_{index}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(container, false);

            var root = (RectTransform)go.transform;
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = riftSize;
            root.anchoredPosition = Vector2.zero;

            float baseScale = Random.Range(0.92f, 1.10f);
            root.localScale = Vector3.one * baseScale;
            root.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-15f, 15f));

            Image hitTarget = go.GetComponent<Image>();
            hitTarget.color = new Color(0f, 0f, 0f, 0f);
            hitTarget.raycastTarget = true;

            Button button = go.GetComponent<Button>();
            button.transition = Selectable.Transition.None;

            Image glowImg = null;
            if (glowSprite != null)
            {
                var glowGo = new GameObject("Glow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                glowGo.transform.SetParent(root, false);
                var glowRect = (RectTransform)glowGo.transform;
                glowRect.anchorMin = Vector2.zero;
                glowRect.anchorMax = Vector2.one;
                glowRect.sizeDelta = new Vector2(96f, 96f);
                glowImg = glowGo.GetComponent<Image>();
                glowImg.sprite = glowSprite;
                glowImg.color = ActiveGlowColor();
                glowImg.raycastTarget = false;
            }

            Image crackImg = null;
            if (riftSprite != null)
            {
                var crackGo = new GameObject("Crack", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                crackGo.transform.SetParent(root, false);
                var crackRect = (RectTransform)crackGo.transform;
                crackRect.anchorMin = Vector2.zero;
                crackRect.anchorMax = Vector2.one;
                crackRect.sizeDelta = Vector2.zero;
                crackImg = crackGo.GetComponent<Image>();
                crackImg.sprite = riftSprite;
                crackImg.preserveAspect = true;
                crackImg.raycastTarget = false;
            }

            var orbitSparks = new RectTransform[3];
            for (int s = 0; s < orbitSparks.Length; s++)
            {
                orbitSparks[s] = CreateSparkChild(root, new Vector2(18f, 18f), sparkColor);
            }

            var node = new RiftNode
            {
                Root = root,
                Glow = glowImg,
                Crack = crackImg,
                Button = button,
                OrbitSparks = orbitSparks,
                WorldDir = worldDir,
                BasePos = Vector2.zero,
                BaseScale = baseScale,
                Phase = index * 1.9f + Random.Range(0f, 2f)
            };

            button.onClick.AddListener(() => OnRiftTapped(node));
            return node;
        }

        private RectTransform CreateSparkChild(RectTransform parent, Vector2 size, Color color)
        {
            var spGo = new GameObject("Spark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            spGo.transform.SetParent(parent, false);
            var rect = (RectTransform)spGo.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;

            Image img = spGo.GetComponent<Image>();
            img.sprite = sparkSprite != null ? sparkSprite : glowSprite;
            img.color = color;
            img.raycastTarget = false;
            return rect;
        }

        private void EnsureDirectionHint()
        {
            if (directionHintRect != null || container == null)
            {
                return;
            }

            var pill = new GameObject("RiftDirectionHint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pill.transform.SetParent(container, false);
            directionHintRect = (RectTransform)pill.transform;
            directionHintRect.sizeDelta = new Vector2(280f, 84f);

            Image bg = pill.GetComponent<Image>();
            bg.sprite = pillSprite;
            bg.type = pillSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color(0.08f, 0.06f, 0.16f, 0.88f);
            bg.raycastTarget = false;

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(directionHintRect, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(16f, 8f);
            labelRect.offsetMax = new Vector2(-16f, -8f);

            directionHintText = labelGo.GetComponent<TextMeshProUGUI>();
            directionHintText.fontSize = 30f;
            directionHintText.alignment = TextAlignmentOptions.Center;
            directionHintText.color = new Color(0.88f, 0.78f, 1f, 1f);
            directionHintText.raycastTarget = false;

            pill.SetActive(false);
        }

        private void ShowDirectionHint(float yawSign, float time)
        {
            if (directionHintRect == null)
            {
                return;
            }

            if (!directionHintRect.gameObject.activeSelf)
            {
                directionHintRect.gameObject.SetActive(true);
            }

            float nudge = Mathf.Sin(time * 5f) * 10f;
            if (yawSign < 0f)
            {
                directionHintRect.anchorMin = new Vector2(0f, 0.5f);
                directionHintRect.anchorMax = new Vector2(0f, 0.5f);
                directionHintRect.pivot = new Vector2(0f, 0.5f);
                directionHintRect.anchoredPosition = new Vector2(28f + nudge, -40f);
                directionHintText.text = "< РАЗЛОМ";
            }
            else
            {
                directionHintRect.anchorMin = new Vector2(1f, 0.5f);
                directionHintRect.anchorMax = new Vector2(1f, 0.5f);
                directionHintRect.pivot = new Vector2(1f, 0.5f);
                directionHintRect.anchoredPosition = new Vector2(-28f - nudge, -40f);
                directionHintText.text = "РАЗЛОМ >";
            }
        }

        private void HideDirectionHint()
        {
            if (directionHintRect != null && directionHintRect.gameObject.activeSelf)
            {
                directionHintRect.gameObject.SetActive(false);
            }
        }

        private void OnRiftTapped(RiftNode node)
        {
            if (!IsActive || node.Opened)
            {
                return;
            }

            node.Opened = true;
            node.Button.interactable = false;
            RemainingCount = Mathf.Max(0, RemainingCount - 1);

            GameManager game = GameManager.Instance;
            int openedSoFar = TotalCount - RemainingCount;
            game?.Audio?.PlayRiftTap(openedSoFar, TotalCount);
            game?.Settings?.Vibrate(HapticPattern.Tick);

            bool finalRift = RemainingCount == 0;
            if (finalRift)
            {
                game?.Audio?.PlayRiftOpen();
                game?.Settings?.Vibrate(HapticPattern.Success);
                HideDirectionHint();
            }

            StartCoroutine(ShatterRoutine(node, finalRift));
        }

        private IEnumerator ShatterRoutine(RiftNode node, bool finalRift)
        {
            for (int i = 0; i < node.OrbitSparks.Length; i++)
            {
                if (node.OrbitSparks[i] != null)
                {
                    Destroy(node.OrbitSparks[i].gameObject);
                }
            }

            const int burstCount = 8;
            var burstRects = new RectTransform[burstCount];
            var burstDirs = new Vector2[burstCount];
            var burstImgs = new Image[burstCount];

            for (int i = 0; i < burstCount; i++)
            {
                float angle = (Mathf.PI * 2f * i) / burstCount + Random.Range(-0.2f, 0.2f);
                burstDirs[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(150f, 240f);
                burstRects[i] = CreateSparkChild(container, new Vector2(22f, 22f), sparkColor);
                burstRects[i].anchoredPosition = node.BasePos;
                burstImgs[i] = burstRects[i].GetComponent<Image>();
                activeSparks.Add(burstRects[i].gameObject);
            }

            if (node.Crack != null)
            {
                node.Crack.color = new Color(1f, 0.96f, 0.78f, 1f);
            }

            if (node.Glow != null)
            {
                node.Glow.color = new Color(1f, 0.85f, 0.45f, 0.9f);
            }

            const float duration = 0.24f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(elapsed / duration);
                float scale = u < 0.35f
                    ? Mathf.Lerp(node.BaseScale, node.BaseScale * 1.35f, u / 0.35f)
                    : Mathf.Lerp(node.BaseScale * 1.35f, 0f, (u - 0.35f) / 0.65f);

                if (node.Root != null)
                {
                    node.Root.localScale = Vector3.one * scale;
                }

                for (int i = 0; i < burstCount; i++)
                {
                    if (burstRects[i] != null)
                    {
                        float ease = 1f - (1f - u) * (1f - u);
                        burstRects[i].anchoredPosition = node.BasePos + burstDirs[i] * ease;
                        Color c = sparkColor;
                        c.a = sparkColor.a * (1f - u);
                        burstImgs[i].color = c;
                    }
                }

                yield return null;
            }

            for (int i = 0; i < burstCount; i++)
            {
                if (burstRects[i] != null)
                {
                    activeSparks.Remove(burstRects[i].gameObject);
                    Destroy(burstRects[i].gameObject);
                }
            }

            if (node.Root != null)
            {
                Destroy(node.Root.gameObject);
            }

            if (finalRift)
            {
                IsActive = false;
                AnyVisibleOnScreen = false;
                AREnvironmentLight.Active?.SetRiftRequirement(RiftLightRequirement.Any);
                nodes.Clear();
                Action cb = pendingCallback;
                pendingCallback = null;
                cb?.Invoke();
            }
        }

        private Color ActiveGlowColor()
        {
            return LightRequirement == RiftLightRequirement.Bright ? brightRiftGlowColor : riftGlowColor;
        }

        private void EnsureCanvasRaycaster()
        {
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas != null && parentCanvas.GetComponent<GraphicRaycaster>() == null)
            {
                parentCanvas.gameObject.AddComponent<GraphicRaycaster>();
            }
        }

        private void UpdateLightingGate()
        {
            if (LightRequirement == RiftLightRequirement.Any)
            {
                IsLightingMet = true;
                return;
            }

            AREnvironmentLight env = AREnvironmentLight.Active;
            if (env == null)
            {
                IsLightingMet = true;
                return;
            }

            bool wasMet = IsLightingMet;
            bool nextMet;

            if (!env.HasMeasurement)
            {
                nextMet = Time.unscaledTime - showStartTime > 3f;
            }
            else if (LightRequirement == RiftLightRequirement.Dark)
            {
                float cutoff = wasMet
                    ? AREnvironmentLight.DarkThreshold + 0.08f
                    : AREnvironmentLight.DarkThreshold;
                nextMet = env.NormalizedBrightness <= cutoff;
            }
            else
            {
                float cutoff = wasMet
                    ? AREnvironmentLight.BrightThreshold - 0.08f
                    : AREnvironmentLight.BrightThreshold;
                nextMet = env.NormalizedBrightness >= cutoff;
            }

            IsLightingMet = nextMet;
            if (!wasMet && nextMet)
            {
                if (!riftsPlacedInLight)
                {
                    ReassignDirectionsAroundCurrentView();
                    riftsPlacedInLight = true;
                }

                GameManager game = GameManager.Instance;
                game?.Settings?.Vibrate(HapticPattern.Tick);
                game?.Audio?.PlayRiftTap(0, TotalCount);
            }
        }

        private void ReassignDirectionsAroundCurrentView()
        {
            ResolveCamera();
            List<Vector3> dirs = PickWorldDirections(nodes.Count, true);
            for (int i = 0; i < nodes.Count && i < dirs.Count; i++)
            {
                if (nodes[i] != null && !nodes[i].Opened)
                {
                    nodes[i].WorldDir = dirs[i];
                    nodes[i].CenteredOnce = false;
                }
            }
        }

        private void HideUnopenedNodes()
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                RiftNode node = nodes[i];
                if (node != null && !node.Opened && node.Root != null && node.Root.gameObject.activeSelf)
                {
                    node.Root.gameObject.SetActive(false);
                }
            }
        }

        private void PollDirectTap()
        {
            if (GameManager.Instance?.UI?.HasOpenWindow == true)
            {
                return;
            }

            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame)
            {
                return;
            }

            Vector2 screenPos = pointer.position.ReadValue();
            if (IsOverOtherUIButton(screenPos))
            {
                return;
            }

            for (int i = 0; i < nodes.Count; i++)
            {
                RiftNode node = nodes[i];
                if (node == null || node.Opened || node.Root == null || !node.Root.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(node.Root, screenPos, null, out Vector2 localPt))
                {
                    continue;
                }

                Rect hitRect = node.Root.rect;
                hitRect.xMin -= tapHitPadding;
                hitRect.xMax += tapHitPadding;
                hitRect.yMin -= tapHitPadding;
                hitRect.yMax += tapHitPadding;
                if (hitRect.Contains(localPt))
                {
                    OnRiftTapped(node);
                    return;
                }
            }
        }

        private bool IsOverOtherUIButton(Vector2 screenPos)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            pointerData ??= new PointerEventData(eventSystem);
            pointerData.position = screenPos;
            uiHits.Clear();
            eventSystem.RaycastAll(pointerData, uiHits);
            if (uiHits.Count == 0)
            {
                return false;
            }

            GameObject topHit = uiHits[0].gameObject;
            if (topHit == null)
            {
                return false;
            }

            Canvas ownCanvas = GetComponentInParent<Canvas>();
            Canvas hitCanvas = topHit.GetComponentInParent<Canvas>();
            if (ownCanvas != null && hitCanvas != null && hitCanvas.sortingOrder > ownCanvas.sortingOrder)
            {
                return true;
            }

            Selectable hitSelectable = topHit.GetComponentInParent<Selectable>();
            return hitSelectable != null && !hitSelectable.transform.IsChildOf(transform);
        }

        private List<Vector3> PickWorldDirections(int count, bool tightReveal)
        {
            Vector3 fwd = arCamera != null ? arCamera.transform.forward : Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < Mathf.Epsilon)
            {
                fwd = Vector3.forward;
            }
            fwd.Normalize();

            var yaws = new List<float>(count);
            float firstSide = Random.value < 0.5f ? -1f : 1f;
            if (tightReveal)
            {
                if (count == 1)
                {
                    yaws.Add(firstSide * Random.Range(14f, 24f));
                }
                else if (count == 2)
                {
                    yaws.Add(firstSide * Random.Range(18f, 28f));
                    yaws.Add(-firstSide * Random.Range(28f, 44f));
                }
                else
                {
                    yaws.Add(firstSide * Random.Range(16f, 26f));
                    yaws.Add(-firstSide * Random.Range(28f, 44f));
                    yaws.Add(firstSide * Random.Range(52f, 68f));
                }
            }
            else if (count == 1)
            {
                yaws.Add(firstSide * Random.Range(35f, 55f));
            }
            else if (count == 2)
            {
                yaws.Add(-Random.Range(38f, 68f));
                yaws.Add(Random.Range(38f, 68f));
            }
            else
            {
                yaws.Add(-Random.Range(45f, 72f));
                yaws.Add(Random.Range(45f, 72f));
                yaws.Add(firstSide * Random.Range(105f, 135f));
            }

            var dirs = new List<Vector3>(count);
            for (int i = 0; i < count; i++)
            {
                Vector3 horiz = Quaternion.AngleAxis(yaws[i], Vector3.up) * fwd;
                float pitchY = Mathf.Sin(Random.Range(-6f, 10f) * Mathf.Deg2Rad);
                Vector3 dir = (horiz + Vector3.up * pitchY).normalized;
                dirs.Add(dir);
            }

            return dirs;
        }

        private void ResolveCamera()
        {
            if (arCamera != null)
            {
                return;
            }

            ARCameraBackground bg = FindAnyObjectByType<ARCameraBackground>();
            arCamera = bg != null ? bg.GetComponent<Camera>() : Camera.main;
        }

        private void ClearNodes()
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i]?.Root != null)
                {
                    Destroy(nodes[i].Root.gameObject);
                }
            }

            nodes.Clear();

            for (int i = 0; i < activeSparks.Count; i++)
            {
                if (activeSparks[i] != null)
                {
                    Destroy(activeSparks[i]);
                }
            }

            activeSparks.Clear();
        }
    }
}
