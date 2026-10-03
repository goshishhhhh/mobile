using System;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Map
{
    public readonly struct SkyState
    {
        public SkyState(ActiveTime phase, ActiveTime mask, float nightFactor, double sunAltitude,
            DateTime? nextSunEventLocal, bool nextEventIsSunset)
        {
            Phase = phase;
            Mask = mask;
            NightFactor = nightFactor;
            SunAltitude = sunAltitude;
            NextSunEventLocal = nextSunEventLocal;
            NextEventIsSunset = nextEventIsSunset;
        }

        public ActiveTime Phase { get; }

        public ActiveTime Mask { get; }

        public float NightFactor { get; }

        public double SunAltitude { get; }

        public DateTime? NextSunEventLocal { get; }

        public bool NextEventIsSunset { get; }

        public bool IsDeepNight => (Mask & ActiveTime.DeepNight) != 0;

        public string PhaseName
        {
            get
            {
                if (IsDeepNight)
                {
                    return "глубокая ночь";
                }

                return Phase switch
                {
                    ActiveTime.Dawn => "рассвет",
                    ActiveTime.Day => "день",
                    ActiveTime.Dusk => "сумерки",
                    _ => "ночь"
                };
            }
        }

        public string NextSunEventText => NextSunEventLocal.HasValue
            ? $"{(NextEventIsSunset ? "закат" : "восход")} в {NextSunEventLocal.Value:HH:mm}"
            : string.Empty;
    }

    public static class SkyClock
    {
        private const double DayAltitude = 6.0;
        private const double NightAltitude = -6.0;
        private const double DeepNightHalfWidthHours = 2.5;
        private const double DegreesPerHour = 15.0;
        private const double NightFactorTop = 6.0;
        private const double NightFactorSpan = 14.0;
        private const double FallbackLatitude = 50.0;

        public static SkyState Evaluate(GeoCoordinate? place, DateTime utcNow)
        {
            GeoCoordinate where = place ?? EstimatePlace(utcNow);
            SolarCalculator.SunPosition sun = SolarCalculator.GetPosition(where.Latitude, where.Longitude, utcNow);
            return Build(sun.AltitudeDeg, sun.IsRising, sun.HourAngleDeg, where, utcNow);
        }

        public static SkyState FromAltitude(double altitudeDeg, bool rising, bool deepNight)
        {
            double hourAngle = deepNight ? 180.0 : (rising ? -90.0 : 90.0);
            return Build(altitudeDeg, rising, hourAngle, null, DateTime.UtcNow);
        }

        private static SkyState Build(double altitude, bool rising, double hourAngle, GeoCoordinate? where, DateTime utcNow)
        {
            ActiveTime phase;
            if (altitude >= DayAltitude)
            {
                phase = ActiveTime.Day;
            }
            else if (altitude >= NightAltitude)
            {
                phase = rising ? ActiveTime.Dawn : ActiveTime.Dusk;
            }
            else
            {
                phase = ActiveTime.Night;
            }

            ActiveTime mask = phase;
            if (phase == ActiveTime.Night)
            {
                double hoursFromMidnight = (180.0 - Math.Abs(hourAngle)) / DegreesPerHour;
                if (hoursFromMidnight <= DeepNightHalfWidthHours)
                {
                    mask |= ActiveTime.DeepNight;
                }
            }

            double t = Math.Clamp((NightFactorTop - altitude) / NightFactorSpan, 0.0, 1.0);
            float nightFactor = (float)(t * t * (3.0 - 2.0 * t));

            DateTime? eventLocal = null;
            bool isSunset = false;
            if (where.HasValue)
            {
                eventLocal = NextSunEvent(where.Value, utcNow, out isSunset);
            }

            return new SkyState(phase, mask, nightFactor, altitude, eventLocal, isSunset);
        }

        private static DateTime? NextSunEvent(GeoCoordinate place, DateTime utcNow, out bool isSunset)
        {
            DateTime best = DateTime.MaxValue;
            isSunset = false;
            for (int day = -1; day <= 1; day++)
            {
                if (!SolarCalculator.TryGetSunTimes(place.Latitude, place.Longitude, utcNow.AddDays(day), out DateTime rise, out DateTime set))
                {
                    continue;
                }

                if (rise > utcNow && rise < best)
                {
                    best = rise;
                    isSunset = false;
                }

                if (set > utcNow && set < best)
                {
                    best = set;
                    isSunset = true;
                }
            }

            return best == DateTime.MaxValue ? null : TimeZoneInfo.ConvertTimeFromUtc(best, TimeZoneInfo.Local);
        }

        public static GeoCoordinate EstimatePlace(DateTime utcNow)
        {
            double offsetHours = TimeZoneInfo.Local.GetUtcOffset(utcNow).TotalHours;
            return new GeoCoordinate(FallbackLatitude, Mathf.Clamp((float)(offsetHours * DegreesPerHour), -180f, 180f));
        }
    }
}
