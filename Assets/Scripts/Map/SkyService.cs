using System;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Map
{
    public class SkyService : MonoBehaviour
    {
        [SerializeField] private LocationService location;
        [SerializeField] private float refreshInterval = 1f;

        private SkyState current;
        private bool hasState;
        private float nextRefresh;
        private int debugIndex;

        private static readonly (string name, double altitude, bool rising, bool deep)[] DebugSkies =
        {
            ("автоматически", 0, false, false),
            ("день", 40, false, false),
            ("рассвет", 2, true, false),
            ("сумерки", 2, false, false),
            ("ночь", -25, false, false),
            ("глубокая ночь", -35, false, true)
        };

        public event Action PhaseChanged;

        public SkyState Current
        {
            get
            {
                EnsureState();
                return current;
            }
        }

        public bool IsDebugOverride => debugIndex != 0;

        public string DebugName => DebugSkies[debugIndex].name;

        public void CycleDebugSky()
        {
            debugIndex = (debugIndex + 1) % DebugSkies.Length;
            Refresh();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextRefresh)
            {
                return;
            }

            nextRefresh = Time.unscaledTime + refreshInterval;
            Refresh();
        }

        private void EnsureState()
        {
            if (!hasState)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            SkyState state;
            if (debugIndex != 0)
            {
                (string _, double altitude, bool rising, bool deep) = DebugSkies[debugIndex];
                state = SkyClock.FromAltitude(altitude, rising, deep);
            }
            else
            {
                GeoCoordinate? place = location != null && location.HasPosition ? location.Position : null;
                state = SkyClock.Evaluate(place, DateTime.UtcNow);
            }

            bool phaseChanged = hasState && state.Mask != current.Mask;
            current = state;
            hasState = true;
            if (phaseChanged)
            {
                PhaseChanged?.Invoke();
            }
        }
    }
}
