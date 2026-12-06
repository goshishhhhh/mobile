using System;
using Mothlight.Data;
using Mothlight.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Map
{
    [RequireComponent(typeof(Button))]
    public class SpawnMarkerView : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private Image ringImage;
        [SerializeField] private TMP_Text distanceText;
        [SerializeField] private RectTransform labelBack;
        [SerializeField] private Image labelBackImage;

        [SerializeField] private Color activeRingColor = new(1f, 0.78f, 0.35f, 1f);
        [SerializeField] private Color inactiveRingColor = new(0.6f, 0.6f, 0.75f, 0.6f);
        [SerializeField] private Color lureRingColor = new(1f, 0.88f, 0.36f, 1f);
        [SerializeField] private Color bossRingColor = new(0.80f, 0.42f, 1f, 1f);
        [SerializeField] private Color defaultLabelColor = Color.white;
        [SerializeField] private Color lureLabelColor = new(1f, 0.90f, 0.56f, 1f);
        [SerializeField] private Color bossLabelColor = new(0.88f, 0.68f, 1f, 1f);
        [SerializeField] private float bossScale = 1.15f;
        [SerializeField] private Color silhouetteColor = new(0.26f, 0.30f, 0.44f, 0.96f);
        [Range(0f, 1f)]
        [SerializeField] private float inactiveAlpha = 0.65f;
        [SerializeField] private float pulseSpeed = 4f;
        [SerializeField] private float pulseAmount = 0.12f;
        [Tooltip("Длительность 'выскакивания' маркера при появлении, секунды.")]
        [SerializeField] private float popDuration = 0.5f;
        [Tooltip("Плавность смены прозрачности активный/неактивный.")]
        [SerializeField] private float fadeSharpness = 10f;

        private Button button;
        private CanvasGroup canvasGroup;
        private bool isActive;
        private bool isLure;
        private bool isBoss;
        private float baseScale = 1f;
        private float targetAlpha = 1f;
        private float popTime;
        private int shownMeters = -1;
        private bool shownActive;
        private bool stateKnown;

        public event Action<SpawnPoint> Clicked;

        public SpawnPoint Point { get; private set; }

        public RectTransform LabelRect => labelBack;

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(() => Clicked?.Invoke(Point));
            if (!TryGetComponent(out canvasGroup))
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            transform.localScale = Vector3.zero;
        }

        public void Bind(SpawnPoint point, bool unlocked)
        {
            Point = point;
            isLure = point.IsLure;
            isBoss = point.Creature != null && point.Creature.Rarity == Rarity.Legendary;
            baseScale = isBoss ? bossScale : 1f;
            stateKnown = false;

            iconImage.sprite = point.Creature.Icon;
            iconImage.color = unlocked ? Color.white : silhouetteColor;
            if (labelBackImage != null)
            {
                labelBackImage.color = isBoss ? bossLabelColor : (isLure ? lureLabelColor : defaultLabelColor);
            }

            popTime = 0f;
        }

        public void SetLabelOffset(Vector2 offset)
        {
            if (labelBack != null)
            {
                labelBack.anchoredPosition = offset;
            }
        }

        public void SetState(bool active, double distanceMeters)
        {
            isActive = active;
            targetAlpha = (active || isBoss || isLure) ? (active ? 1f : 0.85f) : inactiveAlpha;

            int meters = Mathf.RoundToInt((float)distanceMeters);
            if (stateKnown && meters == shownMeters && active == shownActive)
            {
                return;
            }

            stateKnown = true;
            shownMeters = meters;
            shownActive = active;

            if (isBoss)
            {
                ringImage.color = active
                    ? bossRingColor
                    : new Color(bossRingColor.r, bossRingColor.g, bossRingColor.b, 0.72f);
            }
            else if (isLure)
            {
                ringImage.color = active
                    ? lureRingColor
                    : new Color(lureRingColor.r, lureRingColor.g, lureRingColor.b, 0.78f);
            }
            else
            {
                ringImage.color = active ? activeRingColor : inactiveRingColor;
            }

            distanceText.text = active ? "Рядом!" : $"{meters} м";
        }

        private void Update()
        {
            if (popTime < popDuration)
            {
                popTime += Time.unscaledDeltaTime;
                float k = popTime >= popDuration ? 1f : Ease.OutBack(popTime / popDuration, 2.2f);
                transform.localScale = Vector3.one * (k * baseScale);
            }

            canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, 1f - Mathf.Exp(-fadeSharpness * Time.unscaledDeltaTime));

            float pulseAmp = isActive ? pulseAmount : (isLure || isBoss ? pulseAmount * 0.6f : 0f);
            float scale = pulseAmp > 0f ? 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseAmp : 1f;
            ringImage.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
