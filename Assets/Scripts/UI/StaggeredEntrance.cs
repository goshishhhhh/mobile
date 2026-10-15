using System.Collections;
using UnityEngine;

namespace Mothlight.UI
{
    public class StaggeredEntrance : MonoBehaviour
    {
        [SerializeField] private float delayBetween = 0.06f;
        [SerializeField] private float duration = 0.45f;
        [Tooltip("Насколько элемент поднимается при появлении, единицы Canvas.")]
        [SerializeField] private float rise = 50f;

        private IEnumerator Start()
        {
            int count = transform.childCount;
            var groups = new CanvasGroup[count];
            var rects = new RectTransform[count];
            var targets = new Vector2[count];

            for (int i = 0; i < count; i++)
            {
                rects[i] = (RectTransform)transform.GetChild(i);
                if (!rects[i].TryGetComponent(out groups[i]))
                {
                    groups[i] = rects[i].gameObject.AddComponent<CanvasGroup>();
                }

                targets[i] = rects[i].anchoredPosition;
                groups[i].alpha = 0f;
                rects[i].anchoredPosition = targets[i] + Vector2.down * rise;
            }

            float total = duration + delayBetween * count;
            for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < count; i++)
                {
                    float k = Mathf.Clamp01((t - i * delayBetween) / duration);
                    float eased = Ease.OutCubic(k);
                    groups[i].alpha = eased;
                    rects[i].anchoredPosition = Vector2.LerpUnclamped(targets[i] + Vector2.down * rise, targets[i], eased);
                }

                yield return null;
            }

            for (int i = 0; i < count; i++)
            {
                groups[i].alpha = 1f;
                rects[i].anchoredPosition = targets[i];
            }
        }
    }
}
