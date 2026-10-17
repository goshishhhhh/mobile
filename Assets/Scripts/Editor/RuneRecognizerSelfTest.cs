using System.Collections.Generic;
using System.Linq;
using System.Text;
using Mothlight.Catch;
using Mothlight.Data;
using UnityEditor;
using UnityEngine;

namespace Mothlight.EditorTools
{
    public static class RuneRecognizerSelfTest
    {
        private const int Seed = 12345;
        private const int SamplesPerRune = 60;
        private const int DensifySteps = 12;
        private const float MinScale = 150f;
        private const float MaxScale = 700f;
        private const float MaxTiltDeg = 20f;
        private const float JitterFraction = 0.04f;
        private const float MaxStretch = 0.25f;
        private const float Threshold = 0.8f;

        private const int ResampleCount = 64;
        private const float SquareSize = 250f;
        private const float BoundedRotation = 30f;
        private const float InvariantRotation = 45f;
        private const float AngleTolerance = 2f;

        [MenuItem("Mothlight/Test Rune Recognizer")]
        public static void Run()
        {
            var recognizer = new DollarOneRecognizer(ResampleCount, SquareSize, BoundedRotation, InvariantRotation, AngleTolerance);
            RuneTemplateLibrary.RegisterAll(recognizer);
            var random = new System.Random(Seed);
            var report = new StringBuilder("[RuneSelfTest]\n");

            RuneType[] runes = (RuneType[])System.Enum.GetValues(typeof(RuneType));
            foreach (RuneType rune in runes)
            {
                int correct = 0;
                int passed = 0;
                var scores = new List<float>();
                var confusions = new Dictionary<RuneType, int>();

                for (int i = 0; i < SamplesPerRune; i++)
                {
                    List<Vector2> stroke = MakeHandDrawn(rune, random);
                    RuneRecognitionResult result = recognizer.Recognize(stroke);
                    scores.Add(result.Score);
                    if (result.Rune == rune)
                    {
                        correct++;
                        if (result.Score >= Threshold) passed++;
                    }
                    else
                    {
                        confusions[result.Rune] = confusions.GetValueOrDefault(result.Rune) + 1;
                    }
                }

                string confusionText = string.Join(", ", confusions.Select(c => $"{c.Key}×{c.Value}"));
                report.AppendLine($"{rune,-13} верно {correct}/{SamplesPerRune}, ≥{Threshold:0.00}: {passed}/{SamplesPerRune}, " +
                                  $"score min {scores.Min():0.00} avg {scores.Average():0.00}  {confusionText}");
            }

            var horizontal = new List<Vector2> { new(0f, 0f), new(400f, 0f) };
            report.AppendLine($"Горизонтальная линия → {recognizer.Recognize(Densify(horizontal))}");

            var flatZigzag = new List<Vector2> { new(0f, 1f), new(1f, 0f), new(2f, 1f), new(3f, 0f), new(4f, 1f) };
            report.AppendLine($"Пологий зигзаг → {recognizer.Recognize(Densify(flatZigzag))}");
            var shortZigzag = new List<Vector2> { new(0f, 2f), new(1f, 0f), new(2f, 2f), new(3f, 0f) };
            report.AppendLine($"Зигзаг из 3 отрезков → {recognizer.Recognize(Densify(shortZigzag))}");

            var scribble = new List<Vector2>();
            for (int i = 0; i < 40; i++)
            {
                scribble.Add(new Vector2((float)random.NextDouble() * 400f, (float)random.NextDouble() * 400f));
            }
            report.AppendLine($"Каракули → {recognizer.Recognize(scribble)}");

            Debug.Log(report.ToString());
        }

        private static List<Vector2> MakeHandDrawn(RuneType rune, System.Random random)
        {
            List<Vector2> shape = rune switch
            {
                RuneType.Circle => RuneTemplateLibrary.Circle(),
                RuneType.Triangle => RuneTemplateLibrary.Triangle(),
                RuneType.VerticalLine => RuneTemplateLibrary.VerticalLine(),
                _ => RuneTemplateLibrary.Zigzag()
            };

            if (rune == RuneType.Circle || rune == RuneType.Triangle)
            {
                shape.RemoveAt(shape.Count - 1);
                int start = random.Next(shape.Count);
                shape = shape.Skip(start).Concat(shape.Take(start)).ToList();
                shape.Add(shape[0]);
            }

            if (random.NextDouble() < 0.5)
            {
                shape.Reverse();
            }

            List<Vector2> dense = Densify(shape);
            float scale = Mathf.Lerp(MinScale, MaxScale, (float)random.NextDouble());
            float tilt = Mathf.Lerp(-MaxTiltDeg, MaxTiltDeg, (float)random.NextDouble()) * Mathf.Deg2Rad;
            float stretchX = 1f + Mathf.Lerp(-MaxStretch, MaxStretch, (float)random.NextDouble());
            float cos = Mathf.Cos(tilt);
            float sin = Mathf.Sin(tilt);
            float jitter = scale * JitterFraction;

            for (int i = 0; i < dense.Count; i++)
            {
                Vector2 p = dense[i];
                p.x *= stretchX;
                p = new Vector2(p.x * cos - p.y * sin, p.x * sin + p.y * cos) * scale;
                p += new Vector2((float)(random.NextDouble() - 0.5), (float)(random.NextDouble() - 0.5)) * jitter;
                dense[i] = p;
            }

            return dense;
        }

        private static List<Vector2> Densify(List<Vector2> points)
        {
            var result = new List<Vector2>();
            for (int i = 0; i < points.Count - 1; i++)
            {
                for (int s = 0; s < DensifySteps; s++)
                {
                    result.Add(Vector2.Lerp(points[i], points[i + 1], (float)s / DensifySteps));
                }
            }

            result.Add(points[^1]);
            return result;
        }
    }
}
