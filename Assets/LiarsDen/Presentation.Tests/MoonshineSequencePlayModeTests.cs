using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    public sealed class MoonshineSequencePlayModeTests
    {
        const string ScenePath = "Assets/LiarsDen/Scenes/Solo.unity";
        TableController controller;
        ShotTrays trays;
        Sfx sound;
        GameView view;
        PunishmentStyle originalStyle;
        float originalScale;
        bool wanted;

        [UnitySetUp]
        public IEnumerator Load()
        {
            originalStyle = PunishmentSettings.Style;
            originalScale = ShotTrays.TimeScale;
            ShotTrays.TimeScale = 1;
            PunishmentSettings.SetStyle(PunishmentStyle.Moonshine);
            yield return SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Single);
            yield return null;
            controller = Object.FindAnyObjectByType<TableController>();
            Assert.That(controller, Is.Not.Null);
            controller.AutoPlay = false; controller.CaptureMoments = false;
            controller.StartGame(GameMode.Deck);
            controller.enabled = false; // Freeze the authoritative game; feed only public snapshots below.
            trays = controller.ShotTrays;
            sound = Object.FindAnyObjectByType<Sfx>();
            Assert.That(sound, Is.Not.Null); sound.Muted = false;
            view = new GameView { Mode = GameMode.Deck, Version = 800, Me = -1, Phase = Phase.Busy,
                Players = new PlayerView[4], Hand = null };
            for (int i = 0; i < 4; i++)
                view.Players[i] = new PlayerView { Pid = i, Name = "<b>Public player</b> " + i, Alive = true, Shots = 1, Cards = 4 };
            var tableToken = new object(); wanted = true;
            trays.ViewSource = () => view;
            trays.TableToken = () => tableToken;
            trays.Wanted = () => wanted && controller && controller.Game != null;
            yield return null;
            Assert.That(trays.Showing, Is.True);
            Assert.That(trays.IntroPlaying, Is.False, "An ongoing public table must not replay the opening poison tour.");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            wanted = false;
            PunishmentSettings.SetStyle(originalStyle);
            ShotTrays.TimeScale = originalScale;
            if (controller) Object.Destroy(controller.gameObject);
            yield return null;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isLoaded)
            {
                var empty = SceneManager.CreateScene("MoonshineSequenceCleanup-" + Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator PublicSpinShufflesThenServesAndSipsOnceAtTheMouth_BeforeResultTime()
        {
            int version = controller.Game.Version;
            long gameTime = controller.Game.Now;
            var originalRandom = controller.Game.Rng;
            controller.Game.Rng = new ForbiddenGameplayRandom();
            try
            {
                BeginSpin(1, 61);
                // Exercise the real effect routing too: Deck Spin must not start the old long jug sound.
                view.Fx = new FxEvent { N = 9100, Kind = FxKind.Spin };
                InvokeController("OnFx", view);
                Assert.That(sound.GetComponents<AudioSource>().Any(a => a.clip && a.clip.name == "moonshine_swig"), Is.False);
                float started = ShotTrays.Now;
                Assert.That(trays.Shuffling, Is.True);
                Assert.That(trays.Serving || trays.Drinking, Is.False);
                Assert.That(trays.SipsPlayed, Is.Zero);
                bool sawPass = false, sawLift = false;
                double deadline = Time.realtimeSinceStartupAsDouble + 12;
                while (!trays.AtMouth)
                {
                    Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline));
                    Assert.That(trays.SipsPlayed, Is.Zero, "No sip during shuffle, service, selection or lift.");
                    Assert.That(trays.ResultPoisonVisible, Is.False, "Spin ignores populated future Dead/Jam/Line fields.");
                    if (trays.Serving)
                    {
                        sawPass = true;
                        Assert.That(trays.Shuffling, Is.False);
                        Assert.That(trays.ServiceSwaps, Is.EqualTo(3));
                        Assert.That(trays.Drinking, Is.False);
                    }
                    if (trays.Drinking)
                    {
                        sawLift = true;
                        Assert.That(trays.Serving || trays.Shuffling, Is.False);
                        Assert.That(trays.ServingHand.Visible, Is.False);
                    }
                    yield return null;
                }
                Assert.That(sawPass && sawLift, Is.True, "The tray is visibly delivered before one glass lifts.");
                Assert.That(ShotTrays.Now - started, Is.LessThan(1.7f), "The sip fits before the public result's earliest deadline.");
                Assert.That(trays.SipsPlayed, Is.EqualTo(1));
                var actor = GameObject.Find("Seat1").GetComponentInChildren<CharacterView>();
                Assert.That(trays.DrinkPosition.HasValue, Is.True);
                Assert.That(Vector3.Distance(trays.DrinkPosition.Value, actor.Head), Is.LessThan(.36f), "The sound starts with the rendered glass at the mouth.");
                foreach (var label in trays.GetComponentsInChildren<Text>(true))
                    Assert.That(label.supportRichText, Is.False, "A public player name is never executable UI markup.");
                trays.Apply(view); // Same scene/version: presentation keepalive cannot restart the sip.
                yield return Observe(.3f, () => Assert.That(trays.SipsPlayed, Is.EqualTo(1)));
                SetResult(false);
                yield return Until(() => !trays.Drinking && !trays.Returning, "public clean result should settle and return");
                Assert.That(trays.SipsPlayed, Is.EqualTo(1));
                Assert.That(controller.Game.Version, Is.EqualTo(version));
                Assert.That(controller.Game.Now, Is.EqualTo(gameTime));
            }
            finally { if (controller && controller.Game != null) controller.Game.Rng = originalRandom; }
        }

        [UnityTest]
        public IEnumerator EarlyAndLateResultsSkipUnfinishedPreludeAndNeverPlayADelayedSip()
        {
            BeginSpin(0, 70);
            yield return Until(() => trays.Serving && trays.ServingHand.Presence.Active, "first pass to the left seat");
            Assert.That(trays.ServingHand.Presence.Side, Is.EqualTo(1), "The left seat is served from the lower right too.");
            SetResult(false); // Result arrives while the hand still carries the tray.
            AssertResultSettled(false);
            yield return Until(() => !trays.Drinking && !trays.Returning, "first early result should finish");

            BeginSpin(3, 71);
            Assert.That(trays.Shuffling, Is.True);
            SetResult(true); // Before this right-side pull has even chosen a serving plan.
            AssertResultSettled(true);
            yield return Until(() => trays.Returning && trays.ServingHand.Presence.Active, "right-side early result should return from its own origin");
            Assert.That(trays.ServingHand.Presence.Side, Is.EqualTo(1), "The next seat also uses a fresh lower-right entry.");
            yield return Until(() => !trays.Returning && !trays.Drinking, "right-side return should finish");

            view.Scene = Pull(72, 2, PullStage.Result); view.Scene.Dead = true; view.Scene.Jam = false;
            view.Version++; trays.Apply(view); // A newly received scene is already at Result.
            AssertResultSettled(true);
            trays.Apply(view);
            yield return Observe(.4f, () => Assert.That(trays.SipsPlayed, Is.Zero));
        }

        [UnityTest]
        public IEnumerator MutingSkipsTheSipPermanently_AndLeavingDuringServiceCancelsAllTails()
        {
            sound.Muted = true;
            BeginSpin(1, 80);
            yield return Until(() => trays.AtMouth, "muted animation still reaches the mouth");
            Assert.That(trays.SipsPlayed, Is.Zero);
            sound.Muted = false;
            yield return Observe(.3f, () => Assert.That(trays.SipsPlayed, Is.Zero, "Unmute cannot replay a missed sip."));

            BeginSpin(2, 81);
            yield return Until(() => trays.Serving, "second public pass should start");
            InvokeController("Leave", null); // Use the real menu transition, not only the prop's Hide method.
            yield return null; yield return null;
            Assert.That(controller.Game, Is.Null);
            Assert.That(trays.VisibleTrays, Is.Zero);
            Assert.That(trays.Shuffling || trays.Serving || trays.Returning || trays.Drinking, Is.False);
            Assert.That(trays.ServingHand.Visible, Is.False);
            Assert.That(trays.Presence.Active, Is.False);
            yield return Observe(1.8f, () =>
            {
                Assert.That(trays.SipsPlayed, Is.Zero);
                Assert.That(trays.GetComponents<AudioSource>().Any(a => a.isPlaying), Is.False);
            });
        }

        void BeginSpin(int seat, int id)
        {
            view.Scene = Pull(id, seat, PullStage.Spin);
            view.Scene.Dead = true; view.Scene.Jam = true; view.Scene.Line = "future result must stay hidden";
            view.Version++; trays.Apply(view);
        }
        void SetResult(bool dead)
        {
            view.Scene.Stage = PullStage.Result; view.Scene.Dead = dead; view.Scene.Jam = false;
            if (!dead) view.Players[view.Scene.Pid].Shots++;
            view.Version++; trays.Apply(view);
        }
        void AssertResultSettled(bool poisoned)
        {
            Assert.That(trays.Shuffling || trays.Serving, Is.False);
            Assert.That(trays.ServingHand.Visible, Is.False);
            Assert.That(trays.AtMouth, Is.True);
            Assert.That(trays.ResultPoisonVisible, Is.EqualTo(poisoned));
            Assert.That(trays.SipsPlayed, Is.Zero);
        }
        static LiarsDen.Core.Scene Pull(int id, int seat, PullStage stage)
            => new LiarsDen.Core.Scene { Id = id, Pid = seat, Kind = SceneKind.Pull, Stage = stage, Odds = "1 in 5", Why = "called it wrong" };
        void InvokeController(string name, GameView value)
        {
            var method = typeof(TableController).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(controller, value == null ? null : new object[] { value });
        }
        static IEnumerator Until(Func<bool> ready, string message)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (!ready())
            {
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline), message);
                yield return null;
            }
        }
        static IEnumerator Observe(float duration, Action assertion)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            float start = ShotTrays.Now;
            do
            {
                assertion();
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline));
                yield return null;
            } while (ShotTrays.Now - start < duration);
            assertion();
        }
        sealed class ForbiddenGameplayRandom : System.Random
        {
            protected override double Sample() => throw new InvalidOperationException("Presentation sampled the authoritative RNG.");
            public override int Next() => throw new InvalidOperationException("Presentation sampled the authoritative RNG.");
            public override int Next(int maxValue) => throw new InvalidOperationException("Presentation sampled the authoritative RNG.");
            public override int Next(int minValue, int maxValue) => throw new InvalidOperationException("Presentation sampled the authoritative RNG.");
            public override double NextDouble() => throw new InvalidOperationException("Presentation sampled the authoritative RNG.");
        }
    }
}
