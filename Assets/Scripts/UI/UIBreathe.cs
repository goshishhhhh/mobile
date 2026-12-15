using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.UI
{
    public class UIBreathe : MonoBehaviour
    {
        [Tooltip("Колебаний в секунду.")]
        [SerializeField] private float frequency = 0.35f;
        [SerializeField] private float scaleAmount = 0.05f;
        [Range(0f, 1f)]
        [SerializeField] private float alphaAmount = 0.25f;

        private Graphic graphic;
        private Vector3 baseScale;
        private float baseAlpha;

        public float BaseAlpha
        {
            get => baseAlpha;
            set => baseAlpha = value;
        }

        private void Awake()
        {
            baseScale = transform.localScale;
            graphic = GetComponent<Graphic>();
            baseAlpha = graphic != null ? graphic.color.a : 1f;
        }

        private void Update()
        {
            float wave = (Mathf.Sin(Time.unscaledTime * frequency * Mathf.PI * 2f) + 1f) * 0.5f;
            transform.localScale = baseScale * (1f + scaleAmount * wave);

            if (graphic != null)
            {
                Color color = graphic.color;
                color.a = baseAlpha * (1f - alphaAmount * (1f - wave));
                graphic.color = color;
            }
        }
    }
}
