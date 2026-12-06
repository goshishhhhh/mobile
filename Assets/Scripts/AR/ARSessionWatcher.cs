using Mothlight.Core;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

namespace Mothlight.AR
{
    public class ARSessionWatcher : MonoBehaviour
    {
        [SerializeField] private Button backButton;
        private bool errorShown;

        private void Awake()
        {
            backButton.onClick.AddListener(ReturnToMap);
            ARCameraManager camManager = FindAnyObjectByType<ARCameraManager>();
            if (camManager != null)
            {
                camManager.requestedBackgroundRenderingMode = CameraBackgroundRenderingMode.BeforeOpaques;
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
                session.matchFrameRateRequested = false;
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

            game.UI.Dialog.Show("AR недоступен", message, "На карту", ReturnToMap);
        }

        private static void ReturnToMap()
        {
            GameManager.Instance?.ReturnToMap();
        }
    }
}
