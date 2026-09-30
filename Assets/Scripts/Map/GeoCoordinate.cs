using System;
using System.Globalization;

namespace Mothlight.Map
{
    [Serializable]
    public readonly struct GeoCoordinate
    {
        public const double EarthRadiusMeters = 6371000.0;
        private const double DegToRad = Math.PI / 180.0;
        private const double RadToDeg = 180.0 / Math.PI;

        public GeoCoordinate(double latitude, double longitude)
        {
            Latitude = latitude;
            Longitude = longitude;
        }

        public double Latitude { get; }
        public double Longitude { get; }

        public double DistanceTo(GeoCoordinate other)
        {
            double dLat = (other.Latitude - Latitude) * DegToRad;
            double dLon = (other.Longitude - Longitude) * DegToRad;
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                       + Math.Cos(Latitude * DegToRad) * Math.Cos(other.Latitude * DegToRad)
                       * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 2 * EarthRadiusMeters * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        public GeoCoordinate Offset(double northMeters, double eastMeters)
        {
            double dLat = northMeters / EarthRadiusMeters * RadToDeg;
            double dLon = eastMeters / (EarthRadiusMeters * Math.Cos(Latitude * DegToRad)) * RadToDeg;
            return new GeoCoordinate(Latitude + dLat, Longitude + dLon);
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:F6}, {1:F6}", Latitude, Longitude);
        }
    }
}
