using System;
using UnityEngine;
using UnityEngine.Android;

namespace Mothlight.Map
{
    public static class MockLocationDetector
    {
        private const int ApiIsMockAvailable = 31;
        private static readonly string[] Providers = { "gps", "network", "fused" };

        public static bool IsLocationMocked()
        {
            if (Application.platform != RuntimePlatform.Android)
            {
                return false;
            }

            try
            {
                int sdk;
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    sdk = version.GetStatic<int>("SDK_INT");
                }

                using AndroidJavaObject manager = AndroidApplication.currentActivity.Call<AndroidJavaObject>("getSystemService", "location");
                foreach (string provider in Providers)
                {
                    if (IsProviderMocked(manager, provider, sdk))
                    {
                        return true;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MockLocationDetector] Проверка недоступна: {e.Message}");
            }

            return false;
        }

        private static bool IsProviderMocked(AndroidJavaObject manager, string provider, int sdk)
        {
            try
            {
                using AndroidJavaObject location = manager.Call<AndroidJavaObject>("getLastKnownLocation", provider);
                if (location == null)
                {
                    return false;
                }

                return sdk >= ApiIsMockAvailable ? location.Call<bool>("isMock") : location.Call<bool>("isFromMockProvider");
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
