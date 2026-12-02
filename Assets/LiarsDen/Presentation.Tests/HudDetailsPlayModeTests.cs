using System.Collections;
using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class HudDetailsPlayModeTests
    {
        GameObject canvas;
        RectTransform root;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            canvas = new GameObject("Player detail test", typeof(RectTransform), typeof(Canvas));
            root = (RectTransform)canvas.transform;
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (canvas) Object.Destroy(canvas);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DetailsSupportHoverKeyboardAndTap_AndCloseWhenUnavailable()
        {
            var a = PlayerPlateDetails.Attach(Ui.Panel(root, "Name A", Color.clear).rectTransform);
            var b = PlayerPlateDetails.Attach(Ui.Panel(root, "Name B", Color.clear).rectTransform);
            a.SetContent("1 in 6 risk\n0 survived · 3 cards");
            b.SetContent("1 in 3 risk");
            a.OnPointerEnter(null);
            double deadline = Time.realtimeSinceStartupAsDouble + 3;
            while (!a.IsOpen && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(a.IsOpen, Is.True);
            a.OnPointerExit(null);
            Assert.That(a.IsOpen, Is.False);
            a.OnSelect(null);
            Assert.That(a.IsOpen, Is.True, "Keyboard selection reveals the same public details.");
            b.GetComponent<Button>().onClick.Invoke();
            Assert.That(b.IsOpen, Is.True, "Tap/submit pins details without issuing a game action.");
            Assert.That(a.IsOpen, Is.False, "Only one detail is open at a time.");
            b.GetComponent<Button>().onClick.Invoke();
            Assert.That(b.IsOpen, Is.False, "A second tap dismisses.");
            a.OnSelect(null);
            a.OnCancel(null);
            Assert.That(a.IsOpen, Is.False);
            a.SetAvailable(false);
            a.OnSelect(null);
            a.GetComponent<Button>().onClick.Invoke();
            Assert.That(a.IsOpen, Is.False);
            Assert.That(a.GetComponent<Image>().raycastTarget, Is.False);
            a.SetAvailable(true);
            a.OnSelect(null);
            a.gameObject.SetActive(false);
            Assert.That(a.IsOpen, Is.False, "Menu/parent deactivation must clear an open disclosure.");
            Assert.That(b.transform.Find("Player details").GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(b.transform.Find("Player details/Public details").GetComponent<Text>().supportRichText, Is.False);
        }

        [UnityTest]
        public IEnumerator EmptyPileStaysHidden_AllSeatRisksRemainVisible_AndDetailsStayAccessible()
        {
            var chars = new CharacterView[4];
            for (int i = 0; i < chars.Length; i++)
            {
                var actor = new GameObject("HUD seat " + i);
                actor.transform.SetParent(root, false);
                chars[i] = actor.AddComponent<CharacterView>();
                chars[i].enabled = false;
            }
            var hud = canvas.AddComponent<Hud>();
            hud.Build(root, chars, null, Vector3.zero);
            // This test exercises screen-space state, not camera/3D prop positioning.
            foreach (var anchor in canvas.GetComponentsInChildren<WorldAnchor>()) anchor.enabled = false;
            var view = new GameView { Mode = GameMode.Deck, Me = 0, Turn = 0, Phase = Phase.Turn,
                Deck = new DeckView { Table = Card.King, Pile = 0 }, Players = new PlayerView[4] };
            for (int i = 0; i < 4; i++) view.Players[i] = new PlayerView { Pid = i, Name = "Seat " + i, Alive = true, Cards = 3 };
            view.Players[2].Shots = 4;
            hud.Render(view);
            var layer = root.Find("HUD/World Layer/Table Layer");
            Assert.That(layer.Find("Table Readout/Cards/Pile").gameObject.activeSelf, Is.False);
            Assert.That(layer.Find("Plate 0/Risk/Text").GetComponent<Text>().text, Is.EqualTo("1 in 6"));
            Assert.That(layer.Find("Plate 1/Risk/Text").GetComponent<Text>().text, Is.EqualTo("1 in 6"));
            Assert.That(layer.Find("Plate 2/Risk/Text").GetComponent<Text>().text, Is.EqualTo("1 in 2"));
            var detail = layer.Find("Plate 1").GetComponent<PlayerPlateDetails>();
            Assert.That(detail.Details, Does.Contain("1 in 6 risk"));
            var anchorGroup = detail.GetComponent<CanvasGroup>();
            anchorGroup.alpha = 0;
            Assert.That(detail.IsRaycastLocationValid(Vector2.zero, null), Is.False,
                "An offscreen world anchor cannot leave an invisible click-blocking plate behind.");
            anchorGroup.alpha = 1;
            detail.OnSelect(null);
            hud.SetFocus(true);
            Assert.That(detail.IsOpen, Is.False);
            Assert.That(detail.Available, Is.False);
            Assert.That(layer.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            hud.SetFocus(false);
            view.Deck.Pile = 3;
            hud.Render(view);
            Assert.That(layer.Find("Table Readout/Cards/Pile").gameObject.activeSelf, Is.True);
            Assert.That(layer.Find("Table Readout/Cards/Pile").GetComponent<Text>().text, Is.EqualTo("3 in pile"));
            Assert.That(layer.Find("Table Readout").GetComponent<CanvasGroup>().blocksRaycasts, Is.False,
                "Readout cards must remain transparent to table interaction raycasts.");
            view.Mode = GameMode.Poker;
            view.Poker = new PokerView { Stage = 0, Board = new List<Card>(), AllIn = -1, Pot = 3 };
            view.Players[1].Bet = 3; view.Players[1].Folded = true;
            hud.Render(view);
            Assert.That(layer.Find("Plate 1/Risk/Text").GetComponent<Text>().text, Is.EqualTo("FOLDED · 3 in 8"));
            Assert.That(detail.Details, Does.StartWith("3 of 8 ").And.Contain("37.5% risk · FOLDED"));
            detail.OnSelect(null);
            hud.SetVisible(false);
            Assert.That(detail.IsOpen, Is.False);
            Assert.That(detail.Available, Is.False);
            yield return null;
        }
    }
}
