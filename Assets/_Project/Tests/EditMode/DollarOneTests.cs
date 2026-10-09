using System.Collections.Generic;
using NUnit.Framework;
using RuneWorkbench.Core.Runes;
using UnityEngine;

namespace RuneWorkbench.Tests
{
    public sealed class DollarOneTests
    {
        [Test]
        public void Normalize_ПриводитЛюбуюТраекториюКФиксированномуЧислуТочек()
        {
            Vector2[] short_ = DollarOne.Normalize(Shapes.Line(Vector2.zero, new Vector2(10f, 0f), 5), true);
            Vector2[] long_ = DollarOne.Normalize(Shapes.Circle(Vector2.zero, 100f, 300), true);

            Assert.That(short_.Length, Is.EqualTo(DollarOne.SamplePointCount));
            Assert.That(long_.Length, Is.EqualTo(DollarOne.SamplePointCount));
        }

        [Test]
        public void Normalize_ВырожденныйШтрих_ВозвращаетNull()
        {
            List<Vector2> singlePoint = new List<Vector2> { new Vector2(5f, 5f) };
            List<Vector2> sameSpot = new List<Vector2>
            {
                new Vector2(5f, 5f), new Vector2(5f, 5f), new Vector2(5f, 5f)
            };

            Assert.That(DollarOne.Normalize(null, true), Is.Null);
            Assert.That(DollarOne.Normalize(singlePoint, true), Is.Null);
            Assert.That(DollarOne.Normalize(sameSpot, true), Is.Null, "нулевая длина пути — чертить было нечего");
        }

        [Test]
        public void Score_ТаЖеФигураКрупнееИВДругомМесте_ПочтиЕдиница()
        {
            List<Vector2> reference = Shapes.Corner(Vector2.zero, 50f);
            List<Vector2> drawnElsewhere = Shapes.Transform(reference, new Vector2(400f, -120f), 2.5f);

            float score = Compare(reference, drawnElsewhere, true);

            Assert.That(score, Is.GreaterThan(0.95f), "масштаб и положение на столе не должны влиять");
        }

        [Test]
        public void Score_ДрожаниеРуки_НеСбиваетРаспознавание()
        {
            List<Vector2> reference = Shapes.Triangle(Vector2.zero, 100f);
            List<Vector2> shaky = Shapes.Jitter(reference, 3f);

            float score = Compare(reference, shaky, true);

            Assert.That(score, Is.GreaterThan(0.85f));
        }

        [Test]
        public void Score_РазныеФигуры_РасходятсяПоОценке()
        {
            List<Vector2> circle = Shapes.Circle(Vector2.zero, 60f);
            List<Vector2> line = Shapes.Line(Vector2.zero, new Vector2(120f, 0f));

            float sameShape = Compare(circle, Shapes.Circle(new Vector2(20f, 30f), 90f), true);
            float different = Compare(circle, line, true);

            Assert.That(different, Is.LessThan(0.8f), "круг и линия не должны сходиться");
            Assert.That(sameShape - different, Is.GreaterThan(0.15f), "разрыв между своей и чужой фигурой должен быть заметным");
        }

        [Test]
        public void Score_ИнвариантностьКПовороту_ВключаетсяФлагом()
        {
            List<Vector2> reference = Shapes.Corner(Vector2.zero, 80f);
            List<Vector2> turned = Shapes.Rotate(reference, 90f);

            float invariant = Compare(reference, turned, true);
            float orientationSensitive = Compare(reference, turned, false);

            Assert.That(invariant, Is.GreaterThan(0.9f), "с инвариантностью поворот не мешает");
            Assert.That(orientationSensitive, Is.LessThan(invariant), "без неё повёрнутая руна должна отличаться");
        }

        private static float Compare(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b, bool rotationInvariant)
        {
            Vector2[] first = DollarOne.Normalize(a, rotationInvariant);
            Vector2[] second = DollarOne.Normalize(b, rotationInvariant);
            return DollarOne.Score(first, second, rotationInvariant);
        }
    }
}
