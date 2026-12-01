using System;
using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>Disclosure boundaries for live card indices, including reused and cancelled card animations.</summary>
    public sealed class CardReadableIndexPlayModeTests
    {
        GameObject canvasObject;
        RectTransform canvasRoot;
        CardStyle previousStyle;

        [UnitySetUp]
        public IEnumerator CreateCanvas()
        {
            previousStyle = CardArtwork.CurrentStyle;
            CardArtwork.SetStyle(CardStyle.Classic);
            canvasObject = new GameObject("Readable index test canvas", typeof(RectTransform), typeof(Canvas));
            canvasRoot = (RectTransform)canvasObject.transform;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator RemoveCanvas()
        {
            CardArtwork.SetStyle(previousStyle);
            if (canvasObject) UnityEngine.Object.Destroy(canvasObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator IndexStaysHiddenDuringDeal_AndShowBackCancelsEveryQueuedReveal()
        {
            var card = CardWidget.Create(canvasRoot, 118);
            card.SetReadableIndex(true);
            AssertHidden(card);
            card.Deal(.30f);
            card.ShowFace(Card.Queen);
            // Update advances by at most .05sec; these frames remain within the stagger delay.
            for (int frame = 0; frame < 3; frame++)
            {
                yield return null;
                AssertHidden(card);
            }
            card.ShowBack();
            CardArtwork.SetStyle(CardStyle.Moonshine);
            card.SetReadableIndex(false);
            card.SetReadableIndex(true);
            yield return Observe(.85f, () => AssertHidden(card));

            card.ShowFace(Card.King);
            yield return Until(() => IsIndex(card, "K"), "the permitted king should reveal");
            AssertVisibleSuit(card);
            card.ShowFace(Card.Joker);
            yield return null;
            card.ShowBack();
            AssertHidden(card);
            yield return Observe(.45f, () => AssertHidden(card));
        }

        [UnityTest]
        public IEnumerator ReplacementAndPackRefreshKeepOldIndex_UntilTheLatestFaceReveals()
        {
            var card = CardWidget.Create(canvasRoot, 118);
            card.SetReadableIndex(true);
            card.ShowFace(Card.King);
            yield return Until(() => IsIndex(card, "K") && Body(card).localScale.x > .99f, "initial king should settle");

            card.ShowFace(Card.Queen);
            Assert.That(IsIndex(card, "K"), Is.True, "A queued replacement cannot expose its rank immediately.");
            yield return null;
            card.ShowFace(Card.Ace);
            CardArtwork.SetStyle(CardStyle.Gilded);
            card.SetReadableIndex(false);
            card.SetReadableIndex(true);
            Assert.That(IsIndex(card, "K"), Is.True, "Changing visibility or pack must repaint only the already-public face.");
            for (int frame = 0; frame < 2; frame++)
            {
                yield return null;
                Assert.That(IsIndex(card, "K"), Is.True, "The index must stay in sync with the old face during the closing half.");
            }
            yield return Until(() => IsIndex(card, "A"), "the latest queued ace should reveal", () =>
                Assert.That(IsIndex(card, "Q"), Is.False, "A superseded queen must never flash in the index."));
            Assert.That(card.transform.Find("Body/Classic Face").GetComponent<Image>().sprite, Is.SameAs(CardArtwork.Face(Card.Ace)));
            AssertVisibleSuit(card);
            yield return Observe(.35f, () => Assert.That(IsIndex(card, "A"), Is.True));
        }

        [UnityTest]
        public IEnumerator HiddenAndSpectatorHandsExposeNoReadableIndices()
        {
            var controls = canvasObject.AddComponent<Controls>();
            controls.Build(canvasRoot);
            controls.SetVisible(true);
            var game = GameEngine.Create(GameMode.Deck,
                new[] { new HumanSeat("You", "rook", "local") }, 0, new System.Random(8));
            game.Wait.Starter = 0;
            GameEngine.Tick(game, game.Wait.At);
            controls.Render(GameEngine.View(game, 0));
            var hand = canvasRoot.Find("Controls/Hand");
            var cards = hand.GetComponentsInChildren<CardWidget>();
            Assert.That(cards.Length, Is.EqualTo(5));
            yield return Until(() => cards.All(card => Index(card).gameObject.activeInHierarchy), "private hand indices should reveal");

            controls.SetVisible(false);
            Assert.That(cards.All(card => !Index(card).gameObject.activeInHierarchy), Is.True,
                "Hiding the private controls must hide the new labels immediately.");
            controls.Render(GameEngine.View(game, -1));
            controls.SetVisible(true);
            Assert.That(hand.GetComponentsInChildren<CardWidget>(), Is.Empty, "A spectator snapshot cannot display a stale hand.");
            CardArtwork.SetStyle(CardStyle.House);
            yield return Observe(.4f, () =>
                Assert.That(cards.All(card => !Index(card).gameObject.activeInHierarchy), Is.True));
        }

        static RectTransform Body(CardWidget card) => (RectTransform)card.transform.Find("Body");
        static Transform Index(CardWidget card) => card.transform.Find("Body/Readable Index");
        static bool IsIndex(CardWidget card, string rank)
            => Index(card).gameObject.activeInHierarchy &&
                string.Equals(Index(card).Find("Value").GetComponent<Text>().text.Split('\n')[0], rank, StringComparison.Ordinal);
        static void AssertHidden(CardWidget card)
        {
            Assert.That(Index(card).gameObject.activeInHierarchy, Is.False);
            Assert.That(Index(card).gameObject.activeSelf, Is.False);
            var suit = Index(card).GetComponentInChildren<CardSuitGraphic>(true);
            Assert.That(suit, Is.Not.Null);
            Assert.That(suit.isActiveAndEnabled, Is.False, "A hidden rank cannot leave a visible suit behind.");
            Assert.That(card.transform.Find("Body/Back").GetComponent<Image>().enabled, Is.True);
            Assert.That(card.transform.Find("Body/Classic Face").GetComponent<Image>().enabled, Is.False);
        }
        static void AssertVisibleSuit(CardWidget card)
        {
            Canvas.ForceUpdateCanvases();
            var suit = Index(card).GetComponentInChildren<CardSuitGraphic>();
            Assert.That(suit, Is.Not.Null, "Suit legibility must not depend on glyphs missing from the body font.");
            Assert.That(suit.isActiveAndEnabled, Is.True);
            Assert.That(suit.canvasRenderer.GetMesh().vertexCount, Is.GreaterThan(0));
        }
        static IEnumerator Until(Func<bool> ready, string why, Action eachFrame = null)
        {
            float deadline = Time.realtimeSinceStartup + 5;
            while (!ready() && Time.realtimeSinceStartup < deadline)
            {
                eachFrame?.Invoke();
                yield return null;
            }
            Assert.That(ready(), Is.True, why);
        }
        static IEnumerator Observe(float seconds, Action assertion)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            do { assertion(); yield return null; } while (Time.realtimeSinceStartup < deadline);
            assertion();
        }
    }
}
