using System.Collections.Generic;
using UnityEngine;

namespace RuneWorkbench.Core.Runes
{
    /// <summary>
    /// Распознаватель одноштриховых жестов Dollar-1 (Wobbrock et al., 2007).
    /// Работает с плоской траекторией: игрок чертит руну по столешнице,
    /// слой MR проецирует кончик пальца на плоскость стола и отдаёт сюда
    /// готовый список 2D-точек.
    ///
    /// Конвейер нормализации: resample, поворот по опорному углу, масштаб
    /// в квадрат, перенос в начало координат. После него две траектории
    /// сравнимы поточечно независимо от размера и положения на столе.
    /// </summary>
    public static class DollarOne
    {
        /// <summary>Во столько точек приводится любая траектория.</summary>
        public const int SamplePointCount = 64;

        /// <summary>Сторона квадрата, в который вписывается жест.</summary>
        public const float SquareSize = 250f;

        private const float AngleRangeDegrees = 45f;
        private const float AnglePrecisionDegrees = 2f;

        private static readonly float GoldenRatio = 0.5f * (Mathf.Sqrt(5f) - 1f);
        private static readonly float HalfDiagonal = 0.5f * Mathf.Sqrt(SquareSize * SquareSize + SquareSize * SquareSize);

        /// <summary>
        /// Приводит сырую траекторию к сравнимому виду. Возвращает null, если
        /// чертить было нечего: меньше двух точек или нулевая длина пути.
        /// Параметр alignRotation делает результат нечувствительным к тому,
        /// под каким углом к столу игрок начертил руну.
        /// </summary>
        public static Vector2[] Normalize(IReadOnlyList<Vector2> stroke, bool alignRotation)
        {
            if (stroke == null || stroke.Count < 2)
            {
                return null;
            }

            List<Vector2> points = Resample(stroke, SamplePointCount);
            if (points == null)
            {
                return null;
            }

            if (alignRotation)
            {
                Vector2 centroid = Centroid(points);
                float indicativeAngle = Mathf.Atan2(centroid.y - points[0].y, centroid.x - points[0].x);
                RotateBy(points, -indicativeAngle, centroid);
            }

            ScaleToSquare(points);
            TranslateToOrigin(points);

            return points.ToArray();
        }

        /// <summary>
        /// Оценка схожести двух нормализованных траекторий: 1 — совпадают,
        /// 0 — разошлись максимально. Параметр searchRotation доворачивает
        /// кандидат в пределах плюс-минус 45 градусов в поисках лучшего совпадения.
        /// </summary>
        public static float Score(IReadOnlyList<Vector2> candidate, IReadOnlyList<Vector2> template, bool searchRotation)
        {
            if (candidate == null || template == null || candidate.Count == 0 || candidate.Count != template.Count)
            {
                return 0f;
            }

            float distance = searchRotation
                ? DistanceAtBestAngle(candidate, template)
                : PathDistance(candidate, template);

            return Mathf.Clamp01(1f - distance / HalfDiagonal);
        }

        /// <summary>Равномерно перекладывает траекторию в count точек.</summary>
        private static List<Vector2> Resample(IReadOnlyList<Vector2> stroke, int count)
        {
            float pathLength = PathLength(stroke);
            if (pathLength <= Mathf.Epsilon)
            {
                return null;
            }

            float interval = pathLength / (count - 1);
            float accumulated = 0f;

            List<Vector2> source = new List<Vector2>(stroke);
            List<Vector2> resampled = new List<Vector2>(count);
            resampled.Add(source[0]);

            for (int i = 1; i < source.Count; i++)
            {
                float segment = Vector2.Distance(source[i - 1], source[i]);
                if (accumulated + segment >= interval)
                {
                    float t = (interval - accumulated) / segment;
                    Vector2 point = Vector2.Lerp(source[i - 1], source[i], t);

                    resampled.Add(point);
                    source.Insert(i, point);
                    accumulated = 0f;
                }
                else
                {
                    accumulated += segment;
                }
            }

            // Последняя точка иногда теряется на накопленной погрешности.
            while (resampled.Count < count)
            {
                resampled.Add(source[source.Count - 1]);
            }

            if (resampled.Count > count)
            {
                resampled.RemoveRange(count, resampled.Count - count);
            }

            return resampled;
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

        private static Vector2 Centroid(IReadOnlyList<Vector2> points)
        {
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < points.Count; i++)
            {
                sum += points[i];
            }

            return sum / points.Count;
        }

