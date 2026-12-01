using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>The moonshine shot-glass row: literal odds, spike-and-shuffle, a ticker that lands, and readable art.</summary>
    public sealed class ShotGlassRowTests
    {
        GameObject canvas;

        [TearDown]
        public void Cleanup() { if (canvas) Object.Destroy(canvas); }

        [Test]
        public void Painter_DrawsDistinctFullEmptyCleanAndSpikedGlasses()
        {
            int amber = Count(ShotGlassArt.Paint(GlassState.Full), 200, 130, 30);
            int green = Count(ShotGlassArt.Paint(GlassState.Poisoned), 100, 190, 40);
            Assert.That(ShotGlassArt.Paint(GlassState.Full).Length, Is.EqualTo(ShotGlassArt.Width * ShotGlassArt.Height * 4));
            Assert.That(amber, Is.GreaterThan(1500), "a full glass is mostly moonshine");
            Assert.That(Count(ShotGlassArt.Paint(GlassState.Empty), 200, 130, 30), Is.Zero, "an empty glass has no moonshine");
            Assert.That(green, Is.GreaterThan(1000), "the spiked glass turns green");
            Assert.That(Count(ShotGlassArt.Paint(GlassState.Clean), 40, 190, 100), Is.GreaterThan(150), "a clean shot gets a green check");
            Assert.That(ShotGlassArt.Paint(GlassState.Full)[3], Is.Zero, "outside the glass stays transparent");
        }

        [Test]
        public void Captions_StateTheOddsInPlainWords()
        {
            Assert.That(ShotGlassRow.Describe(6, 0, 1), Is.EqualTo("Drink 1 of 6 shots. One is spiked."));
            Assert.That(ShotGlassRow.Describe(6, 4, 1), Is.EqualTo("Drink 1 of 2 shots. One is spiked."));
            Assert.That(ShotGlassRow.Describe(6, 5, 1), Is.EqualTo("One shot left, and it's spiked."));
            Assert.That(ShotGlassRow.Describe(8, 0, 3), Is.EqualTo("Drink 1 of 8 shots. 3 are spiked."));
            Assert.That(ShotGlassRow.Describe(8, 0, 8), Is.EqualTo("All 8 shots are spiked."));
            Assert.That(ShotGlassRow.PoisonedFromOdds("3 of 8 loaded"), Is.EqualTo(3));
            Assert.That(ShotGlassRow.PoisonedFromOdds("8 of 8 loaded, jams 5% of the time"), Is.EqualTo(8));
            Assert.That(ShotGlassRow.PoisonedFromOdds("1 in 5"), Is.EqualTo(1));
            Assert.That(ShotGlassRow.PoisonedFromOdds(null, 2), Is.EqualTo(2));
            Assert.That(ShotGlassRow.LeftFromDeckOdds("1 in 6"), Is.EqualTo(6));
            Assert.That(ShotGlassRow.LeftFromDeckOdds("1 in 2"), Is.EqualTo(2));
            Assert.That(ShotGlassRow.LeftFromDeckOdds("3 of 8 loaded"), Is.EqualTo(6), "not Deck odds: fall back to a full tray");
        }

        [UnityTest]
        public IEnumerator DeckRow_TicksOverFullGlassesOnly_LandsOnThePick_AndSurvivesRepeatRenders()
        {
            canvas = new GameObject("Canvas", typeof(Canvas));
            var row = ShotGlassRow.Create(canvas.transform, 60f);
            row.Present(6, 2, 1);
            Assert.That(row.gameObject.activeSelf, Is.True);
            Assert.That(row.StateOf(0), Is.EqualTo(GlassState.Empty));
            Assert.That(row.StateOf(1), Is.EqualTo(GlassState.Empty));
            Assert.That(row.StateOf(2), Is.EqualTo(GlassState.Full));
            Assert.That(row.Caption, Is.EqualTo("Drink 1 of 4 shots. One is spiked."));

            row.Spin();
            var seen = new System.Collections.Generic.HashSet<int>();
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime)
            {
                yield return null;
                if (row.Cursor >= 0) seen.Add(row.Cursor);
            }
            Assert.That(seen.Count, Is.GreaterThan(2), "the highlight should visit several glasses");
            foreach (int i in seen) Assert.That(i, Is.InRange(2, 5), "already-drunk glasses are never picked");

            row.Present(6, 2, 1);                    // a re-render between spin and result keeps the pick
            int pick = row.Cursor;
            row.Land(true);
            Assert.That(row.Landed, Is.EqualTo(pick));
            Assert.That(row.StateOf(pick), Is.EqualTo(GlassState.Poisoned));
            Assert.That(row.GlassAt(pick).sprite.name, Is.EqualTo("Shot glass Poisoned"));
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(row.Cursor, Is.EqualTo(pick), "the highlight stays put once it lands");
            row.Clear();
            Assert.That(row.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator PokerRow_SpikesThenShufflesFullGlasses_ThenTicksAndLands()
        {
            canvas = new GameObject("Canvas", typeof(Canvas));
            var row = ShotGlassRow.Create(canvas.transform, 60f);
            row.Present(8, 0, 3);
            Assert.That(row.Caption, Is.EqualTo("Drink 1 of 8 shots. 3 are spiked."));
            row.SpikeThenSpin();
            Assert.That(row.Shuffling, Is.True);
            Assert.That(row.Spinning, Is.False, "the ticker waits for the spike and the shuffle");
            bool sawFlash = false;
            for (float t = 0; t < .7f; t += Time.unscaledDeltaTime)
            {
                yield return null;
                for (int s = 0; s < 8; s++) if (row.GlassAt(s) && row.GlassAt(s).color.b < .9f) sawFlash = true;
            }
            Assert.That(sawFlash, Is.True, "spiked glasses flash green as the drops land");
            for (float t = 0; t < 1.5f && !row.Spinning; t += Time.unscaledDeltaTime) yield return null;
            Assert.That(row.Spinning, Is.True, "after the shuffle the ticker starts");
            var occupied = Enumerable.Range(0, 8).Select(s => row.GlassAt(s)).ToList();
            Assert.That(occupied.All(g => g), Is.True, "every slot still holds exactly one glass after shuffling");
            Assert.That(occupied.Distinct().Count(), Is.EqualTo(8));

            yield return new WaitForSecondsRealtime(.3f);
            row.Land(false);
            Assert.That(row.StateOf(row.Landed), Is.EqualTo(GlassState.Clean));
            Assert.That(row.GlassAt(row.Landed).sprite.name, Is.EqualTo("Shot glass Clean"));

            // A late joiner can land straight from the prelude without seeing it.
            row.Present(8, 0, 5);
            row.SpikeThenSpin();
            row.Land(true);
            Assert.That(row.Shuffling, Is.False);
            Assert.That(row.StateOf(row.Landed), Is.EqualTo(GlassState.Poisoned));
        }

        static int Count(byte[] px, int r, int g, int b)
        {
            int n = 0;
            for (int i = 0; i < px.Length; i += 4)
                if (px[i + 3] > 200 && System.Math.Abs(px[i] - r) < 45 && System.Math.Abs(px[i + 1] - g) < 45 && System.Math.Abs(px[i + 2] - b) < 45) n++;
            return n;
        }
    }
}
