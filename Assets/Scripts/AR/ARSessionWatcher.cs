using Mothlight.Core;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Mothlight.AR
{
    public class ARSessionWatcher : MonoBehaviour
    {
        [SerializeField] private Button backButton;
        private bool errorShown;
        private bool configApplied;
        private ARCameraManager cameraManager;

        private void Awake()
        {
            backButton.onClick.AddListener(ReturnToMap);
            cameraManager = FindAnyObjectByType<ARCameraManager>();
        }

        private void OnEnable()
        {
            ARSession.stateChanged += OnStateChanged;
            if (cameraManager != null)
            {
                cameraManager.frameReceived += OnCameraFrame;
            }
        }

        private void OnDisable()
        {
            ARSession.stateChanged -= OnStateChanged;
            if (cameraManager != null)
            {
                cameraManager.frameReceived -= OnCameraFrame;
            }
        }

        private void Start()
        {
            ARSession session = FindAnyObjectByType<ARSession>();
            if (session != null)
            {
                // Синхронизация кадра с камерой убирает дёргание и «уезд» виртуального мира
                session.matchFrameRateRequested = true;
            }

            if (Application.platform == RuntimePlatform.Android && !Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                ShowFatal(ARPreflight.CameraDeniedMessage);
                return;
            }

            OnStateChanged(new ARSessionStateChangedEventArgs(ARSession.state));
        }

        private void OnCameraFrame(ARCameraFrameEventArgs args)
        {
            if (configApplied || cameraManager == null)
            {
                return;
            }

            configApplied = true;
            SelectBestFramerateConfig();
        }

        private void SelectBestFramerateConfig()
        {
            using NativeArray<XRCameraConfiguration> configs = cameraManager.GetConfigurations(Allocator.Temp);
            if (!configs.IsCreated || configs.Length == 0)
            {
                return;
            }

            XRCameraConfiguration? best = null;
            int bestFps = 0;
            int bestPixels = 0;

            for (int i = 0; i < configs.Length; i++)
            {
                XRCameraConfiguration cfg = configs[i];
                int fps = cfg.framerate ?? 30;
                int pixels = cfg.width * cfg.height;
                if (cfg.width < 640)
                {
                    continue;
                }

                if (fps > bestFps || (fps == bestFps && pixels > bestPixels && pixels <= 1920 * 1080))
                {
                    best = cfg;
                    bestFps = fps;
                    bestPixels = pixels;
                }
            }

            if (best.HasValue && bestFps > 30)
            {
                cameraManager.currentConfiguration = best.Value;
            }
        }

        private void OnStateChanged(ARSessionStateChangedEventArgs args)
        {
            if (args.state == ARSessionState.Unsupported)
            {
                ShowFatal(ARPreflight.UnsupportedMessage);
            }
        }

        private void ShowFatal(string message)
        {
            if (errorShown)
            {
                return;
            }

            errorShown = true;
            GameManager game = GameManager.Instance;
            if (game == null)
            {
                Debug.LogError($"[ARSessionWatcher] {message}");
                return;
            }

            game.UI.Dialog.Show("AR недоступен", message, "На карту", ReturnToMap);
        }

        private static void ReturnToMap()
        {
            GameManager.Instance?.ReturnToMap();
        }
    }
}
