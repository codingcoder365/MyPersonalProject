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
            Assert.That(result.text, Is.EqualTo("One bad batch…"));
            Assert.That(result.color, Is.EqualTo(PlaceholderArt.Bone));
            Assert.That(Label("Revolver Banner/Who").text, Does.Contain("1 in 3"));
            yield return null;
            Assert.That(result.text, Does.Not.Contain("BAD BATCH!"));

            view.Scene.Stage = PullStage.Result;
            overlay.Render(view);
            Assert.That(result.text, Is.EqualTo("BAD BATCH!"));
            Assert.That(result.color, Is.EqualTo(PlaceholderArt.HellRed));
            view.Scene.Id++;
            view.Scene.Dead = false;
            view.Scene.Odds = "8 of 8 loaded, jams 5% of the time";
            overlay.Render(view);
            Assert.That(result.text, Is.EqualTo("Spat it out!"));
            Assert.That(Label("Revolver Banner/Who").text, Does.Contain("8 of 8 tainted, 5% chance to spit it out"));
            view.Scene.Id++;
            view.Scene.Jam = false;
            overlay.Render(view);
            Assert.That(result.text, Is.EqualTo("Still standing."));

            PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
            overlay.Render(view); // Same scene, changed presentation: no stale moonshine result.
            Assert.That(result.text, Is.EqualTo("*click*"));
            Assert.That(Label("Revolver Banner/Who").text, Does.Contain("8 of 8 loaded, jams 5% of the time"));
        }

        [UnityTest]
        public IEnumerator RevealFooterUsesTheChosenPenalty_AndHideCancelsItsPendingVerdict()
        {
            var view = View();
            view.Scene = new LiarsDen.Core.Scene { Id = 8, Kind = SceneKind.DeckReveal, Accused = 0, Caller = 1,
                Lied = true, Table = Card.King, Cards = new List<Card> { Card.Queen }, Truth = new List<bool> { false } };
            overlay.Render(view);
            double deadline = Time.realtimeSinceStartupAsDouble + 4;
            var footer = Label("Panel/Footer");
            while (!footer.gameObject.activeSelf && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(footer.gameObject.activeSelf, Is.True);
            Assert.That(footer.text, Does.Contain("takes the house pour"));
            PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
            view.Scene.Id++;
            overlay.Render(view);
            overlay.Hide();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(footer.gameObject.activeSelf, Is.False, "hiding must cancel the delayed verdict rather than reveal stale text later");
            Assert.That(canvas.transform.Find("Overlay/Panel").gameObject.activeSelf, Is.False);
            Assert.That(canvas.transform.Find("Overlay/Revolver Banner").gameObject.activeSelf, Is.False);
        }

        Text Label(string path) => canvas.transform.Find("Overlay/" + path).GetComponent<Text>();
        static GameView View() => new GameView { Mode = GameMode.Deck, Me = -1, Players = new[] {
            new PlayerView { Pid = 0, Alive = true, Name = "Lou" },
            new PlayerView { Pid = 1, Alive = true, Name = "Vex" } } };
    }
}
