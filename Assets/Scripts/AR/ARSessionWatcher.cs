using Mothlight.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

namespace Mothlight.AR
{
    public class ARSessionWatcher : MonoBehaviour
    {
        public static string ActiveCameraConfigLabel => "auto";

        [SerializeField] private Button backButton;
        private ARCameraManager cameraManager;
        private bool errorShown;

        private void Awake()
        {
            bool terrarium = GameManager.Instance != null && GameManager.Instance.IsTerrariumMode;
            backButton.onClick.AddListener(terrarium ? ReturnToMenu : ReturnToMap);
            if (terrarium)
            {
                TMP_Text label = backButton.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = "< В меню";
                }
            }

            ARSession session = FindAnyObjectByType<ARSession>();
            if (session != null)
            {
                session.matchFrameRateRequested = true;
            }

            cameraManager = FindAnyObjectByType<ARCameraManager>();
            if (cameraManager != null)
            {
                cameraManager.requestedBackgroundRenderingMode = terrarium
                    ? CameraBackgroundRenderingMode.AfterOpaques
                    : CameraBackgroundRenderingMode.BeforeOpaques;
            }
        }

        private void OnEnable()
        {
            ARSession.stateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            ARSession.stateChanged -= OnStateChanged;
        }

        private void Start()
        {
            ARSession session = FindAnyObjectByType<ARSession>();
            if (session != null)
            {
                session.matchFrameRateRequested = true;
            }

            if (Application.platform == RuntimePlatform.Android && !Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                ShowFatal(ARPreflight.CameraDeniedMessage);
                return;
            }

            OnStateChanged(new ARSessionStateChangedEventArgs(ARSession.state));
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

            bool terrarium = game.IsTerrariumMode;
            game.UI.Dialog.Show(
                "AR недоступен",
                message,
                terrarium ? "В меню" : "На карту",
                terrarium ? ReturnToMenu : ReturnToMap);
        }

        private static void ReturnToMap()
        {
            GameManager.Instance?.ReturnToMap();
        }

        private static void ReturnToMenu()
        {
            GameManager.Instance?.GoToMenu();
        }
    }
}
