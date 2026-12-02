using System.Collections;
using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class PunishmentOverlayPlayModeTests
    {
        GameObject canvas;
        Overlay overlay;
        PunishmentStyle originalStyle;

        [UnitySetUp]
        public IEnumerator CreateOverlay()
        {
            originalStyle = PunishmentSettings.Style;
            PunishmentSettings.SetStyle(PunishmentStyle.Moonshine);
            canvas = new GameObject("Punishment overlay test", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            overlay = canvas.AddComponent<Overlay>();
            overlay.Build((RectTransform)canvas.transform);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator RemoveOverlay()
        {
            PunishmentSettings.SetStyle(originalStyle);
            if (canvas) Object.Destroy(canvas);
            yield return null;
        }

        [UnityTest]
        public IEnumerator MoonshineSpinDoesNotShowFutureOutcome_AndKeepsPublicOdds()
        {
            var view = View();
            view.Scene = new LiarsDen.Core.Scene { Id = 4, Kind = SceneKind.Pull, Stage = PullStage.Spin,
                Pid = 0, Why = "called it wrong", Odds = "1 in 3", Dead = true, Jam = true, Line = "future gun gag" };
            overlay.Render(view);
            var result = Label("Revolver Banner/Result");
            var glasses = canvas.transform.Find("Overlay/Revolver Banner/Shot Glasses").GetComponent<ShotGlassRow>();
            Assert.That(result.text, Is.EqualTo("Preparing the drink…"));
            Assert.That(result.color, Is.EqualTo(PlaceholderArt.Bone));
            Assert.That(Label("Revolver Banner/Who").text, Does.Contain("Drink 1 of 3 shots. One is spiked."), "public odds 1 in 3 as glasses");
            Assert.That(glasses.gameObject.activeSelf, Is.False, "Deck uses its physical serving tray, not a duplicate HUD row.");
            Assert.That(glasses.Total, Is.EqualTo(6));
            Assert.That(glasses.Drunk, Is.EqualTo(3), "three of six already survived");
            Assert.That(glasses.Landed, Is.EqualTo(-1), "the spin never shows the outcome");
            yield return null;
            Assert.That(result.text, Does.Not.Contain("Spiked · knocked out!"));

            view.Scene.Stage = PullStage.Result;
            overlay.Render(view);
            Assert.That(result.text, Is.EqualTo("Spiked · knocked out!"));
            Assert.That(result.color, Is.EqualTo(PlaceholderArt.HellRed));
            Assert.That(glasses.StateOf(glasses.Landed), Is.EqualTo(GlassState.Poisoned));
            view.Scene.Id++;
            view.Scene.Dead = false;
            view.Scene.Odds = "8 of 8 loaded, jams 5% of the time";
            overlay.Render(view);
            Assert.That(glasses.gameObject.activeSelf, Is.True, "Poker still needs its public eight-shot bet row.");
            Assert.That(result.text, Is.EqualTo("Spat it out · survived!"));
            var visibleOdds = Label("Revolver Banner/Who").text.Replace("<b>", "").Replace("</b>", "");
            Assert.That(visibleOdds, Does.Contain("All 8 shots are spiked. 5% chance to spit it out."));
            Assert.That(glasses.StateOf(glasses.Landed), Is.EqualTo(GlassState.Clean));
            view.Scene.Id++;
            view.Scene.Jam = false;
            overlay.Render(view);
            Assert.That(result.text, Is.EqualTo("Clean shot · survived!"));

            PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
            overlay.Render(view); // Same scene, changed presentation: no stale moonshine result.
            Assert.That(result.text, Is.EqualTo("Click · survived!"));
            Assert.That(Label("Revolver Banner/Who").text, Does.Contain("8 of 8 chambers loaded · 95% risk · 5% jam"));
            Assert.That(glasses.gameObject.activeSelf, Is.False, "the revolver banner has no glasses");
        }

        [UnityTest]
        public IEnumerator RevealFooterUsesTheChosenPenalty_AndHideCancelsItsPendingVerdict()
        {
            var view = View();
            view.Players[0].Emoji = "🐭";
            view.Scene = new LiarsDen.Core.Scene { Id = 8, Kind = SceneKind.DeckReveal, Accused = 0, Caller = 1,
                Lied = true, Table = Card.King, Cards = new List<Card> { Card.Queen }, Truth = new List<bool> { false } };
            overlay.Render(view);
            double deadline = Time.realtimeSinceStartupAsDouble + 4;
            var footer = Label("Deck Verdict/Footer");
            Assert.That(canvas.transform.Find("Overlay/Panel").gameObject.activeSelf, Is.False, "Deck reveals leave the acting and table visible.");
            Assert.That(Label("Deck Verdict/Title").text, Is.EqualTo(view.Players[1].Name + " calls <color=#e0342b>Liar!</color>"));
            Assert.That(overlay.DeckFace.enabled, Is.True);
            Assert.That(overlay.DeckFace.sprite, Is.SameAs(CastPortrait.For(view.Players[1].Emoji, "smug")),
                "While the cards turn, only the caller is shown; the strip does not hint at who will pay.");
            while (!footer.gameObject.activeSelf && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(footer.gameObject.activeSelf, Is.True);
            Assert.That(Label("Deck Verdict/Title").text, Is.EqualTo("Lied."));
            Assert.That(overlay.DeckFace.sprite, Is.SameAs(CastPortrait.For("🐭", "worried")), "At the verdict the liar's worried face takes over.");
            Assert.That(footer.text, Does.Contain("must drink a shot"));
            PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
            view.Scene.Id++;
            overlay.Render(view);
            overlay.Hide();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(footer.gameObject.activeSelf, Is.False, "hiding must cancel the delayed verdict rather than reveal stale text later");
            Assert.That(canvas.transform.Find("Overlay/Panel").gameObject.activeSelf, Is.False);
            Assert.That(canvas.transform.Find("Overlay/Revolver Banner").gameObject.activeSelf, Is.False);
            Assert.That(canvas.transform.Find("Overlay/Deck Verdict").gameObject.activeSelf, Is.False);
            Assert.That(overlay.DeckFace.enabled, Is.False, "Hiding clears the strip's portrait.");
        }

        Text Label(string path) => canvas.transform.Find("Overlay/" + path).GetComponent<Text>();
        static GameView View() => new GameView { Mode = GameMode.Deck, Me = -1, Players = new[] {
            new PlayerView { Pid = 0, Alive = true, Name = "Lou" },
            new PlayerView { Pid = 1, Alive = true, Name = "Vex" } } };
    }
}
