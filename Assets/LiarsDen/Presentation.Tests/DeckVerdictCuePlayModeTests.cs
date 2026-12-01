using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class DeckVerdictCuePlayModeTests
    {
        const string ScenePath = "Assets/LiarsDen/Scenes/Solo.unity";
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        TableController controller;
        TableReveal fan;
        CharacterView[] cast;
        Sfx sound;
        Transform ui;
        GameView view;
        CardStyle oldCards;
        PunishmentStyle oldPunishment;

        [UnitySetUp]
        public IEnumerator Create()
        {
            oldCards = CardArtwork.CurrentStyle; oldPunishment = PunishmentSettings.Style;
            CardArtwork.SetStyle(CardStyle.Classic); PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
            yield return SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Single);
            yield return null;
            controller = UnityEngine.Object.FindAnyObjectByType<TableController>();
            Assert.That(controller, Is.Not.Null);
            controller.AutoPlay = controller.CaptureMoments = false;
            controller.StartGame(GameMode.Deck);
            view = GameEngine.View(controller.Game, 0);
            // Feed the real renderer public snapshots without an authoritative Tick replacing them.
            Set(controller, "game", null);
            view.Version = 100; view.Scene = null; view.Phase = Phase.Turn; view.Turn = 0;
            view.Fx = null; view.House = "Watch the cards."; view.Message = "";
            view.Bubbles = new Bubble[4]; view.Hand = new List<Card> { Card.King };
            view.Deck = new DeckView { Table = Card.King, Pile = 3 };
            foreach (var player in view.Players) player.Cards = 1;
            fan = Get<TableReveal>(controller, "tableReveal");
            cast = Get<CharacterView[]>(controller, "chars");
            sound = Get<Sfx>(controller, "sfx");
            sound.Muted = true; sound.Muted = false;
            ui = GameObject.Find("UI").transform;
            Render();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            CardArtwork.SetStyle(oldCards); PunishmentSettings.SetStyle(oldPunishment);
            if (controller) UnityEngine.Object.Destroy(controller.gameObject);
            yield return null;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(SceneManager.CreateScene("VerdictCleanup-" + Guid.NewGuid().ToString("N")));
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator VerdictWaitsForActualLastFlip_ThenSoundDialogueAndCastReleaseOnce()
        {
            Reveal(901, true, 1, "Caught after the flip.");
            var last = fan.transform.Find("Card 2").GetComponent<CardWidget>();
            last.enabled = false; // Simulate a delayed UI update, beyond the nominal reveal duration.
            float oldLie = Cue(FxKind.Lie), oldVoice = Get<float>(sound, "voiceReadyAt");
            int starts = fan.RevealStarts;
            yield return Until(() => fan.Age > TableReveal.VerdictDelay(3) + .2f);
            Assert.That(fan.VerdictReady, Is.False, "A still-backed last card must hold the verdict.");
            AssertHeld(oldLie, oldVoice, "Caught after the flip.");
            Assert.That(Get<Vector3?>(cast[3], "watchPoint"), Is.EqualTo((Vector3?)cast[1].Head),
                "Before the verdict the cast watches the accused, never the outcome-dependent loser.");
            last.enabled = true;
            yield return Until(() => fan.VerdictReady && cast[1].Reaction == CharacterReaction.Caught);
            Assert.That(cast[2].Reaction, Is.EqualTo(CharacterReaction.Gloat));
            Assert.That(Cue(FxKind.Lie), Is.GreaterThan(oldLie));
            Assert.That(Get<float>(sound, "voiceReadyAt"), Is.GreaterThan(oldVoice));
            Assert.That(Bubble(1).text, Is.EqualTo("Caught after the flip."));
            Assert.That(House.enabled, Is.True);
            float playedAt = Cue(FxKind.Lie), voiceAt = Get<float>(sound, "voiceReadyAt");
            for (int i = 0; i < 12; i++) { view.Version++; Render(); yield return null; }
            Assert.That(fan.RevealStarts, Is.EqualTo(starts));
            Assert.That(Cue(FxKind.Lie), Is.EqualTo(playedAt), "Keepalives cannot replay the cue.");
            Assert.That(Get<float>(sound, "voiceReadyAt"), Is.EqualTo(voiceAt));
        }

        [UnityTest]
        public IEnumerator ReplacedRevealDropsOldOutcome_AndMenuCancelsPendingCues()
        {
            float lie = Cue(FxKind.Lie);
            Reveal(902, true, 2, "Obsolete outcome.");
            yield return null;
            Reveal(903, false, 3, "The caller pays.");
            Assert.That(Get<Vector3?>(cast[3], "watchPoint"), Is.EqualTo((Vector3?)cast[1].Head),
                "A truthful reveal must still watch the accused while the cards open.");
            yield return Until(() => fan.VerdictReady && cast[2].Reaction == CharacterReaction.Caught);
            Assert.That(Cue(FxKind.Lie), Is.EqualTo(lie));
            Assert.That(Cue(FxKind.Truth), Is.GreaterThan(0));
            Assert.That(Bubble(1).text, Is.Not.EqualTo("Obsolete outcome."));
            Assert.That(Bubble(2).text, Is.EqualTo("The caller pays."));
            Reveal(904, true, 4, "Canceled by menu.");
            yield return null;
            Invoke("ShowMenu");
            Assert.That(fan.Showing, Is.False);
            for (int i = 0; i < 40; i++) yield return null;
            Assert.That(Cue(FxKind.Lie), Is.EqualTo(lie));
            Assert.That(cast[1].Reaction, Is.EqualTo(CharacterReaction.Idle));
            Assert.That(Bubble(1).text, Is.Not.EqualTo("Canceled by menu."));
        }

        [UnityTest]
        public IEnumerator InitialMidRevealSnapshotDoesNotReplayHistoricalAudioOrDialogue()
        {
            Set(controller, "lastVersion", -1);
            float lie = Cue(FxKind.Lie), voice = Get<float>(sound, "voiceReadyAt");
            Reveal(905, true, 5, "Historical line.");
            yield return Until(() => fan.VerdictReady && cast[1].Reaction == CharacterReaction.Caught);
            Assert.That(Cue(FxKind.Lie), Is.EqualTo(lie));
            Assert.That(Get<float>(sound, "voiceReadyAt"), Is.EqualTo(voice));
            Assert.That(Bubble(1).text, Is.Not.EqualTo("Historical line."));
        }

        void Reveal(int id, bool lied, int sequence, string line)
        {
            view.Version++; view.Phase = Phase.Busy;
            view.Scene = new LiarsDen.Core.Scene { Id = id, Kind = SceneKind.DeckReveal,
                Accused = 1, Caller = 2, Lied = lied, Table = Card.King,
                Cards = new List<Card> { Card.Queen, Card.King, Card.Joker },
                Truth = new List<bool> { !lied, true, true } };
            view.Fx = new FxEvent { N = sequence, Kind = lied ? FxKind.Lie : FxKind.Truth };
            view.Bubbles = new Bubble[4];
            view.Bubbles[lied ? 1 : 2] = new Bubble { N = sequence, Text = line };
            view.House = lied ? "The liar was caught." : "The caller was wrong.";
            Render();
        }
        void AssertHeld(float lie, float voice, string withheld)
        {
            Assert.That(Cue(FxKind.Lie), Is.EqualTo(lie));
            Assert.That(Get<float>(sound, "voiceReadyAt"), Is.EqualTo(voice));
            Assert.That(cast[1].Reaction, Is.EqualTo(CharacterReaction.Idle));
            Assert.That(cast[2].Reaction, Is.EqualTo(CharacterReaction.Idle));
            Assert.That(Get<float>(cast[1], "speechTime"), Is.Zero);
            Assert.That(Bubble(1).text, Is.Not.EqualTo(withheld));
            Assert.That(House.enabled, Is.False, "The House line can contain the same withheld verdict.");
        }
        Text House => ui.Find("HUD/House").GetComponent<Text>();
        Text Bubble(int seat) => ui.Find("HUD/World Layer/Bubble " + seat + "/Panel/Text").GetComponent<Text>();
        float Cue(FxKind kind) => Get<float[]>(sound, "cueReadyAt")[(int)kind];
        void Render() => Invoke("RenderView", view);
        void Invoke(string name, params object[] args) => typeof(TableController).GetMethod(name, Private).Invoke(controller, args);
        static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
        static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
        static IEnumerator Until(Func<bool> ready)
        {
            float deadline = Time.realtimeSinceStartup + 15;
            while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(ready(), Is.True, "The bounded public reveal should complete.");
        }
    }
}
