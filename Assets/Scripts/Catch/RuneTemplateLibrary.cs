using System.Collections.Generic;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Catch
{
    public static class RuneTemplateLibrary
    {
        private const int CircleSegments = 32;
        private const float TriangleCos30 = 0.866f;
        private const float TriangleSin30 = 0.5f;
        private const float ZigzagHeight = 2f;
        private const float FlatZigzagHeight = 1f;
        private const int ZigzagSegments = 4;
        private const int ShortZigzagSegments = 3;

        public static void RegisterAll(DollarOneRecognizer recognizer)
        {
            recognizer.AddTemplate(RuneType.Circle, Circle(), rotationInvariant: true);
            recognizer.AddTemplate(RuneType.Triangle, Triangle(), rotationInvariant: true);
            recognizer.AddTemplate(RuneType.VerticalLine, VerticalLine(), rotationInvariant: false);
            recognizer.AddTemplate(RuneType.Zigzag, Zigzag(), rotationInvariant: false);
            recognizer.AddTemplate(RuneType.Zigzag, Zigzag(FlatZigzagHeight, ZigzagSegments), rotationInvariant: false);
            recognizer.AddTemplate(RuneType.Zigzag, Zigzag(ZigzagHeight, ShortZigzagSegments), rotationInvariant: false);
            recognizer.AddDecoyTemplate(HorizontalLine(), rotationInvariant: false);
        }

        public static List<Vector2> GetShape(RuneType rune) => rune switch
        {
            RuneType.Circle => Circle(),
            RuneType.VerticalLine => VerticalLine(),
            RuneType.Zigzag => Zigzag(),
            RuneType.Triangle => Triangle(),
            _ => Circle()
        };

        public static List<Vector2> HorizontalLine()
        {
            return new List<Vector2> { new(-1f, 0f), new(1f, 0f) };
        }

        public static List<Vector2> Circle()
        {
            var points = new List<Vector2>(CircleSegments + 1);
            for (int i = 0; i <= CircleSegments; i++)
            {
                float angle = Mathf.PI * 2f * i / CircleSegments;
                points.Add(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
            }

            return points;
        }

        public static List<Vector2> Triangle()
        {
            return new List<Vector2>
            {
                new(0f, 1f),
                new(-TriangleCos30, -TriangleSin30),
                new(TriangleCos30, -TriangleSin30),
                new(0f, 1f)
            };
        }

        public static List<Vector2> VerticalLine()
        {
            return new List<Vector2> { new(0f, 1f), new(0f, -1f) };
        }

        public static List<Vector2> Zigzag() => Zigzag(ZigzagHeight, ZigzagSegments);

        public static List<Vector2> Zigzag(float height, int segments)
        {
            var points = new List<Vector2>(segments + 1);
            for (int i = 0; i <= segments; i++)
            {
                points.Add(new Vector2(i, i % 2 == 0 ? height : 0f));
            }

            return points;
        }
    }
}
