using System;
using System.Collections;
using Mothlight.Core;
using UnityEngine;
using UnityEngine.Android;

namespace Mothlight.Map
{
    public class LocationService : MonoBehaviour
    {
        [SerializeField] private SettingsService settings;

        [Header("GPS")]
        [Tooltip("Желаемая точность, метры.")]
        [SerializeField] private float desiredAccuracy = 5f;
        [Tooltip("Минимальное перемещение для обновления координат, метры.")]
        [SerializeField] private float updateDistance = 2f;
        [Tooltip("Сколько ждать первый сигнал GPS, секунды.")]
        [SerializeField] private float startTimeout = 20f;

        [Header("Защита")]
        [SerializeField] private float maxPlausibleSpeed = 50f;
        [SerializeField] private float jitterDistance = 60f;
        [SerializeField] private int readingsToAcceptJump = 3;
        [Tooltip("Как часто проверять подмену местоположения, секунды.")]
        [SerializeField] private float mockCheckInterval = 5f;

        private Coroutine startRoutine;
        private double lastTimestamp;
        private double lastAcceptedTimestamp;
        private bool lastDebugFlag;
        private float lastFixRealtime = float.NegativeInfinity;
        private float nextMockCheck;
        private GeoCoordinate jumpCandidate;
        private int jumpConfirmations;

        public event Action<LocationStatus> StatusChanged;
        public event Action<GeoCoordinate> PositionChanged;

        public LocationStatus Status { get; private set; } = LocationStatus.Stopped;
        public GeoCoordinate Position { get; private set; }
        public bool HasPosition { get; private set; }

        public float Accuracy { get; private set; }

        public float FixAge => Time.realtimeSinceStartup - lastFixRealtime;

        public bool IsDebug => Status == LocationStatus.Debug;

        public bool IsFailed => Status is LocationStatus.PermissionDenied
            or LocationStatus.ServiceDisabled or LocationStatus.Unavailable or LocationStatus.Spoofed;

        private void OnEnable()
        {
            settings.Changed += OnSettingsChanged;
            lastDebugFlag = settings.DebugGps;
        }

        private void OnDisable()
        {
            settings.Changed -= OnSettingsChanged;
        }

        public void StartTracking()
        {
            if (startRoutine != null)
            {
                StopCoroutine(startRoutine);
                startRoutine = null;
            }

            if (settings.DebugGps)
            {
                StopRealGps();
                Accuracy = 0f;
                SetPosition(new GeoCoordinate(settings.FakeLatitude, settings.FakeLongitude));
                SetStatus(LocationStatus.Debug);
                return;
            }

            startRoutine = StartCoroutine(StartRealGps());
        }

        public void SetFakePosition(GeoCoordinate position)
        {
            if (!IsDebug)
            {
                return;
            }

            settings.SetFakePosition(position.Latitude, position.Longitude);
            SetPosition(position);
        }

        private void Update()
        {
            if (Status is not (LocationStatus.Running or LocationStatus.Spoofed))
            {
                return;
            }

            if (!Input.location.isEnabledByUser)
            {
                StopRealGps();
                SetStatus(LocationStatus.ServiceDisabled);
                return;
            }

            if (Input.location.status != LocationServiceStatus.Running)
            {
                StopRealGps();
                SetStatus(LocationStatus.Unavailable);
                return;
            }

            if (Time.realtimeSinceStartup >= nextMockCheck)
            {
                nextMockCheck = Time.realtimeSinceStartup + mockCheckInterval;
                SetStatus(MockLocationDetector.IsLocationMocked() ? LocationStatus.Spoofed : LocationStatus.Running);
            }

            if (Status != LocationStatus.Running)
            {
                return;
            }

            LocationInfo data = Input.location.lastData;
            if (data.timestamp > lastTimestamp)
            {
                lastTimestamp = data.timestamp;
                OnReading(new GeoCoordinate(data.latitude, data.longitude), data.horizontalAccuracy, data.timestamp);
            }
        }

        private void OnReading(GeoCoordinate reading, float accuracy, double timestamp)
        {
            if (HasPosition && !IsPlausible(reading, timestamp))
            {
                return;
            }

            Accuracy = accuracy;
            lastAcceptedTimestamp = timestamp;
            SetPosition(reading);
        }

        private bool IsPlausible(GeoCoordinate reading, double timestamp)
        {
            double distance = reading.DistanceTo(Position);
            double seconds = Math.Max(timestamp - lastAcceptedTimestamp, 1.0);
            if (distance <= jitterDistance || distance / seconds <= maxPlausibleSpeed)
            {
                jumpConfirmations = 0;
                return true;
            }

            bool sameJump = jumpConfirmations > 0 && reading.DistanceTo(jumpCandidate) <= jitterDistance;
            jumpConfirmations = sameJump ? jumpConfirmations + 1 : 1;
            jumpCandidate = reading;

            if (jumpConfirmations >= readingsToAcceptJump)
            {
                jumpConfirmations = 0;
                return true;
            }

            Debug.LogWarning($"[LocationService] Отброшен скачок на {distance:0} м за {seconds:0.0} с.");
            return false;
        }

        private IEnumerator StartRealGps()
        {
            SetStatus(LocationStatus.Starting);
            HasPosition = false;

            if (Application.platform == RuntimePlatform.Android && !Permission.HasUserAuthorizedPermission(Permission.FineLocation))
            {
                bool? granted = null;
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => granted = true;
                callbacks.PermissionDenied += _ => granted = false;
                callbacks.PermissionRequestDismissed += _ => granted = false;
                Permission.RequestUserPermission(Permission.FineLocation, callbacks);

                while (granted == null)
                {
                    yield return null;
                }

                if (granted == false)
                {
                    SetStatus(LocationStatus.PermissionDenied);
                    yield break;
                }
            }

            if (!Input.location.isEnabledByUser)
            {
                SetStatus(LocationStatus.ServiceDisabled);
                yield break;
            }

            Input.location.Start(desiredAccuracy, updateDistance);

            float deadline = Time.realtimeSinceStartup + startTimeout;
            while (Input.location.status == LocationServiceStatus.Initializing && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            if (Input.location.status != LocationServiceStatus.Running)
            {
                StopRealGps();
                SetStatus(LocationStatus.Unavailable);
                yield break;
            }

            lastTimestamp = 0;
            jumpConfirmations = 0;
            nextMockCheck = 0f;
            SetStatus(LocationStatus.Running);
            startRoutine = null;
        }

        private void StopRealGps()
        {
            if (Input.location.status != LocationServiceStatus.Stopped)
            {
                Input.location.Stop();
            }
        }

        private void OnSettingsChanged()
        {
            bool debug = settings.DebugGps;
            if (debug != lastDebugFlag)
            {
                lastDebugFlag = debug;
                StartTracking();
            }
        }

        private void SetPosition(GeoCoordinate position)
        {
            Position = position;
            HasPosition = true;
            lastFixRealtime = Time.realtimeSinceStartup;
            PositionChanged?.Invoke(position);
        }

        private void SetStatus(LocationStatus status)
        {
            if (Status == status)
            {
                return;
            }

            Status = status;
            StatusChanged?.Invoke(status);
        }
    }
}
