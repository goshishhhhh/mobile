using Mothlight.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Mothlight.AR
{
    public class AREnvironmentLight : MonoBehaviour
    {
        [SerializeField] private RectTransform hudParent;
        [SerializeField] private Sprite badgeSprite;
        [SerializeField] private Sprite dotSprite;

        public const float DarkThreshold = 0.38f;
        public const float BrightThreshold = 0.56f;

        private ARCameraManager cameraManager;
        private float smoothedBrightness = 0.45f;
        private bool hasReceivedFrame;
        private RiftLightRequirement activeRequirement = RiftLightRequirement.Any;
        private Image dotImage;
        private TMP_Text labelText;
        private int lastState = -1;

        public static AREnvironmentLight Active { get; private set; }

        public float NormalizedBrightness => smoothedBrightness;

        public bool HasMeasurement => hasReceivedFrame;

        public bool IsDark => smoothedBrightness <= DarkThreshold;

        public bool IsBright => smoothedBrightness >= BrightThreshold;

        public float LanternGlow => Mathf.Clamp01(Mathf.InverseLerp(0.50f, 0.26f, smoothedBrightness));

        public void SetRiftRequirement(RiftLightRequirement requirement)
        {
            if (activeRequirement == requirement)
            {
                return;
            }

            activeRequirement = requirement;
            lastState = -1;
            UpdateBadge();
        }

        private void Awake()
        {
            cameraManager = FindAnyObjectByType<ARCameraManager>();
            BuildBadge();
        }

        private void OnEnable()
        {
            Active = this;
            if (cameraManager != null)
            {
                cameraManager.requestedLightEstimation = LightEstimation.AmbientIntensity | LightEstimation.AmbientColor;
                cameraManager.frameReceived += OnFrameReceived;
            }
        }

        private void OnDisable()
        {
            if (Active == this)
            {
                Active = null;
            }

            if (cameraManager != null)
            {
                cameraManager.frameReceived -= OnFrameReceived;
            }
        }

        private void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
            }
        }

        private void Update()
        {
            UpdateBadge();
        }

        private void OnFrameReceived(ARCameraFrameEventArgs args)
        {
            float? raw = args.lightEstimation.averageBrightness;
            if (!raw.HasValue)
            {
                return;
            }

            float target = Mathf.Clamp01(raw.Value * 1.45f);
            if (!hasReceivedFrame)
            {
                smoothedBrightness = target;
                hasReceivedFrame = true;
                return;
            }

            float k = 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime);
            smoothedBrightness = Mathf.Lerp(smoothedBrightness, target, k);
        }

        private void BuildBadge()
        {
            if (hudParent == null)
            {
                SafeAreaFitter fitter = FindAnyObjectByType<SafeAreaFitter>();
                hudParent = fitter != null ? fitter.transform as RectTransform : null;
            }

            if (hudParent == null)
            {
                return;
            }

            var rootGo = new GameObject("LightBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rootGo.transform.SetParent(hudParent, false);
            var rootRect = (RectTransform)rootGo.transform;
            rootRect.anchorMin = new Vector2(1f, 1f);
            rootRect.anchorMax = new Vector2(1f, 1f);
            rootRect.pivot = new Vector2(1f, 1f);
            rootRect.anchoredPosition = new Vector2(-30f, -40f);
            rootRect.sizeDelta = new Vector2(330f, 82f);

            Image bg = rootGo.GetComponent<Image>();
            bg.sprite = badgeSprite;
            bg.type = badgeSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color(0.08f, 0.06f, 0.16f, 0.84f);
            bg.raycastTarget = false;

            var dotGo = new GameObject("Dot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dotGo.transform.SetParent(rootRect, false);
            var dotRect = (RectTransform)dotGo.transform;
            dotRect.anchorMin = new Vector2(0f, 0.5f);
            dotRect.anchorMax = new Vector2(0f, 0.5f);
            dotRect.pivot = new Vector2(0f, 0.5f);
            dotRect.anchoredPosition = new Vector2(22f, 0f);
            dotRect.sizeDelta = new Vector2(22f, 22f);
            dotImage = dotGo.GetComponent<Image>();
            dotImage.sprite = dotSprite;
            dotImage.raycastTarget = false;

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(rootRect, false);
            var textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(54f, 8f);
            textRect.offsetMax = new Vector2(-18f, -8f);
            labelText = textGo.GetComponent<TextMeshProUGUI>();
            labelText.fontSize = 26f;
            labelText.alignment = TextAlignmentOptions.MidlineLeft;
            labelText.raycastTarget = false;

            UpdateBadge();
        }

        private void UpdateBadge()
        {
            if (labelText == null || dotImage == null)
            {
                return;
            }

            int level = IsDark ? 0 : (IsBright ? 2 : 1);
            int state = level * 4 + (int)activeRequirement;
            if (state == lastState)
            {
                return;
            }

            lastState = state;
            if (level == 0)
            {
                labelText.text = "СУМРАК +";
                Color c = new(0.88f, 0.72f, 1f, 1f);
                labelText.color = c;
                dotImage.color = new Color(1f, 0.80f, 0.35f, 1f);
            }
            else if (level == 2)
            {
                bool brightMatched = activeRequirement == RiftLightRequirement.Bright;
                labelText.text = brightMatched ? "ЯРКИЙ СВЕТ +" : "ЯРКИЙ СВЕТ";
                Color c = brightMatched ? new Color(1f, 0.92f, 0.45f, 1f) : new Color(1f, 0.86f, 0.42f, 1f);
                labelText.color = c;
                dotImage.color = brightMatched ? new Color(1f, 0.96f, 0.62f, 1f) : c;
            }
            else
            {
                labelText.text = "ПОЛУМРАК";
                Color c = new(0.76f, 0.78f, 0.92f, 1f);
                labelText.color = c;
                dotImage.color = c;
            }
        }
    }
}
