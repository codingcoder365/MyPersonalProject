using System;

namespace LiarsDen.Presentation
{
    public struct EmotePose
    {
        public float ScaleX, ScaleY, OffsetX, OffsetY, RollDegrees, Opacity;
    }

    /// <summary>Short deterministic sticker gestures. No rules, random state, audio or endless idle shaking.</summary>
    public static class EmoteMotion
    {
        public const float Duration = 2.5f;

        public static EmotePose Evaluate(string id, float age)
        {
            var pose = new EmotePose { ScaleX = 1, ScaleY = 1 };
            if (float.IsNaN(age) || float.IsInfinity(age) || age >= Duration) return pose;
            if (id != "laugh" && id != "suspect" && id != "panic" && id != "gg" && id != "taunt" && id != "cheers")
                return pose;
            age = Math.Max(0, age);
            pose.Opacity = Smooth(age / .10f) * (1 - Smooth((age - (Duration - .30f)) / .30f));
            // Keep the readable hold still; only the final fade lifts the sticker a few pixels.
            pose.OffsetY = 8 * Smooth((age - (Duration - .30f)) / .30f);
            if (age >= 1.1f) return pose;
            float p = Clamp(age / .24f) - 1;
            float pop = .78f + .22f * (1 + 2.70158f * p * p * p + 1.70158f * p * p);
            pose.ScaleX = pose.ScaleY = pop;
            switch (id)
            {
                case "laugh":
                    float laugh = Smooth(age / .10f) * (1 - Smooth((age - .35f) / .52f));
                    float chuckle = Sin(age * 19);
                    pose.OffsetY = Math.Abs(chuckle) * 6 * laugh;
                    pose.ScaleX *= 1 + .055f * chuckle * laugh;
                    pose.ScaleY *= 1 - .065f * chuckle * laugh;
                    pose.RollDegrees = Sin(age * 12) * 2.5f * laugh;
                    break;
                case "suspect":
                    float doubt = Gesture(age, .11f, .84f);
                    pose.RollDegrees = -9 * doubt;
                    pose.OffsetX = -2 * doubt;
                    break;
                case "panic":
                    float nerves = Smooth(age / .09f) * (1 - Smooth((age - .16f) / .40f));
                    pose.OffsetX = Sin(age * 68) * 2.5f * nerves;
                    pose.OffsetY = Math.Abs(Sin(age * 33)) * 2 * nerves;
                    pose.RollDegrees = Sin(age * 47) * 3.8f * nerves;
                    pose.ScaleY *= 1 + .035f * nerves;
                    break;
                case "gg":
                    float nod = Gesture(age, .12f, .70f);
                    pose.OffsetY = -6 * nod;
                    pose.ScaleY *= 1 - .055f * nod;
                    pose.RollDegrees = 2 * nod;
                    break;
                case "taunt":
                    float lean = Gesture(age, .13f, .83f);
                    pose.OffsetX = 4 * lean;
                    pose.RollDegrees = -7 * lean;
                    pose.ScaleX *= 1 + .035f * lean;
                    break;
                case "cheers":
                    float phase = Clamp((age - .10f) / .72f);
                    float hop = Gesture(age, .10f, .72f);
                    pose.OffsetY = 11 * hop;
                    pose.RollDegrees = Sin(phase * (float)Math.PI * 2) * 5 * hop;
                    pose.ScaleX *= 1 - .035f * hop;
                    pose.ScaleY *= 1 + .045f * hop;
                    break;
            }
            return pose;
        }

        static float Gesture(float age, float start, float length)
        {
            float t = (age - start) / length;
            return t <= 0 || t >= 1 ? 0 : Sin(t * (float)Math.PI);
        }
        static float Sin(float value) => (float)Math.Sin(value);
        static float Clamp(float value) => Math.Max(0, Math.Min(1, value));
        static float Smooth(float value) { float t = Clamp(value); return t * t * (3 - 2 * t); }
    }
}
