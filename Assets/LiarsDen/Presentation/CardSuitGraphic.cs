using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Font-independent standard suits: clubs, diamonds, hearts, spades. Caller owns color and visibility.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CardSuitGraphic : MaskableGraphic
    {
        sealed class Shape
        {
            public readonly Vector2[] Points;
            public readonly int[] Triangles;
            public Shape(List<Vector2> points)
            {
                // All fills are triangulated once; concave notches never use an outside-center triangle fan.
                if ((points[0] - points[points.Count - 1]).sqrMagnitude < .00000001f) points.RemoveAt(points.Count - 1);
                float area = 0;
                for (int i = 0; i < points.Count; i++) area += Cross(points[i], points[(i + 1) % points.Count]);
                if (area < 0) points.Reverse();
                Points = points.ToArray();
                Triangles = Triangulate(Points);
            }
        }

        static readonly Shape[] Shapes = { Club(), Diamond(), Heart(), Spade() };
        int suit = -1;

        public void SetSuit(int value)
        {
            value = value >= 0 && value < 4 ? value : -1;
            if (suit == value) return;
            suit = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (suit < 0) return;
            var rect = GetPixelAdjustedRect();
            float scale = Mathf.Min(rect.width, rect.height) * .94f;
            if (scale <= 0) return;
            var shape = Shapes[suit];
            Color32 ink = color;
            foreach (var point in shape.Points)
            {
                var p = rect.center + point * scale;
                vertices.AddVert(new Vector3(p.x, p.y), ink, Vector2.zero);
            }
            for (int i = 0; i < shape.Triangles.Length; i += 3)
                vertices.AddTriangle(shape.Triangles[i], shape.Triangles[i + 1], shape.Triangles[i + 2]);
        }

        static Shape Diamond() => new Shape(new List<Vector2> {
            new Vector2(0,.5f), new Vector2(.36f,0), new Vector2(0,-.5f), new Vector2(-.36f,0) });

        static Vector2 HeartPoint(double angle)
        {
            double s = Math.Sin(angle);
            return new Vector2((float)(.5 * s * s * s),
                (float)((13 * Math.Cos(angle) - 5 * Math.Cos(2 * angle) - 2 * Math.Cos(3 * angle) - Math.Cos(4 * angle) + 2.5) / 32));
        }

        static Shape Heart()
        {
            var points = new List<Vector2>(64);
            for (int i = 0; i < 64; i++) points.Add(HeartPoint(i * Math.PI * 2 / 64));
            return new Shape(points);
        }

        static Shape Spade()
        {
            var points = new List<Vector2>(57);
            // Remove the inverted heart's notch and join its two shoulders directly into a flared stem.
            for (int i = 0; i <= 52; i++)
            {
                var p = HeartPoint(.5 + i * (Math.PI * 2 - 1) / 52);
                points.Add(new Vector2(p.x * .94f, .12f - p.y * .75f));
            }
            points.Add(new Vector2(-.065f, -.32f)); points.Add(new Vector2(-.18f, -.49f));
            points.Add(new Vector2(.18f, -.49f)); points.Add(new Vector2(.065f, -.32f));
            return new Shape(points);
        }

        static Shape Club()
        {
            const double radius = .24, horizontal = .25, vertical = .28;
            double distance = Math.Sqrt(horizontal * horizontal + vertical * vertical);
            double halfChord = Math.Sqrt(radius * radius - distance * distance / 4);
            double x = horizontal / 2 + vertical / distance * halfChord;
            double y = .10 + horizontal / distance * halfChord;
            double topAngle = Math.Atan2(y - .24, x), sideAngle = Math.Atan2(y + .04, x - .25);
            var points = new List<Vector2>(68);
            Arc(points, 0, .24, radius, Math.PI - topAngle, topAngle, 20, true);
            Arc(points, .25, -.04, radius, sideAngle, -Math.PI * .75, 22, false);
            points.Add(new Vector2(.065f, -.33f)); points.Add(new Vector2(.18f, -.49f));
            points.Add(new Vector2(-.18f, -.49f)); points.Add(new Vector2(-.065f, -.33f));
            Arc(points, -.25, -.04, radius, -Math.PI * .25, -Math.PI - sideAngle, 22, true);
            return new Shape(points);
        }

        static void Arc(List<Vector2> points, double x, double y, double radius, double from, double to, int steps, bool includeFirst)
        {
            for (int i = includeFirst ? 0 : 1; i <= steps; i++)
            {
                double a = from + (to - from) * i / steps;
                points.Add(new Vector2((float)(x + Math.Cos(a) * radius), (float)(y + Math.Sin(a) * radius)));
            }
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static float Turn(Vector2 a, Vector2 b, Vector2 c) => Cross(b - a, c - a);
        static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            => Turn(a, b, p) >= -.0000001f && Turn(b, c, p) >= -.0000001f && Turn(c, a, p) >= -.0000001f;

        static int[] Triangulate(Vector2[] points)
        {
            var remaining = new List<int>(points.Length);
            var result = new List<int>((points.Length - 2) * 3);
            for (int i = 0; i < points.Length; i++) remaining.Add(i);
            int guard = points.Length * points.Length;
            while (remaining.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int i = 0; i < remaining.Count; i++)
                {
                    int a = remaining[(i + remaining.Count - 1) % remaining.Count], b = remaining[i], c = remaining[(i + 1) % remaining.Count];
                    if (Turn(points[a], points[b], points[c]) <= .0000001f) continue;
                    bool contains = false;
                    foreach (int other in remaining)
                        if (other != a && other != b && other != c && Inside(points[other], points[a], points[b], points[c])) { contains = true; break; }
                    if (contains) continue;
                    result.Add(a); result.Add(b); result.Add(c);
                    remaining.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) break;
            }
            if (remaining.Count != 3) throw new InvalidOperationException("Card suit outline could not be triangulated.");
            result.Add(remaining[0]); result.Add(remaining[1]); result.Add(remaining[2]);
            return result.ToArray();
        }
    }
}
