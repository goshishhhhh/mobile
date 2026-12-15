using System;
using System.Collections.Generic;
using Mothlight.Data;

namespace Mothlight.Map
{
    public sealed class SpawnGrid
    {
        private const double MaxLatitude = 85.05112878;
        private const double DegToRad = Math.PI / 180.0;
        private const double RadToDeg = 180.0 / Math.PI;
        private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

        private readonly double cellSize;
        private readonly int minPerCell;
        private readonly int maxPerCell;
        private readonly int windowMinutes;
        private readonly int salt;

        public SpawnGrid(double cellSizeMercatorMeters, int minPerCell, int maxPerCell, int windowMinutes, int salt)
        {
            cellSize = cellSizeMercatorMeters;
            this.minPerCell = minPerCell;
            this.maxPerCell = maxPerCell;
            this.windowMinutes = windowMinutes;
            this.salt = salt;
        }

        public long WindowAt(DateTime utc)
        {
            long minutes = new DateTimeOffset(utc).ToUnixTimeSeconds() / 60;
            return minutes / windowMinutes;
        }

        public DateTime WindowEnd(long window)
        {
            return DateTimeOffset.FromUnixTimeSeconds((window + 1) * windowMinutes * 60L).UtcDateTime;
        }

        public List<SpawnPoint> PointsAround(GeoCoordinate center, double radiusMeters, long window,
            Func<float, CreatureData> pick)
        {
            var result = new List<SpawnPoint>();
            double clampedLat = Math.Clamp(center.Latitude, -MaxLatitude, MaxLatitude);
            GeoCoordinate safeCenter = new(clampedLat, center.Longitude);
            (double mx, double my) = ToMercator(safeCenter);
            double radiusMercator = Math.Min(radiusMeters / Math.Cos(clampedLat * DegToRad), cellSize * 64.0);

            long minX = (long)Math.Floor((mx - radiusMercator) / cellSize);
            long maxX = (long)Math.Floor((mx + radiusMercator) / cellSize);
            long minY = (long)Math.Floor((my - radiusMercator) / cellSize);
            long maxY = (long)Math.Floor((my + radiusMercator) / cellSize);
            DateTime expires = WindowEnd(window);

            for (long cy = minY; cy <= maxY; cy++)
            {
                for (long cx = minX; cx <= maxX; cx++)
                {
                    var random = new Random(Seed(cx, cy, window));
                    int count = random.Next(minPerCell, maxPerCell + 1);
                    for (int i = 0; i < count; i++)
                    {
                        double px = (cx + random.NextDouble()) * cellSize;
                        double py = (cy + random.NextDouble()) * cellSize;
                        float roll = (float)random.NextDouble();

                        GeoCoordinate position = FromMercator(px, py);
                        if (position.DistanceTo(center) > radiusMeters)
                        {
                            continue;
                        }

                        CreatureData creature = pick(roll);
                        if (creature != null)
                        {
                            result.Add(new SpawnPoint($"{window}:{cx}:{cy}:{i}", window, position, creature, expires));
                        }
                    }
                }
            }

            return result;
        }

        private int Seed(long cx, long cy, long window)
        {
            ulong h = (ulong)cx * GoldenGamma;
            h ^= (ulong)cy * 0xC2B2AE3D27D4EB4FUL;
            h ^= (ulong)window * 0x165667B19E3779F9UL;
            h ^= (ulong)salt;
            h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9UL;
            h = (h ^ (h >> 27)) * 0x94D049BB133111EBUL;
            h ^= h >> 31;
            return unchecked((int)h);
        }

        private static (double x, double y) ToMercator(GeoCoordinate point)
        {
            double clampedLat = Math.Clamp(point.Latitude, -MaxLatitude, MaxLatitude);
            double x = GeoCoordinate.EarthRadiusMeters * point.Longitude * DegToRad;
            double y = GeoCoordinate.EarthRadiusMeters * Math.Log(Math.Tan(Math.PI / 4 + clampedLat * DegToRad / 2));
            return (x, y);
        }

        private static GeoCoordinate FromMercator(double x, double y)
        {
            double longitude = x / GeoCoordinate.EarthRadiusMeters * RadToDeg;
            double latitude = (2 * Math.Atan(Math.Exp(y / GeoCoordinate.EarthRadiusMeters)) - Math.PI / 2) * RadToDeg;
            return new GeoCoordinate(latitude, longitude);
        }
    }
}
