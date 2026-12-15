using System.Collections.Generic;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Catch
{
    public sealed class DollarOneRecognizer
    {
        // Золотое сечение для поиска лучшего угла (Golden Section Search)
        private static readonly float Phi = 0.5f * (-1f + Mathf.Sqrt(5f));

        private readonly int resampleCount;
        private readonly float squareSize;
        private readonly float boundedRotationRad;
        private readonly float invariantRotationRad;
        private readonly float angleToleranceRad;
        private readonly float halfDiagonal;

        private readonly List<Template> templates = new();

        public DollarOneRecognizer(int resampleCount, float squareSize,
            float boundedRotationDeg, float invariantRotationDeg, float angleToleranceDeg)
        {
            this.resampleCount = resampleCount;
            this.squareSize = squareSize;
            boundedRotationRad = boundedRotationDeg * Mathf.Deg2Rad;
            invariantRotationRad = invariantRotationDeg * Mathf.Deg2Rad;
            angleToleranceRad = angleToleranceDeg * Mathf.Deg2Rad;
            halfDiagonal = 0.5f * Mathf.Sqrt(2f * squareSize * squareSize);
        }

        public void AddTemplate(RuneType rune, IReadOnlyList<Vector2> points, bool rotationInvariant)
        {
            Vector2[] normalized = Normalize(points, rotationInvariant);
            if (normalized != null)
            {
                templates.Add(new Template(rune, normalized, rotationInvariant, isDecoy: false));
            }
        }

        public void AddDecoyTemplate(IReadOnlyList<Vector2> points, bool rotationInvariant)
        {
            Vector2[] normalized = Normalize(points, rotationInvariant);
            if (normalized != null)
            {
                templates.Add(new Template(default, normalized, rotationInvariant, isDecoy: true));
            }
        }

        public RuneRecognitionResult Recognize(IReadOnlyList<Vector2> points)
        {
            if (points == null || points.Count < 2 || templates.Count == 0)
            {
                return RuneRecognitionResult.None;
            }

            var reversed = new List<Vector2>(points);
            reversed.Reverse();

            Vector2[][] invariantCandidates = { Normalize(points, true), Normalize(reversed, true) };
            Vector2[][] boundedCandidates = { Normalize(points, false), Normalize(reversed, false) };
            if (invariantCandidates[0] == null)
            {
                return RuneRecognitionResult.None;
            }

            float bestDistance = float.MaxValue;
            Template bestTemplate = null;

            foreach (Template template in templates)
            {
                Vector2[][] candidates = template.RotationInvariant ? invariantCandidates : boundedCandidates;
                float range = template.RotationInvariant ? invariantRotationRad : boundedRotationRad;

                foreach (Vector2[] candidate in candidates)
                {
                    float distance = DistanceAtBestAngle(candidate, template.Points, -range, range);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestTemplate = template;
                    }
                }
            }

            if (bestTemplate == null)
            {
                return RuneRecognitionResult.None;
            }

            float score = Mathf.Clamp01(1f - bestDistance / halfDiagonal);
            return bestTemplate.IsDecoy
                ? RuneRecognitionResult.None
                : new RuneRecognitionResult(bestTemplate.Rune, score, true);
        }

        private Vector2[] Normalize(IReadOnlyList<Vector2> points, bool rotateToIndicativeAngle)
        {
            Vector2[] resampled = Resample(points, resampleCount);
            if (resampled == null)
            {
                return null;
            }

            if (rotateToIndicativeAngle)
            {
                Vector2 centroid = Centroid(resampled);
                float indicativeAngle = Mathf.Atan2(centroid.y - resampled[0].y, centroid.x - resampled[0].x);
                RotateInPlace(resampled, -indicativeAngle);
            }

            ScaleUniformInPlace(resampled, squareSize);
            TranslateToOriginInPlace(resampled);
            return resampled;
        }

        private static Vector2[] Resample(IReadOnlyList<Vector2> points, int count)
        {
            float interval = PathLength(points) / (count - 1);
            if (interval <= 1e-4f)
            {
                return null;
            }

            var result = new List<Vector2>(count) { points[0] };
            float accumulated = 0f;
            Vector2 previous = points[0];

            for (int i = 1; i < points.Count; i++)
            {
                Vector2 current = points[i];
                float segment = Vector2.Distance(previous, current);

                while (accumulated + segment >= interval && segment > 0f && result.Count < count)
                {
                    float t = (interval - accumulated) / segment;
                    Vector2 inserted = Vector2.Lerp(previous, current, t);
                    result.Add(inserted);
                    previous = inserted;
                    segment = Vector2.Distance(previous, current);
                    accumulated = 0f;
                }

                accumulated += segment;
                previous = current;
            }

            while (result.Count < count)
            {
                result.Add(points[points.Count - 1]);
            }

            if (result.Count > count)
            {
                result.RemoveRange(count, result.Count - count);
            }

            return result.ToArray();
        }

        private static float PathLength(IReadOnlyList<Vector2> points)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++)
            {
                length += Vector2.Distance(points[i - 1], points[i]);
            }

            return length;
        }

        private static Vector2 Centroid(Vector2[] points)
        {
            Vector2 sum = Vector2.zero;
            foreach (Vector2 point in points)
            {
                sum += point;
            }

            return sum / points.Length;
        }

        private static void RotateInPlace(Vector2[] points, float radians)
        {
            Vector2 centroid = Centroid(points);
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);

            for (int i = 0; i < points.Length; i++)
            {
                Vector2 d = points[i] - centroid;
                points[i] = new Vector2(d.x * cos - d.y * sin, d.x * sin + d.y * cos) + centroid;
            }
        }

        private static Vector2[] Rotated(Vector2[] points, float radians)
        {
            var copy = (Vector2[])points.Clone();
            RotateInPlace(copy, radians);
            return copy;
        }

        private static void ScaleUniformInPlace(Vector2[] points, float size)
        {
            Vector2 min = points[0];
            Vector2 max = points[0];
            foreach (Vector2 point in points)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            float largestSide = Mathf.Max(max.x - min.x, max.y - min.y);
            if (largestSide <= Mathf.Epsilon)
            {
                return;
            }

            float scale = size / largestSide;
            for (int i = 0; i < points.Length; i++)
            {
                points[i] *= scale;
            }
        }

        private static void TranslateToOriginInPlace(Vector2[] points)
        {
            Vector2 centroid = Centroid(points);
            for (int i = 0; i < points.Length; i++)
            {
                points[i] -= centroid;
            }
        }

        private float DistanceAtBestAngle(Vector2[] candidate, Vector2[] template, float fromAngle, float toAngle)
        {
            float x1 = Phi * fromAngle + (1f - Phi) * toAngle;
            float f1 = PathDistance(Rotated(candidate, x1), template);
            float x2 = (1f - Phi) * fromAngle + Phi * toAngle;
            float f2 = PathDistance(Rotated(candidate, x2), template);

            while (Mathf.Abs(toAngle - fromAngle) > angleToleranceRad)
            {
                if (f1 < f2)
                {
                    toAngle = x2;
                    x2 = x1;
                    f2 = f1;
                    x1 = Phi * fromAngle + (1f - Phi) * toAngle;
                    f1 = PathDistance(Rotated(candidate, x1), template);
                }
                else
                {
                    fromAngle = x1;
                    x1 = x2;
                    f1 = f2;
                    x2 = (1f - Phi) * fromAngle + Phi * toAngle;
                    f2 = PathDistance(Rotated(candidate, x2), template);
                }
            }

            return Mathf.Min(f1, f2);
        }

        private static float PathDistance(Vector2[] a, Vector2[] b)
        {
            float sum = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                sum += Vector2.Distance(a[i], b[i]);
            }

            return sum / a.Length;
        }

        private sealed class Template
        {
            public Template(RuneType rune, Vector2[] points, bool rotationInvariant, bool isDecoy)
            {
                Rune = rune;
                Points = points;
                RotationInvariant = rotationInvariant;
                IsDecoy = isDecoy;
            }

            public RuneType Rune { get; }
            public Vector2[] Points { get; }
            public bool RotationInvariant { get; }
            public bool IsDecoy { get; }
        }
    }
}
