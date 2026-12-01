using System;
using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    public sealed class ScreenFitTests
    {
        [TestCase(16f / 9f)]
        [TestCase(21f / 9f)]
        public void DesignedAndWiderScreensKeepAuthoredVerticalFov(float aspect)
        {
            Assert.That(ScreenFit.VerticalFieldOfView(42, aspect), Is.EqualTo(42));
            Assert.That(ScreenFit.VerticalFieldOfView(42 * .66f, aspect), Is.EqualTo(42 * .66f));
        }

        [TestCase(4f / 3f)]
        [TestCase(3f / 2f)]
        [TestCase(9f / 16f)]
        public void NarrowerScreenKeepsTheDesignedHorizontalField(float aspect)
        {
            float fitted = ScreenFit.VerticalFieldOfView(42, aspect);
            Assert.That(fitted, Is.GreaterThan(42));
            Assert.That(HorizontalFov(fitted, aspect), Is.EqualTo(HorizontalFov(42, ScreenFit.DesignAspect)).Within(.00002));
        }

        [TestCase(.82f)]
        [TestCase(.66f)]
        public void FocusZoomKeepsItsProjectedMagnificationOnFourByThree(float zoom)
        {
            float normal = ScreenFit.VerticalFieldOfView(42, 4f / 3f);
            float focused = ScreenFit.VerticalFieldOfView(42 * zoom, 4f / 3f);
            double designedMagnification = Math.Tan(Radians(42) / 2) / Math.Tan(Radians(42 * zoom) / 2);
            double fittedMagnification = Math.Tan(Radians(normal) / 2) / Math.Tan(Radians(focused) / 2);
            Assert.That(focused, Is.LessThan(normal));
            Assert.That(fittedMagnification, Is.EqualTo(designedMagnification).Within(.000001));
        }

        [Test]
        public void InvalidAndExtremeInputsAlwaysProduceFiniteReasonableFov()
        {
            foreach (float fov in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -100f, 0f, 1f, 42f, 150f, 1000f })
            foreach (float aspect in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, 0f, float.Epsilon, .01f, 4f / 3f, 16f / 9f, 1000000f })
            {
                float fitted = ScreenFit.VerticalFieldOfView(fov, aspect);
                Assert.That(float.IsNaN(fitted) || float.IsInfinity(fitted), Is.False);
                Assert.That(fitted, Is.InRange(1f, 150f));
            }
            Assert.That(ScreenFit.VerticalFieldOfView(float.NaN, float.NaN), Is.EqualTo(ScreenFit.FallbackFieldOfView));
            Assert.That(ScreenFit.VerticalFieldOfView(42, 0), Is.EqualTo(42));
            Assert.That(ScreenFit.VerticalFieldOfView(42, float.Epsilon), Is.EqualTo(150));
        }

        static double Radians(double degrees) => degrees * Math.PI / 180.0;
        static double HorizontalFov(float vertical, float aspect) => 2 * Math.Atan(Math.Tan(Radians(vertical) / 2) * aspect) * 180 / Math.PI;
    }
}
