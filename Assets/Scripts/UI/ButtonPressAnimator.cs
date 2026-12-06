using Mothlight.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mothlight.UI
{
    public class ButtonPressAnimator : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private float pressedScale = 0.94f;
        [Tooltip("Чем больше, тем быстрее кнопка следует за пальцем.")]
        [SerializeField] private float sharpness = 22f;

        private const float SettleThreshold = 0.0005f;

        private Vector3 baseScale = Vector3.one;
        private bool pressed;

        private void Awake()
        {
            baseScale = transform.localScale;
            enabled = false;
        }

        private void OnDisable()
        {
            transform.localScale = baseScale;
            pressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            SetPressed(true);
            if (!TryGetComponent(out Selectable selectable) || selectable.IsInteractable())
            {
                GameManager.Instance?.Audio?.PlayClick();
                GameManager.Instance?.Settings?.Vibrate(HapticPattern.Click);
            }
        }

        public void OnPointerUp(PointerEventData eventData) => SetPressed(false);

        public void OnPointerExit(PointerEventData eventData) => SetPressed(false);

        private void SetPressed(bool value)
        {
            pressed = value;
            enabled = true;
        }

        private void Update()
        {
            Vector3 target = baseScale * (pressed ? pressedScale : 1f);
            float t = 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime);
            transform.localScale = Vector3.Lerp(transform.localScale, target, t);

            if (!pressed && (transform.localScale - baseScale).sqrMagnitude < SettleThreshold * SettleThreshold)
            {
                transform.localScale = baseScale;
                enabled = false;
            }
        }
    }
}
