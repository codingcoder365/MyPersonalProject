using System;
using System.Collections;
using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>Animation safety and input regressions using isolated UI, without scene/network startup.</summary>
    public sealed class CardAnimationPlayModeTests
    {
        GameObject canvasObject;
        RectTransform canvasRoot;
        GraphicRaycaster raycaster;
        EventSystem events;
        CardStyle originalStyle;
        readonly List<RaycastResult> hits = new List<RaycastResult>();

        [UnitySetUp]
        public IEnumerator CreateCanvas()
        {
            originalStyle = CardArtwork.CurrentStyle;
            CardArtwork.SetStyle(CardStyle.Classic);
            canvasObject = new GameObject("Card animation test canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvasRoot = (RectTransform)canvasObject.transform;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            raycaster = canvasObject.GetComponent<GraphicRaycaster>();
            events = EventSystem.current;
            if (!events)
            {
                var go = new GameObject("Card animation test events", typeof(EventSystem));
                go.transform.SetParent(canvasRoot, false);
                events = go.GetComponent<EventSystem>();
            }
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator RemoveCanvas()
        {
            CardArtwork.SetStyle(originalStyle);
            if (canvasObject) UnityEngine.Object.Destroy(canvasObject);
            hits.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ShowBackCancelsPendingReveal_ImmediatelyAndAcrossFrames()
        {
            var card = CardWidget.Create(canvasRoot, 108);
            card.ShowFace(Card.King);
            yield return Until(() => FaceIs(card, "K"), "initial king should finish revealing");

            card.ShowFace(Card.Queen);
            yield return null; // Allow the closing half to begin, without reaching the face-change midpoint.
            card.ShowBack();
            AssertHidden(card);
            yield return ObserveFor(0.55f, () => AssertHidden(card));

            // A reveal queued behind a staggered deal must also be cancellable.
            card.Deal(0.12f, -5);
            card.ShowFace(Card.Ace);
            yield return null;
            card.ShowBack();
            AssertHidden(card);
            yield return ObserveFor(0.75f, () => AssertHidden(card));
        }

        [UnityTest]
        public IEnumerator RapidReplacementOnlyRevealsLatestFace_AtTheFlipMidpoint()
        {
            var card = CardWidget.Create(canvasRoot, 108);
            card.ShowFace(Card.King);
            yield return Until(() => FaceIs(card, "K") && Body(card).localScale.x > 0.99f, "king flip should settle");

            card.ShowFace(Card.Queen);
            Assert.That(Part<Text>(card, "Rank").text, Is.EqualTo("K"), "Requesting a face must not install it before the flip.");
            yield return null;
            card.ShowFace(Card.Ace);
            yield return null;
            Assert.That(Part<Text>(card, "Rank").text, Is.EqualTo("K"), "The old face remains during the new closing half.");

            yield return Until(() => FaceIs(card, "A"), "latest replacement should reveal", () =>
                Assert.That(Part<Text>(card, "Rank").text, Is.Not.EqualTo("Q"), "The obsolete queued queen must never flash."));
            yield return ObserveFor(0.35f, () =>
            {
                Assert.That(FaceIs(card, "A"), Is.True, "No stale animation may restore an earlier face.");
                Assert.That(Part<Text>(card, "Opposite Rank").text, Is.EqualTo("A"));
            });
        }

        [UnityTest]
        public IEnumerator StaggeredDealEventuallyAcceptsPointerInput_WithoutBypassingDimState()
        {
            var card = CardWidget.Create(canvasRoot, 108);
            int clicked = 0;
            card.SetClick(() => clicked++);
            card.Deal(0.14f, -6);
            card.ShowFace(Card.Queen);
            var opacity = Body(card).GetComponent<CanvasGroup>();
            Assert.That(opacity.alpha, Is.Zero);
            Assert.That(opacity.blocksRaycasts, Is.False);
            Assert.That(CanRaycast(card), Is.False, "An invisible delayed card should not intercept taps.");

            yield return Until(() => opacity.alpha > 0.99f && opacity.blocksRaycasts && FaceIs(card, "Q")
                && Body(card).localScale.x > 0.99f, "a dealt card must become visible and usable");
            Assert.That(CanRaycast(card), Is.True, "The card face must rejoin UGUI raycasting after arriving.");
            Click(card.gameObject);
            Assert.That(clicked, Is.EqualTo(1));

            card.SetDim(true);
            Click(card.gameObject);
            Assert.That(clicked, Is.EqualTo(1), "Animations must not let a dimmed card bypass Selectable.interactable.");
            card.SetDim(false);
            Click(card.gameObject);
            Assert.That(clicked, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator ControlsRefreshPreservesSelectionAndActiveCards_AndDoesNotExposeHiddenActions()
        {
            var controls = canvasObject.AddComponent<Controls>();
            controls.Build(canvasRoot);
            controls.SetVisible(true);
            GameAction sent = null;
            int sends = 0;
            var selectedCounts = new List<int>();
            controls.SelectionChanged = count => selectedCounts.Add(count);
            controls.Send = action => { sent = action; sends++; };
            var view = MakeDeckView();
            controls.Render(view);
            var hand = canvasRoot.Find("Controls/Hand");
            var first = hand.GetChild(0).GetComponent<CardWidget>();
            var last = hand.GetChild(4).GetComponent<CardWidget>();
            yield return Until(() => Body(last).GetComponent<CanvasGroup>().alpha > 0.99f && FaceIs(last, "K"), "the full cascade should arrive");
            var lifecycle = first.gameObject.AddComponent<CardAnimationActivationProbe>();

            Click(first.gameObject);
            yield return Until(() => Body(first).anchoredPosition.y > 20, "selection should lift the chosen card");
            var play = canvasRoot.Find("Controls/Button 0").GetComponent<Button>();
            Assert.That(play.interactable, Is.True);
            Assert.That(Part<Image>(first, "Ring").color, Is.EqualTo(PlaceholderArt.Brass));
            float previousLift = Body(first).anchoredPosition.y;

            // New snapshots and ordinary repaints have the same deal event, not a new hand.
            for (int i = 0; i < 3; i++)
            {
                var refresh = MakeDeckView();
                refresh.Version = i + 2;
                controls.Render(refresh);
                yield return null;
            }
            Assert.That(lifecycle.DisableCount, Is.Zero, "Refreshing a hand must not deactivate/re-enable its cards.");
            Assert.That(hand.GetComponentsInChildren<CardWidget>().Length, Is.EqualTo(5));
            Assert.That(Body(first).anchoredPosition.y, Is.GreaterThanOrEqualTo(previousLift - 2));
            Assert.That(Part<Image>(first, "Ring").color, Is.EqualTo(PlaceholderArt.Brass));
            Assert.That(play.interactable, Is.True, "Selection must survive an ordinary same-hand snapshot.");
            Assert.That(selectedCounts, Is.EqualTo(new[] { 1 }), "Ordinary repaints must not repeat the selection callback.");
            Assert.That(canvasRoot.Find("Controls/Button 2").gameObject.activeSelf, Is.False);
            Assert.That(canvasRoot.Find("Controls/Chip 0").gameObject.activeSelf, Is.False);
            Assert.That(canvasRoot.Find("Controls/Chip 1").gameObject.activeSelf, Is.False);

            Click(play.gameObject);
            Assert.That(sends, Is.EqualTo(1));
            Assert.That(sent.Type, Is.EqualTo(ActionType.Play));
            Assert.That(sent.Indices, Is.EqualTo(new[] { 0 }), "The selected card index must still reach the existing action API.");
            Assert.That(selectedCounts, Is.EqualTo(new[] { 1, 0 }), "Playing clears the public selection count once.");

            var waiting = MakeDeckView();
            waiting.MyTurn = false;
            waiting.Turn = 1;
            controls.Render(waiting);
            Click(play.gameObject);
            Click(canvasRoot.Find("Controls/Button 2").gameObject);
            Assert.That(sends, Is.EqualTo(1), "Waiting or hidden buttons must not dispatch actions through pointer input.");
            Assert.That(selectedCounts, Is.EqualTo(new[] { 1, 0 }), "An already-empty hand selection must not emit duplicate clears.");
            controls.Render(MakeDeckView());
            Click(first.gameObject);
            controls.SetVisible(false);
            controls.SetVisible(false);
            Assert.That(selectedCounts, Is.EqualTo(new[] { 1, 0, 1, 0 }), "Hiding the hand clears its selected count exactly once.");
        }

        [UnityTest]
        public IEnumerator HeldCardSelectionLiftsOnlyBacks_AndResetsOnTurnChange()
        {
            var actorRoot = new GameObject("Held card actor");
            actorRoot.transform.SetParent(canvasRoot, false);
            var actor = CharacterView.Create(actorRoot.transform, Vector3.zero);
            actor.Setup("🦝");
            var go = new GameObject("Held card animation test");
            go.transform.SetParent(canvasRoot, false);
            var table = go.AddComponent<TableCards>();
            table.Init(new[] { Vector3.zero, Vector3.left, Vector3.forward, Vector3.right }, Vector3.zero,
                new[] { actor, null, null, null });
            var view = MakeDeckView();
            table.Render(view);
            yield return ObserveFor(1.1f, () => AssertOnlyBacks(go));
            var fan = new List<SpriteRenderer>();
            foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>()) if (sr.name == "Seat 0 card") fan.Add(sr);
            Assert.That(fan.Count, Is.EqualTo(5));
            float before = fan[4].transform.position.y - actor.HandPosition.y;
            table.SetSelectedCount(0, 2);
            yield return null;
            Assert.That(fan[4].transform.position.y - actor.HandPosition.y, Is.LessThan(before + .10f), "Selection eases upward instead of snapping.");
            yield return ObserveFor(.65f, () => AssertOnlyBacks(go));
            Assert.That(fan[4].transform.position.y - actor.HandPosition.y, Is.GreaterThan(before + .12f));
            Assert.That(fan[0].transform.position.y - actor.HandPosition.y, Is.LessThan(.02f), "Unselected backs stay down.");
            Assert.That(table.SelectedCount(0), Is.EqualTo(2));
            view.Turn = 1; view.MyTurn = false;
            table.Render(view);
            yield return ObserveFor(.65f, () => AssertOnlyBacks(go));
            Assert.That(table.SelectedCount(0), Is.Zero);
            Assert.That(fan[4].transform.position.y - actor.HandPosition.y, Is.LessThan(before + .025f));
            table.SetSelectedCount(0, 2); table.Clear();
            Assert.That(table.SelectedCount(0), Is.Zero);
            Assert.That(go.GetComponentsInChildren<SpriteRenderer>().Length, Is.Zero);
        }

        [UnityTest]
        public IEnumerator PhysicalThrowsRemainBacks_LandReuseSprites_AndClearCancelsFlights()
        {
            var go = new GameObject("Physical card animation test");
            go.transform.SetParent(canvasRoot, false);
            var table = go.AddComponent<TableCards>();
            table.Init(new[] { new Vector3(0,0,-1), new Vector3(-1,0,0), new Vector3(0,0,1), new Vector3(1,0,0) }, Vector3.zero);
            table.Render(MakeDeckView());
            yield return Until(() => AllVisibleBacksSettled(go), "physical hand cards should finish dealing");

            var played = MakeDeckView();
            played.Fx = new FxEvent { Kind = FxKind.Card, N = 2 };
            played.Deck.Pile = 2;
            played.Deck.Last = new LastPlayView { Pid = 0, N = 2 };
            played.Players[0].Cards = 3;
            table.Render(played);
            Assert.That(CountActiveNamed(go, "Flying card"), Is.EqualTo(2));
            yield return Until(() => CountActiveNamed(go, "Flying card") == 0, "thrown cards should reach the pile", () => AssertOnlyBacks(go));
            Assert.That(CountActiveNamed(go, "Pile card"), Is.EqualTo(2));
            var originalFlyers = new HashSet<SpriteRenderer>();
            foreach (var sprite in go.GetComponentsInChildren<SpriteRenderer>(true))
                if (sprite.name == "Flying card") originalFlyers.Add(sprite);

            played.Deck.Pile = 3;
            played.Deck.Last.N = 1;
            played.Players[0].Cards = 2;
            table.Render(played);
            Assert.That(CountActiveNamed(go, "Flying card"), Is.EqualTo(1));
            foreach (var sprite in go.GetComponentsInChildren<SpriteRenderer>())
                if (sprite.name == "Flying card") Assert.That(originalFlyers.Contains(sprite), Is.True, "Finished flyers should be reused.");
            table.Clear();
            Assert.That(go.GetComponentsInChildren<SpriteRenderer>().Length, Is.Zero);
            yield return ObserveFor(0.7f, () => Assert.That(go.GetComponentsInChildren<SpriteRenderer>().Length, Is.Zero,
                "Cleared flights must not resurrect cards into the next screen or round."));
        }

        static GameView MakeDeckView() => new GameView
        {
            Mode = GameMode.Deck, Phase = Phase.Turn, Me = 0, Turn = 0, MyTurn = true, Version = 1,
            Hand = new List<Card> { Card.King, Card.Queen, Card.Ace, Card.Joker, Card.King },
            Deck = new DeckView { Table = Card.King, Pile = 0 },
            Fx = new FxEvent { Kind = FxKind.Deal, N = 1 },
            Players = new[]
            {
                new PlayerView { Pid = 0, Name = "You", Alive = true, Human = true, Cards = 5 },
                new PlayerView { Pid = 1, Name = "One", Alive = true, Cards = 5 },
                new PlayerView { Pid = 2, Name = "Two", Alive = true, Cards = 5 },
                new PlayerView { Pid = 3, Name = "Three", Alive = true, Cards = 5 },
            }
        };

        void Click(GameObject target)
            => ExecuteEvents.Execute(target, new PointerEventData(events) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);

        bool CanRaycast(CardWidget card)
        {
            Canvas.ForceUpdateCanvases();
            hits.Clear();
            var body = Body(card);
            var pointer = new PointerEventData(events) { position = RectTransformUtility.WorldToScreenPoint(null, body.TransformPoint(body.rect.center)) };
            raycaster.Raycast(pointer, hits);
            foreach (var hit in hits) if (hit.gameObject.transform.IsChildOf(card.transform)) return true;
            return false;
        }

        static RectTransform Body(CardWidget card) => (RectTransform)card.transform.Find("Body");
        static T Part<T>(CardWidget card, string name) where T : Component => card.transform.Find("Body/" + name).GetComponent<T>();
        static bool FaceIs(CardWidget card, string rank)
        {
            if (Part<Image>(card, "Back").enabled) return false;
            var classic = Part<Image>(card, "Classic Face");
            if (classic.enabled && classic.sprite) return classic.sprite.name.EndsWith("/" + rank + "S");
            return Part<Text>(card, "Rank").enabled && Part<Text>(card, "Rank").text == rank;
        }
        static void AssertHidden(CardWidget card)
        {
            Assert.That(Part<Image>(card, "Back").enabled, Is.True);
            foreach (string name in new[] { "Rank", "Opposite Rank", "Big", "Word" }) Assert.That(Part<Text>(card, name).enabled, Is.False);
            Assert.That(Part<CardFaceGraphic>(card, "Portrait").enabled, Is.False);
            Assert.That(Part<Image>(card, "Classic Face").enabled, Is.False);
            Assert.That(Part<Image>(card, "Cast Portrait").enabled, Is.False);
        }
        static void AssertOnlyBacks(GameObject root)
        {
            foreach (var sprite in root.GetComponentsInChildren<SpriteRenderer>())
                Assert.That(sprite.sprite, Is.SameAs(CardArtwork.Back), "Physical cards never receive a private face sprite.");
        }
        static bool AllVisibleBacksSettled(GameObject root)
        {
            var sprites = root.GetComponentsInChildren<SpriteRenderer>();
            if (sprites.Length != 20) return false;
            foreach (var sprite in sprites) if (sprite.color.a < 0.99f || sprite.transform.position.y > 0.02f) return false;
            return true;
        }
        static int CountActiveNamed(GameObject root, string name)
        {
            int count = 0;
            foreach (var sprite in root.GetComponentsInChildren<SpriteRenderer>()) if (sprite.name == name) count++;
            return count;
        }
        static IEnumerator Until(Func<bool> condition, string reason, Action everyFrame = null)
        {
            // Presentation caps an individual update at 50 ms. An editor/import hitch must not
            // consume the entire timeout while the animation itself has advanced only one step.
            float deadline = Time.realtimeSinceStartup + 30;
            float animationTime = 0;
            while (!condition())
            {
                everyFrame?.Invoke();
                Assert.That(animationTime, Is.LessThan(5), reason);
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), reason);
                yield return null;
                animationTime += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            }
            everyFrame?.Invoke();
        }
        static IEnumerator ObserveFor(float seconds, Action everyFrame)
        {
            float deadline = Time.realtimeSinceStartup + 30;
            float animationTime = 0;
            int frames = 0;
            while (frames < 12 || animationTime < seconds)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "Animation observation should not stall.");
                everyFrame();
                frames++;
                yield return null;
                animationTime += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            }
            everyFrame();
        }
    }

    public sealed class CardAnimationActivationProbe : MonoBehaviour
    {
        public int DisableCount { get; private set; }
        void OnDisable() => DisableCount++;
    }
}
