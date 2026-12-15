using System;
using System.Collections;
using UnityEngine;

namespace Mothlight.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public class PanelAnimator : MonoBehaviour
    {
        [Tooltip("Что масштабировать при анимации; по умолчанию - сам объект.")]
        [SerializeField] private RectTransform scaleTarget;
        [SerializeField] private float openDuration = 0.28f;
        [SerializeField] private float closeDuration = 0.16f;
        [Tooltip("С какого масштаба окно вырастает при открытии.")]
        [SerializeField] private float startScale = 0.92f;

        private CanvasGroup group;
        private Coroutine routine;

        public bool IsClosing { get; private set; }

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (scaleTarget == null)
            {
                scaleTarget = (RectTransform)transform;
            }
        }

        private void OnEnable()
        {
            if (group == null)
            {
                group = GetComponent<CanvasGroup>();
            }

            if (scaleTarget == null)
            {
                scaleTarget = (RectTransform)transform;
            }

            group.interactable = true;
            group.blocksRaycasts = true;
            IsClosing = false;
            Restart(OpenRoutine());
        }

        private void OnDisable()
        {
            routine = null;
            IsClosing = false;
        }

        public static void Show(GameObject window)
        {
            if (window == null)
            {
                return;
            }

            if (window.TryGetComponent(out PanelAnimator animator) && window.activeSelf)
            {
                if (animator.group == null)
                {
                    animator.group = animator.GetComponent<CanvasGroup>();
                }

                if (animator.scaleTarget == null)
                {
                    animator.scaleTarget = (RectTransform)animator.transform;
                }

                animator.IsClosing = false;
                animator.group.interactable = true;
                animator.group.blocksRaycasts = true;
                animator.Restart(animator.OpenRoutine());
                return;
            }

            window.SetActive(true);
        }

        public void Close(Action onClosed = null)
        {
            if (!gameObject.activeInHierarchy || IsClosing)
            {
                return;
            }

            IsClosing = true;
            Restart(CloseRoutine(onClosed));
        }

        public static void Hide(GameObject window)
        {
            if (window.TryGetComponent(out PanelAnimator animator))
            {
                animator.Close();
            }
            else
            {
                window.SetActive(false);
            }
        }

        public static bool IsVisible(GameObject window)
        {
            if (!window.activeSelf)
            {
                return false;
            }

            return !window.TryGetComponent(out PanelAnimator animator) || !animator.IsClosing;
        }

        private void Restart(IEnumerator animation)
        {
            if (routine != null)
            {
                StopCoroutine(routine);
            }

            routine = StartCoroutine(animation);
        }

        private IEnumerator OpenRoutine()
        {
            for (float t = 0f; t < openDuration; t += Time.unscaledDeltaTime)
            {
                float k = t / openDuration;
                group.alpha = Ease.OutCubic(k);
                scaleTarget.localScale = Vector3.one * Mathf.LerpUnclamped(startScale, 1f, Ease.OutBack(k, 1.1f));
                yield return null;
            }

            group.alpha = 1f;
            scaleTarget.localScale = Vector3.one;
            routine = null;
        }

        private IEnumerator CloseRoutine(Action onClosed)
        {
            group.interactable = false;
            group.blocksRaycasts = false;
            float fromAlpha = group.alpha;
            for (float t = 0f; t < closeDuration; t += Time.unscaledDeltaTime)
            {
                float k = Ease.InCubic(t / closeDuration);
                group.alpha = Mathf.Lerp(fromAlpha, 0f, k);
                scaleTarget.localScale = Vector3.one * Mathf.Lerp(1f, startScale, k);
                yield return null;
            }

            routine = null;
            IsClosing = false;
            scaleTarget.localScale = Vector3.one;
            gameObject.SetActive(false);
            onClosed?.Invoke();
        }
    }
}
