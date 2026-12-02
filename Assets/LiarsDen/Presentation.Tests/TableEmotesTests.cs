using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class TableEmotesTests
    {
        GameObject canvasObject, actorObject;
        TableEmotes display;
        RectTransform canvas;

        [SetUp]
        public void SetUp()
        {
            canvasObject = new GameObject("Emote test UI", typeof(RectTransform), typeof(Canvas));
            canvas = (RectTransform)canvasObject.transform;
            actorObject = new GameObject("Synthetic actor", typeof(CharacterView));
            display = canvasObject.AddComponent<TableEmotes>();
            display.Build(canvas);
            display.Bind(new[] { actorObject.GetComponent<CharacterView>() }, null);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(canvasObject);
            Object.DestroyImmediate(actorObject);
        }

        RectTransform Bubble => (RectTransform)canvas.Find("Table Emotes/Seat emote 0");

        [Test]
        public void UnknownIdsAndUnboundSeatsNeverDisplayReceivedContent()
        {
            display.Show(0, "<size=900>unexpected</size>");
            display.Show(-1, "laugh"); display.Show(4, "laugh"); display.Show(1, "laugh");
            Assert.That(Bubble.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void LocalMuteImmediatelyClearsAndSuppressesEmotesWithoutReplay()
        {
            display.Show(0, "laugh"); Assert.That(Bubble.gameObject.activeSelf, Is.True);
            display.SetMuted(true); Assert.That(Bubble.gameObject.activeSelf, Is.False);
            display.Show(0, "cheers"); display.SetMuted(false);
            Assert.That(Bubble.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void BindingNewRoomClearsOldSeatReaction()
        {
            display.Show(0, "panic");
            display.Bind(null, null);
            Assert.That(Bubble.gameObject.activeSelf, Is.False);
            Assert.That(Bubble.Find("Sticker").GetComponent<Image>().sprite, Is.Null);
            display.Show(0, "cheers"); Assert.That(Bubble.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void BurstAndSparksSitBehindTheStickerWithoutTextOrClicks_AndClearWithMute()
        {
            display.Show(0, "cheers");
            var fx = (RectTransform)canvas.Find("Table Emotes/Seat emote fx 0");
            Assert.That(fx.gameObject.activeSelf, Is.True);
            Assert.That(fx.GetSiblingIndex(), Is.LessThan(Bubble.GetSiblingIndex()), "Effects draw behind the sticker.");
            Assert.That(fx.GetComponentsInChildren<Text>(true), Is.Empty);
            Assert.That(fx.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            foreach (var graphic in fx.GetComponentsInChildren<Graphic>(true)) Assert.That(graphic.raycastTarget, Is.False);
            Assert.That(fx.GetComponentsInChildren<VectorGlyph>(true).Length, Is.EqualTo(1 + EmoteMotion.ParticleCount));
            Assert.That(fx.Find("Spark 0").GetComponent<VectorGlyph>().Shape, Is.EqualTo(GlyphShape.Square), "Cheers throws confetti.");
            display.Show(0, "panic");
            Assert.That(fx.Find("Spark 0").GetComponent<VectorGlyph>().Shape, Is.EqualTo(GlyphShape.Drop), "Panic flings sweat.");
            display.SetMuted(true);
            Assert.That(fx.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void SpeakerGesturesOnlyWhenIdle_NeverOverAPublicReactionOrAsAGhost()
        {
            var actor = actorObject.GetComponent<CharacterView>();
            var witness = new GameObject("Staggered witness", typeof(CharacterView)).GetComponent<CharacterView>();
            var ghost = new GameObject("Ghost actor", typeof(CharacterView)).GetComponent<CharacterView>();
            try
            {
                display.Bind(new[] { actor, witness, ghost }, null);
                display.Show(0, "suspect");
                Assert.That(actor.Reaction, Is.EqualTo(CharacterReaction.Accuse));
                actor.React(CharacterReaction.Shock, 2f);
                display.Show(0, "laugh");
                Assert.That(actor.Reaction, Is.EqualTo(CharacterReaction.Shock), "A public game reaction keeps precedence.");

                witness.React(CharacterReaction.Shock, 1f, .6f);
                display.Show(1, "laugh");
                Assert.That(witness.Reaction, Is.EqualTo(CharacterReaction.Idle), "A staggered witness beat still waits its turn.");
                Assert.That(witness.ReactionProgress, Is.Zero, "The pending public reaction is not replaced by the emote.");

                ghost.Ghost = true;
                display.Show(2, "cheers");
                Assert.That(ghost.Reaction, Is.EqualTo(CharacterReaction.Idle), "Ghosts keep their float.");
                Assert.That(ghost.ReactionProgress, Is.EqualTo(1));
                Assert.That(canvas.Find("Table Emotes/Seat emote 2").gameObject.activeSelf, Is.True, "The sticker still shows.");
            }
            finally { Object.DestroyImmediate(witness.gameObject); Object.DestroyImmediate(ghost.gameObject); }
        }

        [Test]
        public void StickersHaveNoCaptionOrPaperAndCannotInterceptClicks()
        {
            display.Show(0, "taunt");
            Assert.That(Bubble.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(Bubble.GetComponentsInChildren<Text>(true), Is.Empty);
            var images = Bubble.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(1), "The sticker has no extra paper or caption rectangle.");
            Assert.That(images[0].name, Is.EqualTo("Sticker"));
            Assert.That(images[0].sprite, Is.Not.Null);
            Assert.That(images[0].preserveAspect, Is.True);
            foreach (var graphic in Bubble.GetComponentsInChildren<Graphic>()) Assert.That(graphic.raycastTarget, Is.False);
        }
    }
}
