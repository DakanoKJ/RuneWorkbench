using System.Collections.Generic;
using UnityEngine;

namespace RuneWorkbench.Tests
{
    /// <summary>
    /// Синтетические траектории для тестов распознавания: рисовать мышью в
    /// тестах нельзя, поэтому фигуры строятся формулами. Тот же приём
    /// пригодится для замеров точности в исследовательской части.
    /// </summary>
    public static class Shapes
    {
        public static List<Vector2> Line(Vector2 from, Vector2 to, int points = 40)
        {
            List<Vector2> result = new List<Vector2>(points);
            for (int i = 0; i < points; i++)
            {
                result.Add(Vector2.Lerp(from, to, i / (float)(points - 1)));
            }

            return result;
        }

        public static List<Vector2> Circle(Vector2 center, float radius, int points = 60)
        {
            List<Vector2> result = new List<Vector2>(points);
            for (int i = 0; i < points; i++)
            {
                float angle = 2f * Mathf.PI * i / (points - 1);
                result.Add(center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius));
            }

            return result;
        }

        /// <summary>Угол: вниз, потом вправо. Похож на руну «кеназ».</summary>
        public static List<Vector2> Corner(Vector2 origin, float size, int pointsPerSegment = 25)
        {
            List<Vector2> result = Line(origin, origin + new Vector2(0f, -size), pointsPerSegment);
            result.AddRange(Line(origin + new Vector2(0f, -size), origin + new Vector2(size, -size), pointsPerSegment));
            return result;
        }

        /// <summary>Треугольник без замыкания последней стороны.</summary>
        public static List<Vector2> Triangle(Vector2 origin, float size, int pointsPerSegment = 25)
        {
            Vector2 a = origin;
            Vector2 b = origin + new Vector2(size, 0f);
            Vector2 c = origin + new Vector2(size * 0.5f, size);

            List<Vector2> result = Line(a, b, pointsPerSegment);
            result.AddRange(Line(b, c, pointsPerSegment));
            result.AddRange(Line(c, a, pointsPerSegment));
            return result;
        }

        /// <summary>Сдвигает и масштабирует траекторию — имитация того, что игрок чертит крупнее и в другом углу стола.</summary>
        public static List<Vector2> Transform(IReadOnlyList<Vector2> stroke, Vector2 offset, float scale)
        {
            List<Vector2> result = new List<Vector2>(stroke.Count);
            for (int i = 0; i < stroke.Count; i++)
            {
                result.Add(stroke[i] * scale + offset);
            }

            return result;
        }

        /// <summary>Поворачивает траекторию вокруг начала координат.</summary>
        public static List<Vector2> Rotate(IReadOnlyList<Vector2> stroke, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);

            List<Vector2> result = new List<Vector2>(stroke.Count);
            for (int i = 0; i < stroke.Count; i++)
            {
                result.Add(new Vector2(
                    stroke[i].x * cos - stroke[i].y * sin,
                    stroke[i].x * sin + stroke[i].y * cos));
            }

            return result;
        }

        /// <summary>Подмешивает дрожание руки — детерминированное, чтобы тест не плавал.</summary>
        public static List<Vector2> Jitter(IReadOnlyList<Vector2> stroke, float amplitude, int seed = 1)
        {
            System.Random random = new System.Random(seed);
            List<Vector2> result = new List<Vector2>(stroke.Count);
            for (int i = 0; i < stroke.Count; i++)
            {
                float dx = (float)(random.NextDouble() * 2.0 - 1.0) * amplitude;
                float dy = (float)(random.NextDouble() * 2.0 - 1.0) * amplitude;
                result.Add(stroke[i] + new Vector2(dx, dy));
            }

            return result;
        }
    }
}
