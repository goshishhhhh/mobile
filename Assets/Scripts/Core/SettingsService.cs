using System;
using System.Globalization;
using UnityEngine;

namespace Mothlight.Core
{
    public class SettingsService : MonoBehaviour
    {
        private const string DebugGpsKey = "settings.debugGps";
        private const string FakeLatitudeKey = "settings.fakeLatitude";
        private const string FakeLongitudeKey = "settings.fakeLongitude";
        private const string VolumeKey = "settings.volume";
        private const string VibrationKey = "settings.vibration";
        private const string TutorialSeenKey = "settings.tutorialSeen";
        private const int TrueValue = 1;
        private const int FalseValue = 0;

        [Header("Значения по умолчанию")]
        [SerializeField] private double defaultFakeLatitude = 55.7558;
        [SerializeField] private double defaultFakeLongitude = 37.6173;
        [Range(0f, 1f)]
        [SerializeField] private float defaultVolume = 1f;

        public event Action Changed;

        public bool DebugGps
        {
            get => DebugTools.Available
                   && PlayerPrefs.GetInt(DebugGpsKey, Application.isEditor ? TrueValue : FalseValue) == TrueValue;
            set => SetInt(DebugGpsKey, value ? TrueValue : FalseValue);
        }

        public double FakeLatitude
        {
            get => GetDouble(FakeLatitudeKey, defaultFakeLatitude);
            set => SetDouble(FakeLatitudeKey, value);
        }

        public double FakeLongitude
        {
            get => GetDouble(FakeLongitudeKey, defaultFakeLongitude);
            set => SetDouble(FakeLongitudeKey, value);
        }

        public float Volume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, defaultVolume);
            set
            {
                PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
                ApplyVolume();
                SaveAndNotify();
            }
        }

        public bool TutorialSeen
        {
            get => PlayerPrefs.GetInt(TutorialSeenKey, FalseValue) == TrueValue;
            set => SetInt(TutorialSeenKey, value ? TrueValue : FalseValue);
        }

        public bool Vibration
        {
            get => PlayerPrefs.GetInt(VibrationKey, TrueValue) == TrueValue;
            set => SetInt(VibrationKey, value ? TrueValue : FalseValue);
        }

        private void Awake()
        {
            ApplyVolume();
        }

        public void SetFakePosition(double latitude, double longitude)
        {
            PlayerPrefs.SetString(FakeLatitudeKey, latitude.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.SetString(FakeLongitudeKey, longitude.ToString(CultureInfo.InvariantCulture));
            SaveAndNotify();
        }

        public void Vibrate() => Vibrate(HapticPattern.Success);

        public void Vibrate(HapticPattern pattern)
        {
            if (Vibration)
            {
                Haptics.Play(pattern);
            }
        }

        private void ApplyVolume()
        {
            AudioListener.volume = Volume;
        }

        private void SetInt(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            SaveAndNotify();
        }

        private static double GetDouble(string key, double fallback)
        {
            string raw = PlayerPrefs.GetString(key, string.Empty);
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : fallback;
        }

        private void SetDouble(string key, double value)
        {
            PlayerPrefs.SetString(key, value.ToString(CultureInfo.InvariantCulture));
            SaveAndNotify();
        }

        private void SaveAndNotify()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
