using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Mothlight.Core
{
    public class FrameRateController : MonoBehaviour
    {
        [SerializeField] private int targetFrameRate = 120;
        [SerializeField] private int arTargetFrameRate = 60;
        [Tooltip("Как часто писать средний FPS в лог, секунды (0 - не писать).")]
        [SerializeField] private float logInterval = 5f;

        private const float MillisecondsPerSecond = 1000f;

        private float elapsed;
        private int frames;
        private float worstFrame;

        public float AverageFps { get; private set; }

        private void Awake()
        {
            Apply();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Apply();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                Apply();
            }
        }

        private void Update()
        {
            float delta = Time.unscaledDeltaTime;
            elapsed += delta;
            frames++;
            worstFrame = Mathf.Max(worstFrame, delta);

            if (elapsed < Mathf.Max(1f, logInterval))
            {
                return;
            }

            AverageFps = frames / elapsed;
            if (logInterval > 0f)
            {
                float refresh = (float)Screen.currentResolution.refreshRateRatio.value;
                Debug.Log($"[FPS] {AverageFps:0.0} (худший кадр {worstFrame * MillisecondsPerSecond:0.0} мс), " +
                          $"экран {refresh:0} Гц, цель {Application.targetFrameRate}");
            }

            elapsed = 0f;
            frames = 0;
            worstFrame = 0f;
        }

        private void Apply()
        {
            bool isArScene = SceneManager.GetActiveScene().name == "ARCatchScene";
            int desiredFps = isArScene ? arTargetFrameRate : targetFrameRate;

            // В AR-сцене 60 FPS оставляет запас ЦП для VIO-трекинга ARCore
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = desiredFps;
            RequestDisplayRefreshRate(desiredFps);
        }

        private static void RequestDisplayRefreshRate(float hertz)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidApplication.InvokeOnUIThread(() =>
            {
                try
                {
                    using AndroidJavaObject window = AndroidApplication.currentActivity.Call<AndroidJavaObject>("getWindow");
                    using AndroidJavaObject attributes = window.Call<AndroidJavaObject>("getAttributes");
                    attributes.Set("preferredRefreshRate", hertz);
                    window.Call("setAttributes", attributes);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[FrameRateController] Не удалось запросить {hertz:0} Гц: {e.Message}");
                }
            });
#endif
        }
    }
}
