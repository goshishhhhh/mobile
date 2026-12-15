using System.Collections;
using UnityEngine;

namespace Mothlight.UI
{
    public class ScreenFader : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;

        private Coroutine routine;

        private void Awake()
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
        }

        public IEnumerator FadeTo(float target, float duration)
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }

            yield return FadeToRoutine(target, duration);
        }

        public void FadeInAsync(float duration)
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }

            routine = StartCoroutine(FadeToRoutine(0f, duration));
        }

        private IEnumerator FadeToRoutine(float target, float duration)
        {
            float from = group.alpha;
            group.blocksRaycasts = true;

            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, target, Ease.InOutSine(t / duration));
                yield return null;
            }

            group.alpha = target;
            group.blocksRaycasts = target > 0.01f;
            routine = null;
        }
    }
}
