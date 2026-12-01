using System.Collections;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    public sealed class HudReadabilityPolishTests
    {
        [UnityTest]
        public IEnumerator RevealOwnsTheReadoutSpaceWhileSeatRiskAndSteadyDetailsRemainReadable()
        {
            var owner = new GameObject("HUD readability test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var root = (RectTransform)owner.transform;
                var actors = new CharacterView[4];
                for (int i = 0; i < actors.Length; i++)
                {
                    var actor = new GameObject("Actor"); actor.transform.SetParent(root, false);
                    actors[i] = actor.AddComponent<CharacterView>(); actors[i].enabled = false;
                }
                var hud = owner.AddComponent<Hud>(); hud.Build(root, actors, null, Vector3.zero);
                foreach (var anchor in owner.GetComponentsInChildren<WorldAnchor>()) anchor.enabled = false;
                var view = new GameView { Me = -1, Mode = GameMode.Deck, Phase = Phase.Turn, Turn = 0,
                    Players = new PlayerView[4], Deck = new DeckView { Table = Card.Ace, Pile = 3 } };
                for (int i = 0; i < 4; i++) view.Players[i] = new PlayerView { Pid = i, Alive = true, Name = "Guest" + i, Cards = 3 };
                view.Players[0].Shots = 2;
                hud.Render(view);
                var layer = root.Find("HUD/World Layer/Table Layer");
                var readout = layer.Find("Table Readout");
                Assert.That(readout.Find("Cards/Pile").gameObject.activeInHierarchy, Is.True);
                view.Scene = new LiarsDen.Core.Scene { Kind = SceneKind.DeckReveal };
                hud.Render(view);
                Assert.That(readout.gameObject.activeSelf, Is.False);
                Assert.That(layer.Find("Plate 0/Odds").GetComponent<Text>().text, Is.EqualTo("1/4 risk"));
                Assert.That(layer.Find("Plate 0/Odds").gameObject.activeInHierarchy, Is.True);
                view.Scene = null; hud.Render(view);
                Assert.That(readout.gameObject.activeSelf, Is.True);
                Assert.That(readout.Find("Cards/Pile").GetComponent<Text>().text, Is.EqualTo("3 in pile"));

                var hint = (RectTransform)root.Find("HUD/Look Hint");
                foreach (string name in new[] { "Mute", "Leave" })
                {
                    var button = (RectTransform)root.Find("HUD/" + name);
                    Assert.That(hint.anchoredPosition.y + hint.rect.yMax,
                        Is.LessThan(button.anchoredPosition.y + button.rect.yMin - 8), "Hint clears the toolbar's lower edge.");
                }
                var plate = layer.Find("Plate 0"); var details = plate.GetComponent<PlayerPlateDetails>();
                var mark = plate.Find("Details affordance").GetComponent<Image>();
                var color = mark.color;
                details.OnSelect(null); Assert.That(mark.color, Is.EqualTo(color));
                details.Close(); Assert.That(mark.color, Is.EqualTo(color));
                Assert.That(mark.rectTransform.rect.width, Is.EqualTo(mark.rectTransform.rect.height));
                Assert.That(mark.transform.Find("Info").GetComponent<Text>().text, Is.EqualTo("i"));
                var nameRect = (RectTransform)plate.Find("Name");
                Assert.That(mark.rectTransform.anchoredPosition.x + mark.rectTransform.rect.xMax,
                    Is.LessThan(nameRect.anchoredPosition.x + nameRect.rect.xMin), "Information mark stays left of the name and away from the central table readout.");
            }
            finally { Object.Destroy(owner); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ClassicAcePipFollowsTheRealFaceBoundaryAndNeverSurvivesBackOrPackChanges()
        {
            var owner = new GameObject("Ace readability test", typeof(RectTransform), typeof(Canvas));
            CardStyle previous = CardArtwork.CurrentStyle;
            try
            {
                CardArtwork.SetStyle(CardStyle.Classic);
                var card = CardWidget.Create(owner.transform, 118);
                var pip = card.transform.Find("Body/Readable Ace").GetComponent<CardSuitGraphic>();
                var art = card.transform.Find("Body/Classic Face").GetComponent<Image>();
                card.SetReadableIndex(true);
                Assert.That(pip.enabled, Is.False);
                card.Deal(.3f); card.ShowFace(Card.Ace);
                yield return null;
                Assert.That(pip.enabled, Is.False, "A queued Ace must stay secret while its back is visible.");
                card.ShowBack();
                yield return new WaitForSecondsRealtime(.6f);
                Assert.That(pip.enabled, Is.False, "Cancelling the flip cannot leave a delayed suit behind.");
                card.ShowFace(Card.Ace);
                float deadline = Time.realtimeSinceStartup + 4;
                while (!pip.enabled && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(pip.enabled, Is.True);
                Assert.That(art.sprite, Is.SameAs(CardArtwork.Face(Card.Ace)), "The original licensed card face is preserved.");
                Assert.That(pip.rectTransform.rect.width / 118, Is.InRange(.4f, .5f));
                CardArtwork.SetStyle(CardStyle.House); yield return null;
                Assert.That(pip.enabled, Is.False);
                CardArtwork.SetStyle(CardStyle.Classic); yield return null;
                Assert.That(pip.enabled, Is.True);
                card.ShowBack(); Assert.That(pip.enabled, Is.False);
                CardArtwork.SetStyle(CardStyle.Gilded); yield return null;
                Assert.That(pip.enabled, Is.False);
            }
            finally { CardArtwork.SetStyle(previous); Object.Destroy(owner); }
            yield return null;
        }
    }
}