        private static void RotateBy(IList<Vector2> points, float radians, Vector2 pivot)
        {
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);

            for (int i = 0; i < points.Count; i++)
            {
                float dx = points[i].x - pivot.x;
                float dy = points[i].y - pivot.y;
                points[i] = new Vector2(
                    dx * cos - dy * sin + pivot.x,
                    dx * sin + dy * cos + pivot.y);
            }
        }

        /// <summary>
        /// Вписывает жест в квадрат. Масштаб по осям независимый — это и делает
        /// алгоритм нечувствительным к тому, насколько широко игрок размахнулся.
        /// </summary>
        private static void ScaleToSquare(IList<Vector2> points)
        {
            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;

            for (int i = 0; i < points.Count; i++)
            {
                minX = Mathf.Min(minX, points[i].x);
                minY = Mathf.Min(minY, points[i].y);
                maxX = Mathf.Max(maxX, points[i].x);
                maxY = Mathf.Max(maxY, points[i].y);
            }

            float width = Mathf.Max(maxX - minX, Mathf.Epsilon);
            float height = Mathf.Max(maxY - minY, Mathf.Epsilon);

            for (int i = 0; i < points.Count; i++)
            {
                points[i] = new Vector2(
                    (points[i].x - minX) * SquareSize / width,
                    (points[i].y - minY) * SquareSize / height);
            }
        }

        private static void TranslateToOrigin(IList<Vector2> points)
        {
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < points.Count; i++)
            {
                sum += points[i];
            }

            Vector2 centroid = sum / points.Count;
            for (int i = 0; i < points.Count; i++)
            {
                points[i] -= centroid;
            }
        }

        private static float PathDistance(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b)
        {
            float sum = 0f;
            for (int i = 0; i < a.Count; i++)
            {
                sum += Vector2.Distance(a[i], b[i]);
            }

            return sum / a.Count;
        }

        /// <summary>
        /// Поиск золотым сечением по углу: доворачивает кандидат в пределах
        /// плюс-минус 45 градусов и возвращает наименьшее расстояние.
        /// </summary>
        private static float DistanceAtBestAngle(IReadOnlyList<Vector2> candidate, IReadOnlyList<Vector2> template)
        {
            float low = -AngleRangeDegrees * Mathf.Deg2Rad;
            float high = AngleRangeDegrees * Mathf.Deg2Rad;
            float precision = AnglePrecisionDegrees * Mathf.Deg2Rad;

            float x1 = GoldenRatio * low + (1f - GoldenRatio) * high;
            float f1 = DistanceAtAngle(candidate, template, x1);
            float x2 = (1f - GoldenRatio) * low + GoldenRatio * high;
            float f2 = DistanceAtAngle(candidate, template, x2);

            while (Mathf.Abs(high - low) > precision)
            {
                if (f1 < f2)
                {
                    high = x2;
                    x2 = x1;
                    f2 = f1;
                    x1 = GoldenRatio * low + (1f - GoldenRatio) * high;
                    f1 = DistanceAtAngle(candidate, template, x1);
                }
                else
                {
                    low = x1;
                    x1 = x2;
                    f1 = f2;
                    x2 = (1f - GoldenRatio) * low + GoldenRatio * high;
                    f2 = DistanceAtAngle(candidate, template, x2);
                }
            }

            return Mathf.Min(f1, f2);
        }

        private static float DistanceAtAngle(IReadOnlyList<Vector2> candidate, IReadOnlyList<Vector2> template, float radians)
        {
            List<Vector2> rotated = new List<Vector2>(candidate);
            RotateBy(rotated, radians, Vector2.zero);
            return PathDistance(rotated, template);
        }
    }
}
