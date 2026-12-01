using System;

namespace LiarsDen.Presentation
{
    public enum GlassState { Full, Empty, Clean, Poisoned }

    /// <summary>
    /// Paints the moonshine shot glasses as RGBA bytes (row 0 is the bottom, as Texture2D expects). Pure C#, no Unity
    /// types, so the art can be checked and previewed outside the editor. Original procedural artwork.
    /// </summary>
    public static class ShotGlassArt
    {
        public const int Width = 96, Height = 128;
        const int Samples = 3;

        // Palette (linear 0..1): the project's ink, bone, brass-amber moonshine and a sickly poison green.
        static readonly float[] Ink = { .106f, .043f, .055f };
        static readonly float[] Glass = { .86f, .93f, .95f };
        static readonly float[] Amber = { .93f, .64f, .2f };
        static readonly float[] AmberHi = { 1f, .84f, .45f };
        static readonly float[] Poison = { .45f, .79f, .22f };
        static readonly float[] PoisonHi = { .72f, .95f, .4f };
        static readonly float[] Bone = { .95f, .92f, .8f };
        static readonly float[] Good = { .24f, .81f, .48f };

        const float Bottom = .04f, Top = .93f, BaseTop = .22f, Liquid = .74f;

        public static byte[] Paint(GlassState state)
        {
            var px = new byte[Width * Height * 4];
            var c = new float[4];
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int sy = 0; sy < Samples; sy++)
                for (int sx = 0; sx < Samples; sx++)
                {
                    Sample((x + (sx + .5f) / Samples) / Width, (y + (sy + .5f) / Samples) / Height, state, c);
                    r += c[0] * c[3]; g += c[1] * c[3]; b += c[2] * c[3]; a += c[3];
                }
                int i = (y * Width + x) * 4;
                float n = Samples * Samples;
                if (a > 0f) { px[i] = Byte(r / a); px[i + 1] = Byte(g / a); px[i + 2] = Byte(b / a); }
                px[i + 3] = Byte(a / n);
            }
            return px;
        }

        static byte Byte(float v) => (byte)Math.Round(Math.Max(0f, Math.Min(1f, v)) * 255f);

        static float HalfWidth(float v) => Lerp(.27f, .43f, (v - Bottom) / (Top - Bottom));

        /// <summary>Colour of one point (u right, v up, both 0..1); out = straight RGBA.</summary>
        static void Sample(float u, float v, GlassState state, float[] o)
        {
            o[0] = o[1] = o[2] = o[3] = 0f;
            float dx = Math.Abs(u - .5f), hw = HalfWidth(v);
            bool inside = v >= Bottom && v <= Top && dx <= hw;
            const float line = .038f;

            if (inside)
            {
                bool empty = state == GlassState.Empty || state == GlassState.Clean;
                if (v < BaseTop) Over(o, Glass, empty ? .42f : .62f);                  // heavy glass base
                else if (!empty && v < Liquid)
                {
                    bool poison = state == GlassState.Poisoned;
                    Over(o, poison ? Poison : Amber, 1f);
                    if (v > Liquid - .03f) Over(o, poison ? PoisonHi : AmberHi, 1f);   // meniscus
                    float bubble = Dist(u, v, .58f, .42f) - .022f;                      // a few lazy bubbles
                    bubble = Math.Min(bubble, Dist(u, v, .43f, .55f) - .016f);
                    bubble = Math.Min(bubble, Dist(u, v, .6f, .63f) - .012f);
                    if (bubble < 0f) Over(o, poison ? PoisonHi : AmberHi, .75f);
                }
                else Over(o, Glass, empty ? .16f : .22f);

                // Glint down the left side of the glass.
                float glint = Math.Abs(u - (.5f - hw * .58f));
                if (glint < .022f && v > BaseTop + .04f && v < Top - .08f) Over(o, Glass, .55f);

                bool edge = dx > hw - line || v < Bottom + line * .8f || v > Top - line * .7f || (v > BaseTop - .012f && v < BaseTop + .006f);
                if (edge) Over(o, Ink, empty ? .7f : 1f);
            }

            if (state == GlassState.Poisoned) Skull(u, v, o);
            else if (state == GlassState.Clean) Check(u, v, o);
        }

        static void Skull(float u, float v, float[] o)
        {
            float head = Dist(u, v, .5f, .5f) - .145f;
            float jaw = Math.Max(Math.Abs(u - .5f) - .085f, Math.Abs(v - .37f) - .05f);
            float shape = Math.Min(head, jaw);
            if (shape > .03f) return;
            if (shape > 0f) { Over(o, Ink, 1f); return; }
            bool eye = Dist(u, v, .445f, .5f) < .04f || Dist(u, v, .555f, .5f) < .04f;
            bool nose = v > .41f && v < .45f && Math.Abs(u - .5f) < (.45f - v) * .6f;
            bool teeth = v < .38f && v > .33f && (Math.Abs(u - .465f) < .007f || Math.Abs(u - .535f) < .007f);
            Over(o, eye || nose || teeth ? Ink : Bone, 1f);
        }

        static void Check(float u, float v, float[] o)
        {
            float d = Math.Min(Segment(u, v, .3f, .5f, .44f, .35f), Segment(u, v, .44f, .35f, .72f, .68f));
            if (d < .07f) Over(o, Ink, 1f);
            if (d < .045f) Over(o, Good, 1f);
        }

        static float Segment(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float t = Math.Max(0f, Math.Min(1f, ((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy)));
            return Dist(px, py, ax + vx * t, ay + vy * t);
        }

        static float Dist(float x, float y, float cx, float cy) => (float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        static float Lerp(float a, float b, float t) => a + (b - a) * Math.Max(0f, Math.Min(1f, t));

        static void Over(float[] o, float[] c, float alpha)
        {
            float outA = alpha + o[3] * (1f - alpha);
            if (outA <= 0f) return;
            for (int k = 0; k < 3; k++) o[k] = (c[k] * alpha + o[k] * o[3] * (1f - alpha)) / outA;
            o[3] = outA;
        }
    }
}
