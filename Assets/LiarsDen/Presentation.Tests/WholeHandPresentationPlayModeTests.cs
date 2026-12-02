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
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    public sealed class WholeHandPresentationPlayModeTests
    {
        GameObject owner, cameraObject;
        RectTransform root;
        EventSystem events;
        CardStyle originalStyle;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            originalStyle = CardArtwork.CurrentStyle;
            CardArtwork.SetStyle(CardStyle.Classic);
            owner = new GameObject("Whole hand presentation", typeof(RectTransform), typeof(Canvas));
            owner.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            root = (RectTransform)owner.transform;
            events = EventSystem.current;
            if (!events)
            {
                var eventObject = new GameObject("Whole hand events", typeof(EventSystem));
                eventObject.transform.SetParent(root, false); events = eventObject.GetComponent<EventSystem>();
            }
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            CardArtwork.SetStyle(originalStyle);
            if (owner) Object.Destroy(owner);
            if (cameraObject) Object.Destroy(cameraObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelectionUsesPublishedLimit_PreservesFiveOnRepaint_AndSendsEverySelectedIndex()
        {
            var controls = owner.AddComponent<Controls>(); controls.Build(root); controls.SetVisible(true);
            var selections = new List<int>(); var actions = new List<GameAction>();
            controls.SelectionChanged = selections.Add; controls.Send = actions.Add;
            var view = Hand(3); controls.Render(view);
            var cards = root.Find("Controls/Hand").GetComponentsInChildren<CardWidget>();
            yield return Until(() => !Part<Image>(cards[4], "Back").enabled);
            foreach (var card in cards) Click(card.gameObject);
            Assert.That(selections, Is.EqualTo(new[] { 1, 2, 3 }), "Standard remains a three-card maximum.");
            Assert.That(root.Find("Controls/Button 0").GetComponentInChildren<Text>().text, Does.StartWith("Claim 3"));

            view.Deck.MaxPlayCards = 5; controls.Render(view);
            Click(cards[3].gameObject); Click(cards[4].gameObject);
            Assert.That(selections.Last(), Is.EqualTo(5));
            int callbacks = selections.Count;
            for (int i = 0; i < 3; i++) { view.Version++; controls.Render(view); yield return null; }
            Assert.That(selections.Count, Is.EqualTo(callbacks), "Metadata repaint neither drops nor repeats the five-card choice.");
            foreach (var card in cards) Assert.That(Part<Image>(card, "Ring").color, Is.EqualTo(PlaceholderArt.Brass));
            Click(root.Find("Controls/Button 0").gameObject);
            Assert.That(actions.Count, Is.EqualTo(1));
            Assert.That(actions[0].Type, Is.EqualTo(ActionType.Play));
            Assert.That(actions[0].Indices, Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
            Assert.That(selections.Last(), Is.Zero);

            foreach (var card in cards) Click(card.gameObject);
            view.Deck.MaxPlayCards = 3; controls.Render(view);
            Assert.That(selections.Last(), Is.EqualTo(3), "A replacement room cannot keep a stale five-card choice.");
            controls.SetVisible(false);
            Assert.That(selections.Last(), Is.Zero);
        }

        [UnityTest]
        public IEnumerator FirstOutFinalChallengeClearsCardChoice_OffersOnlyAcceptOrLiar_AndStopsAfterTurn()
        {
            var controls = owner.AddComponent<Controls>(); controls.Build(root); controls.SetVisible(true);
            var actions = new List<GameAction>(); var selections = new List<int>();
            controls.Send = actions.Add; controls.SelectionChanged = selections.Add;
            var view = Hand(5); controls.Render(view);
            var cards = root.Find("Controls/Hand").GetComponentsInChildren<CardWidget>();
            yield return Until(() => !Part<Image>(cards[4], "Back").enabled);
            Click(cards[0].gameObject); Assert.That(selections.Last(), Is.EqualTo(1));
            view.Deck.FinalClaim = 1; view.Deck.Last = new LastPlayView { Pid = 1, N = 5 };
            view.Players[1].Cards = 0; view.Players[1].Name = "LongNickname";
            controls.Render(view);
            Assert.That(selections.Last(), Is.Zero, "A final challenge cannot keep an ordinary card choice.");
            var accept = root.Find("Controls/Button 0").GetComponent<Button>();
            var liar = root.Find("Controls/Button 1").GetComponent<Button>();
            Assert.That(accept.GetComponentInChildren<Text>().text, Is.EqualTo("Let LongNickname win"));
            Assert.That(accept.GetComponentInChildren<Text>().resizeTextForBestFit, Is.True);
            Assert.That(accept.interactable && liar.interactable, Is.True);
            Assert.That(root.Find("Controls/Button 2").gameObject.activeSelf, Is.False);
            foreach (var card in cards) { Assert.That(card.GetComponent<Button>().interactable, Is.False); Click(card.gameObject); }
            Assert.That(selections.Last(), Is.Zero);
            Assert.That(actions, Is.Empty);
            Click(accept.gameObject);
            Assert.That(actions.Single().Type, Is.EqualTo(ActionType.Accept));
            Click(liar.gameObject);
            Assert.That(actions.Last().Type, Is.EqualTo(ActionType.Liar));
            Assert.That(actions.Count, Is.EqualTo(2));
            view.MyTurn = false; view.Phase = Phase.Busy; controls.Render(view);
            Click(accept.gameObject); Click(liar.gameObject);
            Assert.That(actions.Count, Is.EqualTo(2), "The previous challenge cannot dispatch after the public turn ends.");

            var table = owner.AddComponent<TableCards>();
            table.Init(new[] { Vector3.forward, Vector3.left, Vector3.back, Vector3.right }, Vector3.zero);
            view.MyTurn = true; view.Phase = Phase.Turn; table.Render(view); table.SetSelectedCount(0, 5);
            Assert.That(table.SelectedCount(0), Is.Zero, "A late cosmetic choice cannot lift cards during the final challenge.");
        }

        [UnityTest]
        public IEnumerator FiveSelectedBacksAndFiveThrowsRemainPrivate_ThenClearOnTurnChange()
        {
            var actor = CharacterView.Create(root, Vector3.forward); actor.Setup("🦝"); actor.enabled = false;
            var objectCards = new GameObject("Whole hand backs"); objectCards.transform.SetParent(root, false);
            var table = objectCards.AddComponent<TableCards>();
            table.Init(new[] { Vector3.forward, Vector3.left, Vector3.back, Vector3.right }, Vector3.zero,
                new[] { actor, null, null, null });
            var view = Hand(5); table.Render(view);
            yield return Until(() => objectCards.GetComponentsInChildren<SpriteRenderer>().All(x => x.color.a >= .99f));
            table.SetSelectedCount(0, 99);
            Assert.That(table.SelectedCount(0), Is.EqualTo(5));
            yield return For(.7f, () => OnlyBacks(objectCards));
            var fan = objectCards.GetComponentsInChildren<SpriteRenderer>().Where(x => x.name == "Seat 0 card").ToArray();
            Assert.That(fan, Has.Length.EqualTo(5));
            Assert.That(fan.All(x => x.transform.position.y > actor.HandPosition.y + .09f), Is.True,
                "Every selected back is lifted, including the formerly capped fourth and fifth.");

            view.Hand.Clear(); view.Players[0].Cards = 0; view.Deck.Pile = 5;
            view.Deck.Last = new LastPlayView { Pid = 0, N = 5 };
            view.Fx = new FxEvent { Kind = FxKind.Card, N = 2 }; view.Turn = 1; view.MyTurn = false;
            table.Render(view);
            Assert.That(table.SelectedCount(0), Is.Zero);
            Assert.That(objectCards.GetComponentsInChildren<SpriteRenderer>().Count(x => x.name == "Flying card"), Is.EqualTo(5));
            yield return For(.9f, () => OnlyBacks(objectCards));
            table.Clear();
            Assert.That(objectCards.GetComponentsInChildren<SpriteRenderer>(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FivePublicFacesFinishBeforeVerdict_KeepalivesDoNotReplay_AndCancelHidesEveryFace()
        {
            cameraObject = new GameObject("Whole hand reveal camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>(); camera.enabled = false;
            camera.transform.position = new Vector3(0, 3, -6); camera.transform.LookAt(Vector3.zero);
            var overlay = owner.AddComponent<Overlay>(); overlay.Build(root);
            var reveal = TableReveal.Create(root, camera, Vector3.zero); overlay.DeckRevealReady = reveal.IsReadyFor;
            var view = Hand(5); view.MyTurn = false; view.Phase = Phase.Busy;
            view.Scene = new LiarsDen.Core.Scene { Id = 91, Kind = SceneKind.DeckReveal, Accused = 1, Caller = 0,
                Table = Card.King, Cards = new List<Card> { Card.Ace, Card.King, Card.Joker, Card.Queen, Card.Ace },
                Truth = new List<bool> { false, true, true, false, false } };
            overlay.Render(view); reveal.Apply(view);
            Assert.That(reveal.CardCount, Is.EqualTo(5));
            var cards = reveal.GetComponentsInChildren<CardWidget>();
            var footer = root.Find("Overlay/Deck Verdict/Footer").GetComponent<Text>();
            foreach (var card in cards) Hidden(card);
            yield return Until(() => !Part<Image>(cards[3], "Back").enabled,
                () => Assert.That(footer.gameObject.activeSelf, Is.False));
            Assert.That(Part<Image>(cards[4], "Back").enabled, Is.True, "The fifth reveal keeps its stagger.");
            int starts = reveal.RevealStarts; float age = reveal.Age;
            view.Version++; reveal.Apply(view); overlay.Render(view);
            Assert.That(reveal.RevealStarts, Is.EqualTo(starts)); Assert.That(reveal.Age, Is.EqualTo(age));
            yield return Until(() => reveal.VerdictReady,
                () => Assert.That(footer.gameObject.activeSelf, Is.False));
            Assert.That(reveal.Age, Is.GreaterThanOrEqualTo(1.25f));
            for (int i = 0; i < 5; i++)
            {
                Assert.That(Part<Image>(cards[i], "Back").enabled, Is.False);
                Assert.That(Part<Image>(cards[i], "Classic Face").sprite, Is.SameAs(CardArtwork.Face(view.Scene.Cards[i])));
                Assert.That(cards[i].transform.Find("Body").localScale.x, Is.GreaterThanOrEqualTo(.985f));
            }
            yield return Until(() => footer.gameObject.activeSelf);
            view.Scene.Id++; reveal.Apply(view);
            yield return Until(() => reveal.Age >= .4f);
            reveal.Clear(); overlay.Hide();
            yield return For(.7f, () => {
                foreach (var card in cards) { Hidden(card); Assert.That(card.gameObject.activeSelf, Is.False); }
                Assert.That(footer.gameObject.activeSelf, Is.False);
            });
            view.Scene.Id++;
            view.Scene.Cards = new List<Card> { Card.King };
            view.Scene.Truth = new List<bool> { true };
            view.Players[1].Cards = 0;
            reveal.Apply(view); overlay.Render(view);
            yield return Until(() => reveal.VerdictReady,
                () => Assert.That(footer.gameObject.activeSelf, Is.False, "Even a round winner waits for its honest face."));
            yield return Until(() => footer.gameObject.activeSelf);
            Assert.That(footer.text, Does.Contain("Player 1</b> wins the round."));
            Assert.That(footer.text, Does.Contain("Player 0</b> called it wrong"));
        }

        static GameView Hand(int limit) => new GameView {
            Mode = GameMode.Deck, Me = 0, Turn = 0, Phase = Phase.Turn, MyTurn = true, Version = 1,
            Hand = new List<Card> { Card.King, Card.Queen, Card.Ace, Card.Joker, Card.King },
            Deck = new DeckView { Table = Card.King, MaxPlayCards = limit }, Fx = new FxEvent { Kind = FxKind.Deal, N = 1 },
            Players = Enumerable.Range(0, 4).Select(i => new PlayerView { Pid = i, Name = "Player " + i, Alive = true, Cards = 5, Human = true }).ToArray()
        };
        void Click(GameObject target) => ExecuteEvents.Execute(target,
            new PointerEventData(events) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        static T Part<T>(CardWidget card, string name) where T : Component => card.transform.Find("Body/" + name).GetComponent<T>();
        static void Hidden(CardWidget card)
        {
            Assert.That(Part<Image>(card, "Back").enabled, Is.True);
            Assert.That(Part<Image>(card, "Classic Face").enabled, Is.False);
            Assert.That(Part<Image>(card, "Cast Portrait").enabled, Is.False);
            foreach (string name in new[] { "Rank", "Opposite Rank", "Big", "Word" }) Assert.That(Part<Text>(card, name).enabled, Is.False);
            Assert.That(card.transform.Find("Body/Readable Index").gameObject.activeSelf, Is.False);
        }
        static void OnlyBacks(GameObject parent)
        { foreach (var sprite in parent.GetComponentsInChildren<SpriteRenderer>()) Assert.That(sprite.sprite, Is.SameAs(CardArtwork.Back)); }
        static IEnumerator Until(Func<bool> done, Action observe = null)
        {
            double end = Time.realtimeSinceStartupAsDouble + 30; float time = 0;
            while (!done()) { Assert.That(time, Is.LessThan(5)); Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(end));
                observe?.Invoke(); yield return null; time += Mathf.Min(Time.unscaledDeltaTime, .05f); }
        }
        static IEnumerator For(float seconds, Action observe)
        {
            float time = 0; double end = Time.realtimeSinceStartupAsDouble + 30;
            while (time < seconds) { Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(end)); observe();
                yield return null; time += Mathf.Min(Time.unscaledDeltaTime, .05f); }
        }
    }
}
