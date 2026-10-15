using UnityEngine;

namespace Mothlight.UI
{
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        [SerializeField] private float extraBottomPixels = 48f;

        private RectTransform rectTransform;
        private Rect appliedSafeArea;
        private Vector2Int appliedScreen;

        private void Awake()
        {
            rectTransform = (RectTransform)transform;
        }

        private void OnEnable()
        {
            Apply();
        }

        private void Update()
        {
            if (Screen.safeArea != appliedSafeArea || Screen.width != appliedScreen.x || Screen.height != appliedScreen.y)
            {
                Apply();
            }
        }

        private void Apply()
        {
            if (rectTransform == null)
            {
                rectTransform = (RectTransform)transform;
            }

            var screen = new Vector2Int(Screen.width, Screen.height);
            if (screen.x <= 0 || screen.y <= 0)
            {
                return;
            }

            Rect safe = Screen.safeArea;
            appliedSafeArea = safe;
            appliedScreen = screen;

            float bottom = safe.yMin;
            if (Application.platform == RuntimePlatform.Android)
            {
                bottom = Mathf.Max(bottom, extraBottomPixels);
            }

            rectTransform.anchorMin = new Vector2(safe.xMin / screen.x, bottom / screen.y);
            rectTransform.anchorMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
            rectTransform.offsetMin = rectTransform.offsetMax = Vector2.zero;
        }
    }
}
