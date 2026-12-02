using System;
using System.Collections;
using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class TableRevealPlayModeTests
    {
        GameObject canvas, cameraObject;
        TableReveal reveal;
        Overlay overlay;
        CardStyle originalCards;
        PunishmentStyle originalPunishment;

        [UnitySetUp]
        public IEnumerator Create()
        {
            originalCards = CardArtwork.CurrentStyle; originalPunishment = PunishmentSettings.Style;
            CardArtwork.SetStyle(CardStyle.Classic); PunishmentSettings.SetStyle(PunishmentStyle.Moonshine);
            canvas = new GameObject("Table reveal test", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            cameraObject = new GameObject("Table reveal camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>(); camera.enabled = false;
            camera.transform.position = new Vector3(0, 3, -6); camera.transform.LookAt(Vector3.zero);
            var root = (RectTransform)canvas.transform;
            overlay = canvas.AddComponent<Overlay>(); overlay.Build(root);
            reveal = TableReveal.Create(root, camera, Vector3.zero);
            overlay.DeckRevealReady = reveal.IsReadyFor;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Remove()
        {
            CardArtwork.SetStyle(originalCards); PunishmentSettings.SetStyle(originalPunishment);
            if (canvas) UnityEngine.Object.Destroy(canvas);
            if (cameraObject) UnityEngine.Object.Destroy(cameraObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PublicCardsFlipInOrder_BeforeCompactVerdict_WithoutExposingPrivateHand()
        {
            var view = View(41, Card.King, Card.Queen, Card.Joker);
            view.Hand = new List<Card> { Card.Ace }; // Deliberately different: the fan must use Scene.Cards only.
            view.Players[0].Name = "<b>Lou</b>";
            Apply(view);
            Assert.That(reveal.CardCount, Is.EqualTo(3));
            Assert.That(reveal.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(Panel().activeSelf, Is.False, "The old central modal must not obscure the cast.");
            for (int i = 0; i < 3; i++) AssertHidden(CardAt(i));
            Assert.That(Title().text, Does.EndWith(" calls <color=#e0342b>Liar!</color>"), "Before the flip only the public call is named.");
            yield return Until(() => reveal.Age >= .43f, () => {
                for (int i = 0; i < 3; i++) AssertHidden(CardAt(i));
                Assert.That(Footer().gameObject.activeSelf, Is.False);
            });
            yield return Until(() => !Back(0).enabled);
            Assert.That(Back(1).enabled, Is.True, "The second flip is staggered behind the first.");
            Assert.That(Back(2).enabled, Is.True);
            Assert.That(Face(0).sprite, Is.SameAs(CardArtwork.Face(Card.King)));
            yield return Until(() => !Back(1).enabled);
            Assert.That(Back(2).enabled, Is.True);
            Assert.That(Face(1).sprite, Is.SameAs(CardArtwork.Face(Card.Queen)));
            yield return Until(() => reveal.VerdictReady, () => Assert.That(Footer().gameObject.activeSelf, Is.False));
            Assert.That(reveal.Age, Is.GreaterThanOrEqualTo(1.05f));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(Back(i).enabled, Is.False);
                Assert.That(Face(i).sprite, Is.SameAs(CardArtwork.Face(view.Scene.Cards[i])));
                Assert.That(Body(i).localScale.x, Is.GreaterThanOrEqualTo(.985f), "The verdict waits for the whole final face.");
            }
            yield return Until(() => Footer().gameObject.activeSelf);
            Assert.That(Title().text, Is.EqualTo("Lied."));
            Assert.That(Footer().text, Is.EqualTo("<b>" + Ui.Esc(view.Players[0].Name) + "</b> must drink a shot."));
            Assert.That(Panel().activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator KeepalivesAndCardPackChangesDoNotReplay_CancelAndReplacementNeverRevealObsoleteFaces()
        {
            var view = View(42, Card.Queen);
            Apply(view);
            yield return Until(() => reveal.Age >= .38f);
            int starts = reveal.RevealStarts;
            float age = reveal.Age;
            view.Version++;
            Apply(view);
            Assert.That(reveal.RevealStarts, Is.EqualTo(starts));
            Assert.That(reveal.Age, Is.EqualTo(age), "An identical public keepalive cannot restart a closing flip.");
            var replacement = View(43, Card.Ace);
            Apply(replacement);
            AssertHidden(CardAt(0));
            yield return Until(() => reveal.VerdictReady, () => {
                if (!Back(0).enabled) Assert.That(Face(0).sprite, Is.SameAs(CardArtwork.Face(Card.Ace)), "The superseded queen must never appear.");
            });
            starts = reveal.RevealStarts;
            CardArtwork.SetStyle(CardStyle.House);
            yield return null;
            Apply(replacement);
            Assert.That(reveal.RevealStarts, Is.EqualTo(starts));
            Assert.That(reveal.VerdictReady, Is.True);
            Assert.That(Back(0).enabled, Is.False, "A pack change refreshes an already-public face, without replaying the flip.");
            CardArtwork.SetStyle(CardStyle.Classic);
            yield return null;
            Assert.That(Face(0).sprite, Is.SameAs(CardArtwork.Face(Card.Ace)));

            Apply(View(44, Card.King, Card.Joker));
            yield return Until(() => reveal.Age >= .38f);
            reveal.Clear(); overlay.Hide();
            yield return ObserveFor(.9f, () => {
                Assert.That(reveal.Showing, Is.False);
                Assert.That(reveal.IsReadyFor(44), Is.False);
                for (int i = 0; i < 3; i++) { AssertHidden(CardAt(i)); Assert.That(CardAt(i).gameObject.activeSelf, Is.False); }
                Assert.That(canvas.transform.Find("Overlay/Deck Verdict").gameObject.activeSelf, Is.False);
                Assert.That(Footer().gameObject.activeSelf, Is.False);
            });
        }

        [UnityTest]
        public IEnumerator NonRevealAndMalformedSnapshotsClearFan_TruthAccusesCallerOnlyAfterItsActualFlip()
        {
            var view = View(45, Card.King);
            view.Scene.Truth[0] = true;
            view.Scene.Lied = true; // Presentation follows the published per-card truth, never a hand or RNG.
            Apply(view);
            yield return Until(() => Footer().gameObject.activeSelf);
            Assert.That(Title().text, Is.EqualTo("Truth."));
            Assert.That(Footer().text, Does.Contain("Vex</b> called it wrong and must drink a shot."));
            view.Scene = new LiarsDen.Core.Scene { Id = 46, Kind = SceneKind.Pull, Stage = PullStage.Spin,
                Pid = 1, Why = "called it wrong", Odds = "1 in 6", Dead = true, Jam = true };
            Apply(view);
            Assert.That(reveal.Showing, Is.False);
            Assert.That(canvas.transform.Find("Overlay/Deck Verdict").gameObject.activeSelf, Is.False);
            for (int i = 0; i < 3; i++) AssertHidden(CardAt(i));
            Assert.That(canvas.transform.Find("Overlay/Revolver Banner/Result").GetComponent<Text>().text, Is.EqualTo("Preparing the drink…"));

            var invalid = View(47, Card.King, Card.King, Card.King, Card.King);
            reveal.Apply(invalid); Assert.That(reveal.Showing, Is.False, "A standard room still rejects more than three played cards.");
            invalid = View(48, Card.Ace); invalid.Scene.Truth.Clear();
            reveal.Apply(invalid); Assert.That(reveal.Showing, Is.False);
            invalid = View(49, Card.Queen); invalid.Mode = GameMode.Poker;
            reveal.Apply(invalid); Assert.That(reveal.Showing, Is.False);
            reveal.Apply(null); Assert.That(reveal.CardCount, Is.Zero);
            Assert.That(reveal.GetComponentsInChildren<CardWidget>(true).Length, Is.EqualTo(5), "Both room limits reuse the same bounded pool.");
        }

        void Apply(GameView view) { overlay.Render(view); reveal.Apply(view); }
        CardWidget CardAt(int i) => reveal.transform.Find("Card " + i).GetComponent<CardWidget>();
        RectTransform Body(int i) => (RectTransform)CardAt(i).transform.Find("Body");
        Image Back(int i) => Body(i).Find("Back").GetComponent<Image>();
        Image Face(int i) => Body(i).Find("Classic Face").GetComponent<Image>();
        Text Title() => canvas.transform.Find("Overlay/Deck Verdict/Title").GetComponent<Text>();
        Text Footer() => canvas.transform.Find("Overlay/Deck Verdict/Footer").GetComponent<Text>();
        GameObject Panel() => canvas.transform.Find("Overlay/Panel").gameObject;

        static void AssertHidden(CardWidget card)
        {
            var body = card.transform.Find("Body");
            Assert.That(body.Find("Back").GetComponent<Image>().enabled, Is.True);
            foreach (string name in new[] { "Classic Face", "Cast Portrait" }) Assert.That(body.Find(name).GetComponent<Image>().enabled, Is.False);
            foreach (string name in new[] { "Rank", "Opposite Rank", "Big", "Word" }) Assert.That(body.Find(name).GetComponent<Text>().enabled, Is.False);
            Assert.That(body.Find("Portrait").GetComponent<CardFaceGraphic>().enabled, Is.False);
            Assert.That(body.Find("Readable Index").gameObject.activeSelf, Is.False);
        }
        static GameView View(int id, params Card[] cards) => new GameView {
            Mode = GameMode.Deck, Me = -1, Version = 100 + id, Phase = Phase.Busy,
            Players = new[] { new PlayerView { Pid = 0, Name = "Lou", Alive = true }, new PlayerView { Pid = 1, Name = "Vex", Alive = true } },
            Scene = new LiarsDen.Core.Scene { Id = id, Kind = SceneKind.DeckReveal, Accused = 0, Caller = 1,
                Table = Card.King, Cards = new List<Card>(cards), Truth = new List<bool>(new bool[cards.Length]) }
        };
        static IEnumerator Until(Func<bool> condition, Action observe = null)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 25;
            float animated = 0;
            while (!condition())
            {
                Assert.That(animated, Is.LessThan(4), "Presentation must finish within its bounded animation clock.");
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline));
                observe?.Invoke(); yield return null;
                animated += Mathf.Min(Time.unscaledDeltaTime, .05f);
            }
        }
        static IEnumerator ObserveFor(float seconds, Action observe)
        {
            float animated = 0;
            double deadline = Time.realtimeSinceStartupAsDouble + 25;
            while (animated < seconds)
            {
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline));
                observe(); yield return null; animated += Mathf.Min(Time.unscaledDeltaTime, .05f);
            }
            observe();
        }
    }
}
