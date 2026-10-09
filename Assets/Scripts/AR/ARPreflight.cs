using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.XR.ARFoundation;

namespace Mothlight.AR
{
    public class ARPreflight : MonoBehaviour
    {
        public const string CameraDeniedMessage =
            "Чтобы ловить духов, игре нужна камера. Разрешите доступ к камере в настройках телефона.";
        public const string UnsupportedMessage =
            "Это устройство не поддерживает ARCore, поэтому AR-поимка недоступна. Бестиарий и карта продолжают работать.";
        public const string InstallFailedMessage =
            "Для AR нужны «Сервисы Google Play для AR». Установите или обновите их в Google Play и попробуйте снова.";

        public bool IsRunning { get; private set; }

        public void Run(Action onReady, Action<string> onError)
        {
            if (IsRunning)
            {
                return;
            }

            StartCoroutine(RunRoutine(onReady, onError));
        }

        private IEnumerator RunRoutine(Action onReady, Action<string> onError)
        {
            IsRunning = true;
            string error = null;

            if (Application.platform == RuntimePlatform.Android && !Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                bool? granted = null;
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => granted = true;
                callbacks.PermissionDenied += _ => granted = false;
                callbacks.PermissionRequestDismissed += _ => granted = false;
                Permission.RequestUserPermission(Permission.Camera, callbacks);

                while (granted == null)
                {
                    yield return null;
                }

                if (granted == false)
                {
                    error = CameraDeniedMessage;
                }
            }

            if (error == null)
            {
                if (ARSession.state is ARSessionState.None or ARSessionState.CheckingAvailability)
                {
                    yield return ARSession.CheckAvailability();
                }

                if (ARSession.state == ARSessionState.NeedsInstall)
                {
                    yield return ARSession.Install();
                }

                if (ARSession.state == ARSessionState.Unsupported)
                {
                    error = UnsupportedMessage;
                }
                else if (ARSession.state is ARSessionState.NeedsInstall or ARSessionState.Installing)
                {
                    error = InstallFailedMessage;
                }
            }

            IsRunning = false;
            if (error == null)
            {
                onReady?.Invoke();
            }
            else
            {
                onError?.Invoke(error);
            }
        }
    }
}
