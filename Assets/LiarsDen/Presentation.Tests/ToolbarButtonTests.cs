using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class ToolbarButtonTests
    {
        [Test]
        public void EveryIconHasItsOwnRendererAndDrawsGeometry_OffAddsARedSlash()
        {
            var canvas = new GameObject("Toolbar icon test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var view = ToolbarButton.Create((RectTransform)canvas.transform, "Music toggle", GlyphShape.Note, "Music: on", () => { },
                    ToolbarButton.MusicSlot);
                Assert.That(view.Glyph.GetComponent<CanvasRenderer>(), Is.Not.Null, "Without its own CanvasRenderer uGUI never draws the icon.");
                Assert.That(view.Glyph.raycastTarget, Is.False);
                var populate = typeof(VectorGlyph).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new[] { typeof(VertexHelper) }, null);
                foreach (GlyphShape shape in System.Enum.GetValues(typeof(GlyphShape)))
                {
                    if (shape == GlyphShape.None) continue;
                    view.Glyph.Shape = shape; view.Glyph.Slashed = false;
                    Assert.That(Mesh(view.Glyph, populate, out bool red), Is.GreaterThan(2), shape + " draws a visible icon.");
                    Assert.That(red, Is.False, shape + " has no off bar while on.");
                    view.Glyph.Slashed = true;
                    Assert.That(Mesh(view.Glyph, populate, out red), Is.GreaterThan(2));
                    Assert.That(red, Is.True, shape + " shows the red off bar.");
                }
                view.Glyph.Shape = GlyphShape.Note; view.Glyph.Slashed = false;
                view.Set("Music: off", true);
                Assert.That(view.Off && view.Glyph.Slashed, Is.True);
                Assert.That(view.Label.text, Is.EqualTo("Music: off"));
                Assert.That(view.TipVisible, Is.False, "The caption stays hidden until hover, focus or tap.");
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        static int Mesh(VectorGlyph glyph, MethodInfo populate, out bool red)
        {
            using (var vh = new VertexHelper())
            {
                populate.Invoke(glyph, new object[] { vh });
                red = false;
                var vertex = new UIVertex();
                for (int i = 0; i < vh.currentVertCount; i++)
                {
                    vh.PopulateUIVertex(ref vertex, i);
                    if (vertex.color.r > 150 && vertex.color.g < 90 && vertex.color.b < 90) red = true;
                }
                return vh.currentVertCount;
            }
        }
    }
}
