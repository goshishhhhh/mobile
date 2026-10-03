using System;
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

        [SerializeField] private Color activeRingColor = new(1f, 0.78f, 0.35f, 1f);
        [SerializeField] private Color inactiveRingColor = new(0.6f, 0.6f, 0.75f, 0.6f);
        [SerializeField] private Color silhouetteColor = new(0.05f, 0.05f, 0.08f, 1f);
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
        private float targetAlpha = 1f;
        private float popTime;
        private int shownMeters = -1;
        private bool shownActive;
        private bool stateKnown;

        public event Action<SpawnPoint> Clicked;

        public SpawnPoint Point { get; private set; }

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
            iconImage.sprite = point.Creature.Icon;
            iconImage.color = unlocked ? Color.white : silhouetteColor;
            popTime = 0f;
        }

        public void SetState(bool active, double distanceMeters)
        {
            isActive = active;
            targetAlpha = active ? 1f : inactiveAlpha;

            int meters = Mathf.RoundToInt((float)distanceMeters);
            if (stateKnown && meters == shownMeters && active == shownActive)
            {
                return;
            }

            stateKnown = true;
            shownMeters = meters;
            shownActive = active;
            ringImage.color = active ? activeRingColor : inactiveRingColor;
            distanceText.text = active ? "Рядом!" : $"{meters} м";
        }

        private void Update()
        {
            if (popTime < popDuration)
            {
                popTime += Time.unscaledDeltaTime;
                transform.localScale = Vector3.one * Ease.OutBack(popTime / popDuration, 2.2f);
            }

            canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, 1f - Mathf.Exp(-fadeSharpness * Time.unscaledDeltaTime));

            float scale = isActive ? 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseAmount : 1f;
            ringImage.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
