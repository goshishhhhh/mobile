using System;
using UnityEngine;

namespace Mothlight.Core
{
    public enum HapticPattern
    {
        Click,
        Tick,
        Miss,
        Success,
        Heavy
    }

    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool initialized;
        private static int sdkInt;
        private static AndroidJavaObject vibrator;
        private static AndroidJavaClass effectClass;
#endif

        public static void Play(HapticPattern pattern)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (TryPlayAndroid(pattern))
            {
                return;
            }

            if (pattern == HapticPattern.Success || pattern == HapticPattern.Heavy)
            {
                Handheld.Vibrate();
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (pattern == HapticPattern.Success || pattern == HapticPattern.Heavy)
            {
                Handheld.Vibrate();
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool TryPlayAndroid(HapticPattern pattern)
        {
            EnsureInit();
            if (vibrator == null || sdkInt < 26 || effectClass == null)
            {
                return false;
            }

            try
            {
                AndroidJavaObject effect = pattern switch
                {
                    HapticPattern.Click => effectClass.CallStatic<AndroidJavaObject>("createOneShot", 12L, 70),
                    HapticPattern.Tick => effectClass.CallStatic<AndroidJavaObject>("createOneShot", 14L, 95),
                    HapticPattern.Miss => effectClass.CallStatic<AndroidJavaObject>("createOneShot", 38L, 160),
                    HapticPattern.Success => effectClass.CallStatic<AndroidJavaObject>(
                        "createWaveform", new[] { 0L, 24L, 48L, 36L }, new[] { 0, 150, 0, 210 }, -1),
                    HapticPattern.Heavy => effectClass.CallStatic<AndroidJavaObject>(
                        "createWaveform", new[] { 0L, 55L, 35L, 75L }, new[] { 0, 220, 0, 255 }, -1),
                    _ => null
                };

                if (effect == null)
                {
                    return false;
                }

                vibrator.Call("vibrate", effect);
                effect.Dispose();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void EnsureInit()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            try
            {
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                sdkInt = version.GetStatic<int>("SDK_INT");
                if (sdkInt < 26)
                {
                    return;
                }

                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                if (activity == null)
                {
                    return;
                }

                AndroidJavaObject candidate;
                if (sdkInt >= 31)
                {
                    using AndroidJavaObject manager = activity.Call<AndroidJavaObject>("getSystemService", "vibrator_manager");
                    candidate = manager?.Call<AndroidJavaObject>("getDefaultVibrator");
                }
                else
                {
                    candidate = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }

                if (candidate == null)
                {
                    return;
                }

                if (!candidate.Call<bool>("hasVibrator"))
                {
                    candidate.Dispose();
                    return;
                }

                vibrator = candidate;
                effectClass = new AndroidJavaClass("android.os.VibrationEffect");
            }
            catch (Exception)
            {
                vibrator?.Dispose();
                vibrator = null;
                effectClass?.Dispose();
                effectClass = null;
            }
        }
#endif
    }
}
