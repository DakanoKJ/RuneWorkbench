using NUnit.Framework;
using RuneWorkbench.Core.Common;
using UnityEngine;

namespace RuneWorkbench.Tests
{
    public sealed class DropZoneTests
    {
        private static readonly Vector2 Size = new Vector2(0.4f, 0.3f);
        private const float MaxHeight = 0.15f;

        [Test]
        public void Contains_ТочкаНадЗоной_ВозвращаетTrue()
        {
            Assert.That(DropZone.Contains(Vector2.zero, 0f, Size, MaxHeight), Is.True);
            Assert.That(DropZone.Contains(new Vector2(0.19f, 0.14f), 0.05f, Size, MaxHeight), Is.True);
        }

        [Test]
        public void Contains_ТочкаЗаКраемЗоны_ВозвращаетFalse()
        {
            Assert.That(DropZone.Contains(new Vector2(0.21f, 0f), 0f, Size, MaxHeight), Is.False);
            Assert.That(DropZone.Contains(new Vector2(0f, -0.16f), 0f, Size, MaxHeight), Is.False);
        }

        [Test]
        public void Contains_ПредметДержитСлишкомВысоко_ВозвращаетFalse()
        {
            Assert.That(DropZone.Contains(Vector2.zero, MaxHeight + 0.01f, Size, MaxHeight), Is.False);
        }

        [Test]
        public void Contains_ОтрицательнаяВысота_ВозвращаетFalse()
        {
            Assert.That(DropZone.Contains(Vector2.zero, -0.01f, Size, MaxHeight), Is.False);
        }
    }
}
