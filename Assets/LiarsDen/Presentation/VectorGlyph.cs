using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    public enum GlyphShape { None, Dot, Square, Burst, Star, Drop, Expand, Contract, Note, Speaker, Door }

    /// <summary>
    /// Small original vector marks drawn as a UI mesh: toolbar icons and emote sparks. No textures, fonts or
    /// third-party icon sets, so they stay crisp at any canvas scale. Never a raycast target.
    /// </summary>
    // uGUI's Graphic only requires a RectTransform here; without its own CanvasRenderer the mesh is never drawn.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class VectorGlyph : MaskableGraphic
    {
        GlyphShape shape;
        bool slashed;
        Color slashColor = new Color(.93f, .27f, .2f, 1f), slashGap = new Color(.07f, .035f, .04f, 1f);
        Vector2 center;
        float half;

        public GlyphShape Shape { get => shape; set { if (shape == value) return; shape = value; SetVerticesDirty(); } }
        /// <summary>A bold diagonal "off" bar across the icon (muted, disabled).</summary>
        public bool Slashed { get => slashed; set { if (slashed == value) return; slashed = value; SetVerticesDirty(); } }
        /// <summary>The slash is cut out of the icon with this colour so it reads against any glyph.</summary>
        public Color SlashGap { get => slashGap; set { slashGap = value; SetVerticesDirty(); } }

        public static VectorGlyph Create(Transform parent, string name, GlyphShape shape, Color color)
        {
            var rt = Ui.Rect(name, parent);
            if (!rt.GetComponent<CanvasRenderer>()) rt.gameObject.AddComponent<CanvasRenderer>();
            var glyph = rt.gameObject.AddComponent<VectorGlyph>();
            glyph.shape = shape;
            glyph.color = color;
            glyph.raycastTarget = false;
            return glyph;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            center = r.center;
            half = Mathf.Min(r.width, r.height) * .5f;
            if (half <= 0) return;
            Color c = color;
            switch (shape)
            {
                case GlyphShape.Dot: Ellipse(vh, 0, 0, 1, 1, 0, c); break;
                case GlyphShape.Square: Box(vh, -.8f, -.8f, .8f, .8f, c); break;
                case GlyphShape.Burst:
                    for (int k = 0; k < 12; k++)
                    {
                        float a = k * Mathf.PI / 6, w = .16f, outer = k % 2 == 0 ? 1f : .76f;
                        Tri(vh, Polar(.44f, a - w), Polar(outer, a), Polar(.44f, a + w), c);
                    }
                    break;
                case GlyphShape.Star:
                    {
                        var ring = new Vector2[8];
                        for (int k = 0; k < 8; k++) ring[k] = Polar(k % 2 == 0 ? 1f : .27f, k * Mathf.PI / 4 + Mathf.PI / 2);
                        Fan(vh, P(0, 0), ring, c);
                        break;
                    }
                case GlyphShape.Drop:
                    Ellipse(vh, 0, -.3f, .62f, .62f, 0, c);
                    Tri(vh, P(-.56f, -.05f), P(0, 1), P(.56f, -.05f), c);
                    break;
                case GlyphShape.Expand:
                case GlyphShape.Contract:
                    {
                        // Expand: elbows in the outer corners, arms reaching in. Contract: elbows near the middle, arms reaching out.
                        bool expand = shape == GlyphShape.Expand;
                        float e = expand ? .86f : .3f, d = expand ? -1 : 1, arm = .5f, t = .2f;
                        for (int sx = -1; sx <= 1; sx += 2)
                            for (int sy = -1; sy <= 1; sy += 2)
                            {
                                Span(vh, sx * e, sy * e, sx * (e + d * arm), sy * (e + d * t), c);
                                Span(vh, sx * e, sy * e, sx * (e + d * t), sy * (e + d * arm), c);
                            }
                        break;
                    }
                case GlyphShape.Note:
                    Ellipse(vh, -.44f, -.6f, .32f, .23f, -.35f, c);
                    Ellipse(vh, .5f, -.42f, .32f, .23f, -.35f, c);
                    Box(vh, -.2f, -.58f, -.07f, .62f, c);
                    Box(vh, .74f, -.4f, .87f, .8f, c);
                    Quad(vh, P(-.2f, .5f), P(.87f, .68f), P(.87f, .94f), P(-.2f, .76f), c);
                    break;
                case GlyphShape.Speaker:
                    Box(vh, -.9f, -.3f, -.5f, .3f, c);
                    Quad(vh, P(-.5f, -.3f), P(.02f, -.74f), P(.02f, .74f), P(-.5f, .3f), c);
                    if (!slashed)
                    {
                        Arc(vh, .02f, 0, .42f, -.8f, .8f, .14f, c);
                        Arc(vh, .02f, 0, .76f, -.8f, .8f, .14f, c);
                    }
                    break;
                case GlyphShape.Door:
                    Box(vh, -.9f, -.88f, -.7f, .88f, c);
                    Box(vh, -.9f, .68f, .12f, .88f, c);
                    Box(vh, -.9f, -.88f, .12f, -.68f, c);
                    Box(vh, -.3f, -.1f, .5f, .1f, c);
                    Tri(vh, P(.42f, .44f), P(.96f, 0), P(.42f, -.44f), c);
                    break;
            }
            if (slashed)
            {
                Line(vh, P(-.92f, .92f), P(.92f, -.92f), .36f, slashGap);
                Line(vh, P(-.88f, .88f), P(.88f, -.88f), .18f, slashColor);
            }
        }

        Vector2 P(float x, float y) => new Vector2(center.x + x * half, center.y + y * half);
        Vector2 Polar(float radius, float angle) => P(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);

        static void Tri(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero); vh.AddVert(b, col, Vector2.zero); vh.AddVert(c, col, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
        }

        static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero); vh.AddVert(b, col, Vector2.zero);
            vh.AddVert(c, col, Vector2.zero); vh.AddVert(d, col, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
        }

        void Box(VertexHelper vh, float x0, float y0, float x1, float y1, Color col) =>
            Quad(vh, P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1), col);

        /// <summary>Axis-aligned box between any two opposite corners.</summary>
        void Span(VertexHelper vh, float xa, float ya, float xb, float yb, Color col) =>
            Box(vh, Mathf.Min(xa, xb), Mathf.Min(ya, yb), Mathf.Max(xa, xb), Mathf.Max(ya, yb), col);

        void Fan(VertexHelper vh, Vector2 hub, Vector2[] ring, Color col)
        {
            int start = vh.currentVertCount;
            vh.AddVert(hub, col, Vector2.zero);
            foreach (var point in ring) vh.AddVert(point, col, Vector2.zero);
            for (int k = 0; k < ring.Length; k++) vh.AddTriangle(start, start + 1 + k, start + 1 + (k + 1) % ring.Length);
        }

        void Ellipse(VertexHelper vh, float x, float y, float rx, float ry, float tilt, Color col)
        {
            const int segments = 28;
            var ring = new Vector2[segments];
            float cos = Mathf.Cos(tilt), sin = Mathf.Sin(tilt);
            for (int k = 0; k < segments; k++)
            {
                float a = k * Mathf.PI * 2 / segments, px = Mathf.Cos(a) * rx, py = Mathf.Sin(a) * ry;
                ring[k] = P(x + px * cos - py * sin, y + px * sin + py * cos);
            }
            Fan(vh, P(x, y), ring, col);
        }

        void Arc(VertexHelper vh, float x, float y, float radius, float from, float to, float thickness, Color col)
        {
            const int segments = 12;
            for (int k = 0; k < segments; k++)
            {
                float a0 = Mathf.Lerp(from, to, k / (float)segments), a1 = Mathf.Lerp(from, to, (k + 1) / (float)segments);
                float r0 = radius - thickness * .5f, r1 = radius + thickness * .5f;
                Quad(vh,
                    P(x + Mathf.Cos(a0) * r0, y + Mathf.Sin(a0) * r0), P(x + Mathf.Cos(a1) * r0, y + Mathf.Sin(a1) * r0),
                    P(x + Mathf.Cos(a1) * r1, y + Mathf.Sin(a1) * r1), P(x + Mathf.Cos(a0) * r1, y + Mathf.Sin(a0) * r1), col);
            }
        }

        void Line(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color col)
        {
            var along = (b - a).normalized;
            var side = new Vector2(-along.y, along.x) * thickness * half * .5f;
            Quad(vh, a - side, b - side, b + side, a + side, col);
        }
    }
}
