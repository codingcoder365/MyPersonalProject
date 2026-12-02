using System;

namespace LiarsDen.Presentation
{
    public struct EmotePose
    {
        public float ScaleX, ScaleY, OffsetX, OffsetY, RollDegrees, Opacity;
        /// <summary>1 at launch, easing to 0: how far the sticker still is from its rest spot, back toward the face.</summary>
        public float Launch;
    }

    /// <summary>One spark of the short celebration around a sticker, relative to the sticker's centre (canvas units).</summary>
    public struct EmoteParticle
    {
        public float X, Y, Scale, RollDegrees, Opacity;
    }

    /// <summary>Short deterministic sticker gestures. No rules, random state, audio or endless idle shaking.</summary>
    public static class EmoteMotion
    {
        public const float Duration = 2.5f;
        /// <summary>The sticker flies out from beside the face during this window, then holds still.</summary>
        public const float LaunchTime = .28f;
        public const int ParticleCount = 6;
        public const float ParticleStart = .05f, ParticleLife = .95f, BurstLife = .45f;
        /// <summary>Upward travel is scaled by this so sparks stay below the seat tag (max rise about 46 canvas px).</summary>
        public const float UpwardReach = .45f, MaxRise = 48f;

        public static bool Known(string id) =>
            id == "laugh" || id == "suspect" || id == "panic" || id == "gg" || id == "taunt" || id == "cheers";

        public static EmotePose Evaluate(string id, float age)
        {
            var pose = new EmotePose { ScaleX = 1, ScaleY = 1 };
            if (float.IsNaN(age) || float.IsInfinity(age) || age >= Duration) return pose;
            if (!Known(id)) return pose;
            age = Math.Max(0, age);
            pose.Opacity = Smooth(age / .10f) * (1 - Smooth((age - (Duration - .30f)) / .30f));
            // Keep the readable hold still; only the final fade lifts the sticker a few pixels.
            pose.OffsetY = 8 * Smooth((age - (Duration - .30f)) / .30f);
            if (age >= 1.1f) return pose;
            float launch = 1 - Clamp(age / LaunchTime);
            pose.Launch = launch * launch * launch;
            // A springy pop from about half size, overshooting once before it settles.
            float p = Clamp(age / .30f) - 1;
            float pop = .55f + .45f * (1 + 3.2f * p * p * p + 2.2f * p * p);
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

        /// <summary>The comic burst behind the sticker: it flares outward once and is gone before the readable hold.</summary>
        public static EmoteParticle Burst(string id, float age)
        {
            var burst = new EmoteParticle();
            if (!Known(id) || float.IsNaN(age) || float.IsInfinity(age) || age < 0 || age >= BurstLife) return burst;
            float t = age / BurstLife, ease = 1 - (1 - t) * (1 - t);
            burst.Scale = .45f + .8f * ease;
            burst.RollDegrees = 12 * ease;
            burst.Opacity = .9f * Smooth(t / .12f) * (1 - Smooth((t - .35f) / .65f));
            return burst;
        }

        /// <summary>
        /// Six sparks per reaction, each with its own fixed path (no random state): laughs bubble upward, suspicion
        /// glances sideways, panic flings sweat that falls, good games and taunts flash stars, cheers throw confetti.
        /// Positive X points away from the speaker's face; the display mirrors it per seat.
        /// </summary>
        public static EmoteParticle Particle(string id, int index, float age)
        {
            var spark = new EmoteParticle();
            if (!Known(id) || index < 0 || index >= ParticleCount || float.IsNaN(age) || float.IsInfinity(age)) return spark;
            float t = (age - ParticleStart) / ParticleLife;
            if (t <= 0 || t >= 1) return spark;
            float from, to, reach, fall, spin;
            switch (id)
            {
                case "laugh": from = 40; to = 140; reach = 82; fall = -8; spin = 0; break;
                case "suspect": from = 10; to = 75; reach = 70; fall = 0; spin = 0; break;
                case "panic": from = 55; to = 125; reach = 64; fall = 70; spin = 0; break;
                case "gg": from = 0; to = 300; reach = 80; fall = 0; spin = 160; break;
                case "taunt": from = -30; to = 30; reach = 84; fall = 0; spin = 220; break;
                default: from = 30; to = 150; reach = 86; fall = 60; spin = 300; break; // cheers
            }
            float u = index / (float)(ParticleCount - 1);
            // Fixed per-index variety so the six sparks never travel as one rigid ring.
            float jitter = ((index * 7) % 5 - 2) * .05f, length = .78f + .26f * ((index * 3) % 4) / 3f;
            float angle = (from + (to - from) * u) * (float)Math.PI / 180 + jitter;
            float travel = 1 - (1 - t) * (1 - t) * (1 - t);
            spark.X = (float)Math.Cos(angle) * reach * length * travel;
            // The seat tag sits just above the head, so the spray is flattened upward and never crosses the name.
            float rise = (float)Math.Sin(angle) * reach * length * travel;
            spark.Y = (rise > 0 ? rise * UpwardReach : rise) - fall * t * t;
            spark.Scale = Smooth(t / .14f) * (1 - .35f * t);
            spark.RollDegrees = spin * t * (index % 2 == 0 ? 1 : -1);
            spark.Opacity = Smooth(t / .08f) * (1 - Smooth((t - .5f) / .5f));
            return spark;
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
