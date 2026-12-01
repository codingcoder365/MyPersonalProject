using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>Waiting disables card input without turning overlapping paper layers into a false highlight.</summary>
    public sealed class CardTurnStatePlayModeTests
    {
        GameObject canvasObject;
        RectTransform root;
        EventSystem events;
        CardStyle previousStyle;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            previousStyle = CardArtwork.CurrentStyle;
            CardArtwork.SetStyle(CardStyle.Classic);
            canvasObject = new GameObject("Card turn-state test canvas", typeof(RectTransform), typeof(Canvas));
            root = (RectTransform)canvasObject.transform;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            events = EventSystem.current;
            if (!events)
            {
                var eventObject = new GameObject("Card turn-state events", typeof(EventSystem));
                eventObject.transform.SetParent(root, false);
                events = eventObject.GetComponent<EventSystem>();
            }
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            CardArtwork.SetStyle(previousStyle);
            if (canvasObject) UnityEngine.Object.Destroy(canvasObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DisabledCardKeepsPaperOpaque_WhileBlockingPointerClicks()
        {
            var card = CardWidget.Create(root, 118);
            card.SetReadableIndex(true);
            int clicks = 0;
            card.SetClick(() => clicks++);
            card.Deal(.12f);
            card.ShowFace(Card.Queen);
            Assert.That(Body(card).GetComponent<CanvasGroup>().alpha, Is.Zero,
                "Keeping waiting cards opaque must preserve the existing deal fade.");
            yield return Until(() => Body(card).localScale.x > .99f &&
                Body(card).GetComponent<CanvasGroup>().alpha > .99f &&
                card.transform.Find("Body/Readable Index").gameObject.activeInHierarchy, "deal should settle");

            foreach (var style in new[] { CardStyle.Classic, CardStyle.House, CardStyle.Moonshine, CardStyle.Gilded })
            {
                CardArtwork.SetStyle(style);
                card.SetDim(true);
                yield return null;
                yield return null;
                Assert.That(card.GetComponent<Button>().IsInteractable(), Is.False);
                Click(card.gameObject);
                Assert.That(clicks, Is.Zero, "Waiting cards may remain readable, but cannot receive game input.");
                AssertOpaquePaper(card);
            }
            card.SetDim(false);
            Click(card.gameObject);
            Assert.That(clicks, Is.EqualTo(1), "Returning to the turn restores the existing click handler.");
            AssertOpaquePaper(card);
        }

        [UnityTest]
        public IEnumerator TurnChangeClearsSelectionAndLift_WithoutHighlightingTheRankPatch()
        {
            var controls = canvasObject.AddComponent<Controls>();
            controls.Build(root);
            controls.SetVisible(true);
            var changes = new List<int>();
            controls.SelectionChanged = changes.Add;
            var game = GameEngine.Create(GameMode.Deck,
                new[] { new HumanSeat("You", "rook", "local") }, 0, new System.Random(9));
            game.Wait.Starter = 0;
            GameEngine.Tick(game, game.Wait.At);
            controls.Render(GameEngine.View(game, 0));
            var cards = root.Find("Controls/Hand").GetComponentsInChildren<CardWidget>();
            yield return Until(() => cards.All(card =>
                Body(card).GetComponent<CanvasGroup>().alpha > .99f && Body(card).localScale.x > .99f &&
                card.transform.Find("Body/Readable Index").gameObject.activeInHierarchy), "hand should settle");
            Click(cards[0].gameObject);
            yield return Until(() => Body(cards[0]).anchoredPosition.y > 20, "selected card should lift");
            Assert.That(cards[0].transform.Find("Body/Ring").GetComponent<Image>().color.a, Is.GreaterThan(.9f));

            var waiting = GameEngine.View(game, 0);
            waiting.MyTurn = false;
            waiting.Turn = 1;
            controls.Render(waiting);
            CollectionAssert.AreEqual(new[] { 1, 0 }, changes, "The turn boundary clears cosmetic selection once.");
            foreach (var card in cards)
            {
                Assert.That(card.GetComponent<Button>().IsInteractable(), Is.False);
                Assert.That(card.transform.Find("Body/Ring").GetComponent<Image>().color.a, Is.Zero);
                Click(card.gameObject);
            }
            yield return Until(() => Mathf.Abs(Body(cards[0]).anchoredPosition.y) < .5f, "old selection lift should settle away");
            foreach (var card in cards) AssertOpaquePaper(card);
            CollectionAssert.AreEqual(new[] { 1, 0 }, changes, "Off-turn taps must not create new selections.");
            Assert.That(root.Find("Controls/Button 0").GetComponent<Button>().interactable, Is.False);
        }

        [UnityTest]
        public IEnumerator PokerOffTurnBlocksHoverAndSwitch_ThenRestoresChoosingOnTurn()
        {
            var controls = canvasObject.AddComponent<Controls>();
            controls.Build(root);
            controls.SetVisible(true);
            var sent = new List<GameAction>();
            controls.Send = sent.Add;
            var game = GameEngine.Create(GameMode.Poker,
                new[] { new HumanSeat("You", "rook", "local") }, 0, new System.Random(13));
            game.Wait.Starter = 0;
            GameEngine.Tick(game, game.Wait.At);
            var waiting = GameEngine.View(game, 0);
            waiting.MyTurn = false;
            waiting.Turn = 1;
            controls.Render(waiting);
            var cards = root.Find("Controls/Hand").GetComponentsInChildren<CardWidget>();
            Assert.That(cards.Length, Is.EqualTo(2));
            yield return Until(() => cards.All(card =>
                card.transform.Find("Body/Readable Index").gameObject.activeInHierarchy &&
                Body(card).localScale.x > .999f && Body(card).localScale.y > .999f &&
                Mathf.Abs(Body(card).anchoredPosition.y) < .05f), "Poker hand should finish its deal before hover is observed");
            var first = cards[0];
            Assert.That(first.GetComponent<Button>().IsInteractable(), Is.False,
                "A non-folded Poker hand must still disable its cards while another seat acts.");
            Canvas.ForceUpdateCanvases();
            var pointer = new PointerEventData(events)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, first.transform.position)
            };
            ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Click(root.Find("Controls/Chip 1").gameObject);
            Click(first.gameObject);
            yield return ObserveAnimation(.35f, () =>
            {
                Assert.That(Mathf.Abs(Body(first).anchoredPosition.y), Is.LessThan(.5f), "Off-turn hover must not raise a card as if it can be chosen.");
                Assert.That(Body(first).localScale.y, Is.EqualTo(1).Within(.003f), "Off-turn hover must not enlarge the card.");
                Assert.That(first.transform.Find("Body/Ring").GetComponent<Image>().color.a, Is.Zero);
                AssertOpaquePaper(first);
            });
            Assert.That(sent, Is.Empty);

            controls.Render(GameEngine.View(game, 0));
            Assert.That(first.GetComponent<Button>().IsInteractable(), Is.True);
            yield return Until(() => Body(first).anchoredPosition.y > 6, "Hover feedback should return on the local turn");
            ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Click(root.Find("Controls/Chip 1").gameObject);
            Click(first.gameObject);
            Assert.That(sent.Count, Is.EqualTo(1));
            Assert.That(sent[0].Type, Is.EqualTo(ActionType.Switch));
            Assert.That(sent[0].Index, Is.Zero);
        }

        static RectTransform Body(CardWidget card) => (RectTransform)card.transform.Find("Body");
        static void AssertOpaquePaper(CardWidget card)
        {
            Assert.That(Body(card).GetComponent<CanvasGroup>().alpha, Is.EqualTo(1).Within(.001f),
                "CanvasGroup alpha affects each Graphic separately: two .72 paper layers become .9216 over the rank, creating a false highlight.");
            Assert.That(card.transform.Find("Body/Readable Index").GetComponent<Image>().color.a, Is.EqualTo(1).Within(.001f));
            Assert.That(card.transform.Find("Body/Readable Index").gameObject.activeInHierarchy, Is.True);
        }
        void Click(GameObject target)
            => ExecuteEvents.Execute(target, new PointerEventData(events) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        static IEnumerator Until(Func<bool> ready, string message)
        {
            float deadline = Time.realtimeSinceStartup + 30;
            float animationTime = 0;
            while (!ready())
            {
                Assert.That(animationTime, Is.LessThan(5), message);
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), message);
                yield return null;
                animationTime += Mathf.Min(Time.unscaledDeltaTime, .05f);
            }
        }
        static IEnumerator ObserveAnimation(float seconds, Action assertion)
        {
            float deadline = Time.realtimeSinceStartup + 30;
            float animationTime = 0;
            int frames = 0;
            while (frames < 12 || animationTime < seconds)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "Card animation observation must not stall.");
                assertion();
                frames++;
                yield return null;
                animationTime += Mathf.Min(Time.unscaledDeltaTime, .05f);
            }
            assertion();
        }
    }
}
