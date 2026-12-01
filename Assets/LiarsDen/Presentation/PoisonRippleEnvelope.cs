using System;

namespace LiarsDen.Presentation
{
    /// <summary>A bounded flash that is completely absent before the public shuffle begins.</summary>
    public static class PoisonRippleEnvelope
    {
        public const float Duration = .44f;

        public static float Opacity(float elapsed)
        {
            if (float.IsNaN(elapsed) || float.IsInfinity(elapsed) || elapsed <= 0 || elapsed >= Duration)
                return 0;
            float t = elapsed / Duration;
            return .86f * Smooth(t / .10f) * (1 - Smooth((t - .12f) / .88f));
        }

        static float Smooth(float value)
        {
            float t = Math.Max(0, Math.Min(1, value));
            return t * t * (3 - 2 * t);
        }
    }
}
