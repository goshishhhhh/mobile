using System;

namespace Mothlight.Map
{
    public static class SolarCalculator
    {
        private const double DegToRad = Math.PI / 180.0;
        private const double RadToDeg = 180.0 / Math.PI;
        private const double JulianDayAtOaEpoch = 2415018.5;
        private const double J2000 = 2451545.0;
        private const double DaysPerCentury = 36525.0;
        private const double MinutesPerDay = 1440.0;
        private const double SunriseZenith = 90.833;

        public readonly struct SunPosition
        {
            public SunPosition(double altitudeDeg, double hourAngleDeg)
            {
                AltitudeDeg = altitudeDeg;
                HourAngleDeg = hourAngleDeg;
            }

            public double AltitudeDeg { get; }

            public double HourAngleDeg { get; }

            public bool IsRising => HourAngleDeg < 0.0;
        }

        public static SunPosition GetPosition(double latitudeDeg, double longitudeDeg, DateTime utc)
        {
            Astronomy(utc, out double declination, out double equationOfTime);

            double minutesUtc = utc.TimeOfDay.TotalMinutes;
            double trueSolarTime = (minutesUtc + equationOfTime + 4.0 * longitudeDeg) % MinutesPerDay;
            if (trueSolarTime < 0.0)
            {
                trueSolarTime += MinutesPerDay;
            }

            double hourAngle = trueSolarTime / 4.0 - 180.0;
            double lat = latitudeDeg * DegToRad;
            double sinAltitude = Math.Sin(lat) * Math.Sin(declination)
                                 + Math.Cos(lat) * Math.Cos(declination) * Math.Cos(hourAngle * DegToRad);
            double altitude = Math.Asin(Math.Clamp(sinAltitude, -1.0, 1.0)) * RadToDeg;
            return new SunPosition(altitude, hourAngle);
        }

        public static bool TryGetSunTimes(double latitudeDeg, double longitudeDeg, DateTime utcDay,
            out DateTime sunriseUtc, out DateTime sunsetUtc)
        {
            DateTime date = utcDay.Date;
            DateTime solarNoon = date.AddMinutes(MinutesPerDay / 2.0 - 4.0 * longitudeDeg);
            Astronomy(solarNoon, out double declination, out double equationOfTime);

            double lat = latitudeDeg * DegToRad;
            double cosHourAngle = (Math.Cos(SunriseZenith * DegToRad) - Math.Sin(lat) * Math.Sin(declination))
                                  / (Math.Cos(lat) * Math.Cos(declination));
            if (!(cosHourAngle >= -1.0 && cosHourAngle <= 1.0))
            {
                sunriseUtc = sunsetUtc = default;
                return false;
            }

            double hourAngle = Math.Acos(cosHourAngle) * RadToDeg;
            double sunriseMinutes = 720.0 - 4.0 * (longitudeDeg + hourAngle) - equationOfTime;
            double sunsetMinutes = 720.0 - 4.0 * (longitudeDeg - hourAngle) - equationOfTime;
            sunriseUtc = DateTime.SpecifyKind(date.AddMinutes(sunriseMinutes), DateTimeKind.Utc);
            sunsetUtc = DateTime.SpecifyKind(date.AddMinutes(sunsetMinutes), DateTimeKind.Utc);
            return true;
        }

        private static void Astronomy(DateTime utc, out double declination, out double equationOfTime)
        {
            double julianDay = utc.ToOADate() + JulianDayAtOaEpoch;
            double t = (julianDay - J2000) / DaysPerCentury;

            double meanLongitude = Mod360(280.46646 + t * (36000.76983 + t * 0.0003032));
            double meanAnomaly = 357.52911 + t * (35999.05029 - 0.0001537 * t);
            double eccentricity = 0.016708634 - t * (0.000042037 + 0.0000001267 * t);
            double m = meanAnomaly * DegToRad;

            double center = Math.Sin(m) * (1.914602 - t * (0.004817 + 0.000014 * t))
                            + Math.Sin(2 * m) * (0.019993 - 0.000101 * t)
                            + Math.Sin(3 * m) * 0.000289;
            double trueLongitude = meanLongitude + center;
            double omega = 125.04 - 1934.136 * t;
            double apparentLongitude = trueLongitude - 0.00569 - 0.00478 * Math.Sin(omega * DegToRad);

            double meanObliquity = 23.0 + (26.0 + (21.448 - t * (46.815 + t * (0.00059 - t * 0.001813))) / 60.0) / 60.0;
            double obliquity = (meanObliquity + 0.00256 * Math.Cos(omega * DegToRad)) * DegToRad;

            declination = Math.Asin(Math.Sin(obliquity) * Math.Sin(apparentLongitude * DegToRad));

            double y = Math.Tan(obliquity / 2.0);
            y *= y;
            double l0 = meanLongitude * DegToRad;
            equationOfTime = 4.0 * RadToDeg * (y * Math.Sin(2 * l0)
                                               - 2.0 * eccentricity * Math.Sin(m)
                                               + 4.0 * eccentricity * y * Math.Sin(m) * Math.Cos(2 * l0)
                                               - 0.5 * y * y * Math.Sin(4 * l0)
                                               - 1.25 * eccentricity * eccentricity * Math.Sin(2 * m));
        }

        private static double Mod360(double degrees)
        {
            double r = degrees % 360.0;
            return r < 0.0 ? r + 360.0 : r;
        }
    }
}
