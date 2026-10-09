using UnityEngine;

namespace Mothlight.AR
{
    public class CreatureHalo : MonoBehaviour
    {
        [SerializeField] private float behindDistance = 0.25f;
        [Tooltip("Амплитуда дыхания яркости, доля от основной прозрачности.")]
        [SerializeField] private float pulseAmount = 0.2f;
        [SerializeField] private float pulseSpeed = 1.6f;

        private SpriteRenderer sprite;
        private Transform cameraTransform;
        private Vector3 localCenter;
        private float baseAlpha;
        private float phase;

        private void Awake()
        {
            sprite = GetComponent<SpriteRenderer>();
            localCenter = transform.localPosition;
            baseAlpha = sprite.color.a;
            phase = Random.value * Mathf.PI * 2f;
        }

        private void OnEnable() => Application.onBeforeRender += Align;

        private void OnDisable() => Application.onBeforeRender -= Align;

        private void Align()
        {
            if (cameraTransform == null)
            {
                Camera main = Camera.main;
                if (main == null)
                {
                    return;
                }

                cameraTransform = main.transform;
            }

            Transform parent = transform.parent;
            Vector3 center = parent.TransformPoint(localCenter);
            transform.SetPositionAndRotation(center - cameraTransform.forward * behindDistance, cameraTransform.rotation);

            Color color = sprite.color;
            color.a = baseAlpha * (1f + Mathf.Sin(Time.time * pulseSpeed + phase) * pulseAmount);
            sprite.color = color;
        }
    }
}
