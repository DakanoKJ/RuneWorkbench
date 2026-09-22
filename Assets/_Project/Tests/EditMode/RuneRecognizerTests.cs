using System.Collections.Generic;
using NUnit.Framework;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Runes;
using UnityEngine;

namespace RuneWorkbench.Tests
{
    public sealed class RuneRecognizerTests
    {
        private TestAssets _assets;
        private RuneData _circleRune;
        private RuneData _cornerRune;
        private RuneData _triangleRune;

        [SetUp]
        public void SetUp()
        {
            _assets = new TestAssets();
            _circleRune = _assets.Rune("circle", Shapes.Circle(Vector2.zero, 50f));
            _cornerRune = _assets.Rune("corner", Shapes.Corner(Vector2.zero, 50f));
            _triangleRune = _assets.Rune("triangle", Shapes.Triangle(Vector2.zero, 50f));
        }

        [TearDown]
        public void TearDown()
        {
            _assets.Dispose();
        }

        [Test]
        public void Recognize_ВыбираетНужнуюРунуИзБиблиотеки()
        {
            RuneRecognizer recognizer = NewRecognizer(_circleRune, _cornerRune, _triangleRune);

            RuneRecognitionResult result = recognizer.Recognize(
                Shapes.Transform(Shapes.Corner(Vector2.zero, 50f), new Vector2(300f, 200f), 1.8f));

            Assert.That(result.Rune, Is.SameAs(_cornerRune));
            Assert.That(result.IsRecognized, Is.True);
            Assert.That(result.Score, Is.GreaterThan(0.8f));
        }

        [Test]
        public void Recognize_ОценкаНижеПорога_ВозвращаетБлижайшуюРунуНоБезУспеха()
        {
            RuneData strictRune = _assets.Rune("circle", Shapes.Circle(Vector2.zero, 50f), threshold: 0.99f);
            RuneRecognizer recognizer = NewRecognizer(strictRune);

            RuneRecognitionResult result = recognizer.Recognize(Shapes.Line(Vector2.zero, new Vector2(100f, 0f)));

            Assert.That(result.IsRecognized, Is.False);
            Assert.That(result.Rune, Is.SameAs(strictRune), "ближайшая руна нужна для разбора ошибок распознавания");
        }

        [Test]
        public void Recognize_ВырожденныйШтрих_НичегоНеРаспознаёт()
        {
            RuneRecognizer recognizer = NewRecognizer(_circleRune, _cornerRune);

            RuneRecognitionResult result = recognizer.Recognize(new List<Vector2> { Vector2.one });

            Assert.That(result.IsRecognized, Is.False);
            Assert.That(result.Rune, Is.Null);
        }

        [Test]
        public void Constructor_ПропускаетРуныБезЭталона()
        {
            RuneData empty = _assets.Rune("empty");

            RuneRecognizer recognizer = NewRecognizer(_circleRune, empty);

            Assert.That(recognizer.TemplateCount, Is.EqualTo(1));
        }

        [Test]
        public void Recognize_СообщаетРезультатСобытием()
        {
            RuneRecognizer recognizer = NewRecognizer(_circleRune);

            int calls = 0;
            RuneRecognitionResult reported = default;
            recognizer.StrokeEvaluated += result =>
            {
                calls++;
                reported = result;
            };

            RuneRecognitionResult returned = recognizer.Recognize(Shapes.Circle(new Vector2(10f, 10f), 70f));

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(reported.Rune, Is.SameAs(returned.Rune));
            Assert.That(reported.IsRecognized, Is.True);
        }

        private static RuneRecognizer NewRecognizer(params RuneData[] runes)
        {
            return new RuneRecognizer(new List<RuneData>(runes));
        }
    }
}
