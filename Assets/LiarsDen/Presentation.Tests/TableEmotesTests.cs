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
            Assert.That(Bubble.Find("Caption").GetComponent<Text>().text, Is.Empty);
            display.Show(0, "cheers"); Assert.That(Bubble.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void EmotesCannotInterceptClicksOrRenderRichText()
        {
            display.Show(0, "taunt");
            Assert.That(Bubble.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(Bubble.Find("Caption").GetComponent<Text>().supportRichText, Is.False);
            foreach (var graphic in Bubble.GetComponentsInChildren<Graphic>()) Assert.That(graphic.raycastTarget, Is.False);
        }
    }
}
