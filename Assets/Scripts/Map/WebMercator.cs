using System;

namespace Mothlight.Map
{
    public static class WebMercator
    {
        public const int TileSize = 256;
        private const double MaxLatitude = 85.05112878;
        private const double EquatorMetersPerPixelAtZoom0 = 2 * Math.PI * GeoCoordinate.EarthRadiusMeters / TileSize;

        public static double WorldSize(double zoom) => TileSize * Math.Pow(2, zoom);

        public static (double x, double y) ToGlobalPixel(GeoCoordinate point, double zoom)
        {
            double lat = Math.Clamp(point.Latitude, -MaxLatitude, MaxLatitude);
            double size = WorldSize(zoom);
            double x = (point.Longitude + 180.0) / 360.0 * size;
            double sinLat = Math.Sin(lat * Math.PI / 180.0);
            double y = (0.5 - Math.Log((1 + sinLat) / (1 - sinLat)) / (4 * Math.PI)) * size;
            return (x, y);
        }

        public static GeoCoordinate FromGlobalPixel(double x, double y, double zoom)
        {
            double size = WorldSize(zoom);
            double rawLon = x / size * 360.0 - 180.0;
            double longitude = ((rawLon + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;
            double n = Math.PI - 2 * Math.PI * y / size;
            double latitude = Math.Clamp(180.0 / Math.PI * Math.Atan(Math.Sinh(n)), -MaxLatitude, MaxLatitude);
            return new GeoCoordinate(latitude, longitude);
        }

        public static double MetersPerPixel(double latitude, double zoom)
        {
            double clampedLat = Math.Clamp(latitude, -MaxLatitude, MaxLatitude);
            return EquatorMetersPerPixelAtZoom0 * Math.Cos(clampedLat * Math.PI / 180.0) / Math.Pow(2, zoom);
        }

        public static int TileCount(int zoom) => 1 << zoom;
    }
}
