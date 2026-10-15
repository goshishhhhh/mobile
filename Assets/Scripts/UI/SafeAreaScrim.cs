using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.UI
{
    [RequireComponent(typeof(Image))]
    public class SafeAreaScrim : MonoBehaviour
    {
        [SerializeField] private float minHeight = 0f;

        private RectTransform rectTransform;
        private Canvas canvas;
        private float appliedTop = -1f;

        private void Awake()
        {
            rectTransform = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
        }

        private void Update()
        {
            float topPixels = Screen.height - Screen.safeArea.yMax;
            if (Mathf.Approximately(topPixels, appliedTop))
            {
                return;
            }

            appliedTop = topPixels;
            float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            rectTransform.anchorMin = new Vector2(0f, 1f);
            rectTransform.anchorMax = new Vector2(1f, 1f);
            rectTransform.pivot = new Vector2(0.5f, 1f);
            rectTransform.anchoredPosition = Vector2.zero;
            rectTransform.sizeDelta = new Vector2(0f, Mathf.Max(minHeight, topPixels / scale));
        }
    }
}
