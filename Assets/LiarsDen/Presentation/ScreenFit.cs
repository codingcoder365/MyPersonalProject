using System;

namespace LiarsDen.Presentation
{
    /// <summary>Preserve the authored 16:9 horizontal framing on narrower screens; wide screens keep vertical framing.</summary>
    public static class ScreenFit
    {
        public const float DesignAspect = 16f / 9f;
        public const float FallbackFieldOfView = 40f;

        public static float VerticalFieldOfView(float designedFov, float aspect)
        {
            if (float.IsNaN(designedFov) || float.IsInfinity(designedFov)) designedFov = FallbackFieldOfView;
            designedFov = Math.Max(1f, Math.Min(150f, designedFov));
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0) aspect = DesignAspect;
            if (aspect >= DesignAspect) return designedFov;
            double halfRadians = designedFov * Math.PI / 360.0;
            double adjusted = 2.0 * Math.Atan(Math.Tan(halfRadians) * DesignAspect / aspect) * 180.0 / Math.PI;
            return (float)Math.Max(1.0, Math.Min(150.0, adjusted));
        }
    }
}
