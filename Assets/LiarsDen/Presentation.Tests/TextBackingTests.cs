using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>
    /// The user's UI rule: no text floats bare over the barn. Every visible table label sits on a visible shape:
    /// its own pill, a chip, a card or a panel.
    /// </summary>
    public sealed class TextBackingTests
    {
        static float Alpha(Transform t)
        {
            float a = 1;
            for (var p = t; p; p = p.parent) if (p.TryGetComponent<CanvasGroup>(out var g)) a *= g.alpha;
            return a;
        }

        static bool Visible(Text text) => text.isActiveAndEnabled && !string.IsNullOrWhiteSpace(text.text)
            && text.color.a * Alpha(text.transform) > .05f;

        static bool Solid(Image image) => image && image.isActiveAndEnabled && image.color.a * Alpha(image.transform) > .15f;

        static bool Contains(Image image, Vector3 world)
        {
            var rt = image.rectTransform;
            return rt.rect.Contains((Vector2)rt.InverseTransformPoint(world));
        }

        /// <summary>A visible shape behind the text: an ancestor's image, or an image drawn just before it at any level.</summary>
        static bool Housed(Text text)
        {
            var center = TextBacking.DrawnCenter(text);
            for (var t = text.transform; t && t.parent; t = t.parent)
            {
                if (t != text.transform && t.TryGetComponent<Image>(out var own) && Solid(own) && Contains(own, center)) return true;
                var parent = t.parent;
                for (int i = 0; i < t.GetSiblingIndex(); i++)
                    if (parent.GetChild(i).TryGetComponent<Image>(out var behind) && Solid(behind) && Contains(behind, center)) return true;
            }
            return false;
        }

        static List<string> Bare(Transform root) => root.GetComponentsInChildren<Text>()
            .Where(t => Visible(t) && !Housed(t)).Select(t => Path(t.transform, root) + " = \"" + t.text + "\"").ToList();

        static string Path(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (; t && t != root; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        [UnityTest]
        public IEnumerator PillSitsBehindTheLabel_HugsItsText_AndFollowsAlignmentFadeAndVisibility()
        {
            var owner = new GameObject("Pill test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var root = (RectTransform)owner.transform;
                var label = Ui.Label(root, "Label", "Five in pile", 22, PlaceholderArt.Bone, TextAnchor.UpperLeft);
                label.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(40, 10), new Vector2(600, 40));
                var pill = TextBacking.Attach(label, TextBacking.Dark, 14, 5);
                yield return null;
                var r = (RectTransform)pill.transform;
                Assert.That(r.parent, Is.SameAs(label.transform.parent));
                Assert.That(r.GetSiblingIndex(), Is.EqualTo(label.transform.GetSiblingIndex() - 1), "Drawn just before the label, so behind it.");
                Assert.That(pill.name, Is.EqualTo("Label Pill"), "The label keeps its own name and path.");
                Assert.That(pill.GetComponent<LayoutElement>().ignoreLayout, Is.True, "A pill never takes a slot in a layout row.");
                Assert.That(pill.Back.raycastTarget, Is.False);
                Assert.That(pill.Showing, Is.True);
                Assert.That(r.sizeDelta.x, Is.EqualTo(label.preferredWidth + 28).Within(.5f), "Hugs the text, not its 600-wide box.");
                float labelLeft = label.rectTransform.localPosition.x + label.rectTransform.rect.xMin;
                float labelTop = label.rectTransform.localPosition.y + label.rectTransform.rect.yMax;
                Assert.That(r.localPosition.x - r.sizeDelta.x * .5f, Is.EqualTo(labelLeft - 14).Within(.5f), "Upper-left text: pill starts at the left.");
                Assert.That(r.localPosition.y + r.sizeDelta.y * .5f, Is.EqualTo(labelTop + 5).Within(.5f));
                Assert.That(Housed(label), Is.True);

                label.alignment = TextAnchor.MiddleRight;
                yield return null;
                float labelRight = label.rectTransform.localPosition.x + label.rectTransform.rect.xMax;
                Assert.That(r.localPosition.x + r.sizeDelta.x * .5f, Is.EqualTo(labelRight + 14).Within(.5f), "Right-aligned text: pill hugs the right.");
                float shortWidth = r.sizeDelta.x;
                label.text = "A much longer line that still fits in one row";
                yield return null;
                Assert.That(r.sizeDelta.x, Is.GreaterThan(shortWidth), "The pill follows new text.");

                var group = label.gameObject.AddComponent<CanvasGroup>(); // Added after attaching, as the camera hint does.
                group.alpha = .5f;
                yield return null;
                Assert.That(pill.Back.color.a, Is.EqualTo(TextBacking.Dark.a * .5f).Within(.01f), "Fades with the label.");
                group.alpha = 0;
                yield return null;
                Assert.That(pill.Showing, Is.False);
                group.alpha = 1; label.text = "";
                yield return null;
                Assert.That(pill.Showing, Is.False, "No empty pills.");
                label.text = "Back again"; label.enabled = false;
                yield return null;
                Assert.That(pill.Showing, Is.False);
                label.enabled = true; label.gameObject.SetActive(false);
                yield return null;
                Assert.That(pill.Showing, Is.False);
                label.gameObject.SetActive(true); pill.Color = PlaceholderArt.Brass;
                yield return null;
                Assert.That(pill.Showing, Is.True);
                Assert.That(pill.Back.color, Is.EqualTo(PlaceholderArt.Brass));
            }
            finally { Object.Destroy(owner); }
        }

        static Hud BuildHud(GameObject owner)
        {
            var root = (RectTransform)owner.transform;
            var actors = new CharacterView[4];
            for (int i = 0; i < actors.Length; i++)
            {
                var actor = new GameObject("Actor " + i); actor.transform.SetParent(root, false);
                actors[i] = actor.AddComponent<CharacterView>(); actors[i].enabled = false;
            }
            var hud = owner.AddComponent<Hud>(); hud.Build(root, actors, null, Vector3.zero);
            foreach (var anchor in owner.GetComponentsInChildren<WorldAnchor>()) anchor.enabled = false;
            return hud;
        }

        static GameView TableView()
        {
            var view = new GameView { Me = -1, Mode = GameMode.Deck, Phase = Phase.Turn, Turn = 2, Players = new PlayerView[4],
                House = "Nobody leaves this table clean.", Message = "Big Tony is thinking…",
                Deck = new DeckView { Table = Card.Queen, Pile = 3 } };
            for (int i = 0; i < 4; i++) view.Players[i] = new PlayerView { Pid = i, Alive = true, Participating = true, Name = "Guest" + i, Cards = 4 };
            return view;
        }

        [UnityTest]
        public IEnumerator EveryVisibleTableTextSitsOnAShape_InDeckAndPoker()
        {
            var owner = new GameObject("Housed HUD test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var hud = BuildHud(owner);
                var hudRoot = owner.transform.Find("HUD");
                var view = TableView();
                hud.Render(view); // TV view before anyone plays: House quote, message, camera hint, rank chip, pile, deck fact.
                yield return null;
                Assert.That(hudRoot.Find("House Pill").GetComponent<TextBacking>().Showing, Is.True);
                Assert.That(hudRoot.Find("Message Pill").GetComponent<TextBacking>().Showing, Is.True);
                Assert.That(hudRoot.Find("Look Hint Pill").GetComponent<TextBacking>().Showing, Is.True);
                var readout = hudRoot.Find("World Layer/Table Layer/Table Readout");
                Assert.That(readout.Find("Cards/Pile Pill").GetComponent<TextBacking>().Showing, Is.True);
                Assert.That(readout.Find("Deck Composition Pill").GetComponent<TextBacking>().Showing, Is.True);
                Assert.That(Bare(hudRoot), Is.Empty, "Deck table before the first play.");

                view.Deck.Last = new LastPlayView { Pid = 2, N = 2 }; view.Deck.Pile = 5;
                hud.Render(view);
                yield return null;
                Assert.That(hudRoot.Find("Message Pill").GetComponent<TextBacking>().Showing, Is.False, "A hidden TV message leaves no empty pill.");
                Assert.That(Bare(hudRoot), Is.Empty, "Deck table after a play.");

                view.Mode = GameMode.Poker; view.Deck = null;
                view.Poker = new PokerView { Stage = 1, Board = new List<Card> { Card.King, Card.Queen, Card.Ace }, AllIn = -1, Pot = 4 };
                hud.Render(view);
                yield return null;
                var title = readout.Find("Title Pill").GetComponent<TextBacking>();
                Assert.That(title.Showing, Is.True);
                Assert.That(title.Color, Is.EqualTo(PlaceholderArt.Brass), "The Poker stage is a brass chip, like the Deck rank chip.");
                Assert.That(readout.Find("Title").GetComponent<Text>().color, Is.EqualTo(PlaceholderArt.Ink), "Dark text on brass.");
                var claim = (RectTransform)readout.Find("Claim Pill");
                var chip = (RectTransform)title.transform;
                Assert.That(chip.localPosition.y - chip.sizeDelta.y * .5f, Is.GreaterThan(claim.localPosition.y + claim.sizeDelta.y * .5f),
                    "The stage chip and the pot pill don't touch.");
                Assert.That(Bare(hudRoot), Is.Empty, "Poker table.");

                hud.SetHouseLineVisible(false); // The tutorial hides the House line; its pill goes with it.
                yield return null;
                Assert.That(hudRoot.Find("House Pill").GetComponent<TextBacking>().Showing, Is.False);
            }
            finally { Object.Destroy(owner); }
        }

        [UnityTest]
        public IEnumerator TurnLineIsABrassPillOnYourMove_AndADarkPillWhileWaiting()
        {
            var owner = new GameObject("Turn pill test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var controls = owner.AddComponent<Controls>();
                controls.Build((RectTransform)owner.transform);
                var view = TableView();
                view.Me = 0; view.Turn = 0; view.MyTurn = true;
                view.Hand = new List<Card> { Card.Queen, Card.King, Card.Ace, Card.Joker };
                controls.Render(view);
                yield return null;
                var flag = owner.transform.Find("Controls/Turn Flag").GetComponent<Text>();
                Assert.That(flag.text, Does.StartWith("Your turn"));
                Assert.That(flag.text, Does.Not.Contain("<color"), "Color comes from the pill, not markup.");
                Assert.That(controls.TurnPill.Showing, Is.True);
                Assert.That(controls.TurnPill.Color, Is.EqualTo(PlaceholderArt.Brass));
                Assert.That(flag.color, Is.EqualTo(PlaceholderArt.Ink));
                Assert.That(owner.transform.Find("Controls/HandCaption Pill").GetComponent<TextBacking>().Showing, Is.True);

                view.Turn = 2; view.MyTurn = false;
                controls.Render(view);
                yield return null;
                Assert.That(flag.text, Is.EqualTo("Waiting on Guest2…"));
                Assert.That(controls.TurnPill.Color, Is.EqualTo(TextBacking.Dark));
                Assert.That(flag.color, Is.EqualTo(PlaceholderArt.Bone));

                view.Mode = GameMode.Poker; view.Deck = null; view.MyTurn = true; view.Turn = 0;
                view.Hand = new List<Card> { Card.Ace, Card.Ace };
                view.Poker = new PokerView { Stage = 0, Board = new List<Card>(), AllIn = -1, Pot = 2 };
                controls.Render(view);
                yield return null;
                Assert.That(owner.transform.Find("Controls/Hint Pill").GetComponent<TextBacking>().Showing, Is.True, "The Poker hand name sits in a pill.");
                Assert.That(controls.TurnPill.Color, Is.EqualTo(PlaceholderArt.Brass));

                // Spacing inside the bar: turn pill, hand-name pill and buttons never touch; the hand tab clears the cards and the screen edge.
                var bar = owner.transform.Find("Controls");
                float Top(string path) { var r = (RectTransform)bar.Find(path); return r.localPosition.y + r.rect.yMax; }
                float Bottom(string path) { var r = (RectTransform)bar.Find(path); return r.localPosition.y + r.rect.yMin; }
                Assert.That(Bottom("Turn Flag Pill"), Is.GreaterThan(Top("Hint Pill") + 2), "Turn pill and hand-name pill keep a gap.");
                Assert.That(Bottom("Hint Pill"), Is.GreaterThanOrEqualTo(Top("Button 0")), "The hand name clears the buttons.");
                Assert.That(Top("HandCaption Pill"), Is.LessThan(Bottom("Hand")), "The hand tab sits below the cards, not behind them.");
                Assert.That(Bottom("HandCaption Pill"), Is.GreaterThanOrEqualTo(((RectTransform)bar).rect.yMin), "Nothing hangs off the screen.");

                view.Hand = new List<Card>(); // Between deals.
                controls.Render(view);
                yield return null;
                Assert.That(bar.Find("HandCaption Pill").GetComponent<TextBacking>().Showing, Is.False, "No hand tab under an empty hand.");
            }
            finally { Object.Destroy(owner); }
        }
    }
}
