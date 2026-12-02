using System;
using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>One shared service tray, driven by public player counters and public pull stages.</summary>
    public sealed class ShotTraysPlayModeTests
    {
        const string ScenePath = "Assets/LiarsDen/Scenes/Solo.unity";
        TableController controller;
        PunishmentStyle originalStyle;
        float originalScale;

        [UnitySetUp]
        public IEnumerator Load()
        {
            originalStyle = PunishmentSettings.Style;
            originalScale = ShotTrays.TimeScale;
            ShotTrays.TimeScale = 1;
            PunishmentSettings.SetStyle(PunishmentStyle.Moonshine);
            yield return SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Single);
            yield return null;
            controller = UnityEngine.Object.FindAnyObjectByType<TableController>();
            Assert.That(controller, Is.Not.Null);
            controller.AutoPlay = false;
            controller.CaptureMoments = false;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            PunishmentSettings.SetStyle(originalStyle);
            ShotTrays.TimeScale = originalScale;
            if (controller) UnityEngine.Object.Destroy(controller.gameObject);
            yield return null;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isLoaded)
            {
                var empty = SceneManager.CreateScene("SharedTrayCleanup-" + Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator OneSharedSetGetsOnePublicSpike_ThenRippleDisappearsBeforePlay()
        {
            controller.StartGame(GameMode.Deck);
            yield return null;
            controller.enabled = false;
            var trays = controller.ShotTrays;
            int version = controller.Game.Version;
            long time = controller.Game.Now;
            Assert.That(trays.Showing, Is.True);
            Assert.That(trays.IntroPlaying, Is.True);
            AssertOneSet(trays);
            Assert.That(trays.Devil.HasModel, Is.True);
            Assert.That(UnityEngine.Object.FindAnyObjectByType<MoonshineView>().DrinkFromGlass, Is.True);
            yield return Until(() => trays.Ripple.Playing, "one visible green ripple should follow the public poison drop");
            Assert.That(trays.SpikesLanded, Is.EqualTo(1));
            yield return Until(() => !trays.IntroPlaying, "the ripple and one shared shuffle should finish");
            Assert.That(trays.Ripple.Playing, Is.False);
            Assert.That(trays.SpikesLanded, Is.EqualTo(1), "Only one set is spiked, not one per player.");
            Assert.That(trays.Devil.Busy, Is.False);
            Assert.That(trays.ServingHand.Visible, Is.False);
            Assert.That(trays.DisplayedFullGlasses, Is.EqualTo(6));
            Assert.That(trays.GlassModels.All(r => r.Tint == Color.white), Is.True,
                "No permanent green mark may reveal the theatrical poisoned glass after shuffling.");
            Assert.That(controller.Game.Version, Is.EqualTo(version));
            Assert.That(controller.Game.Now, Is.EqualTo(time), "Intro and shuffle are presentation only.");
            AssertOneSet(trays);
        }

        [UnityTest]
        public IEnumerator SharedTrayPassesAndReturns_WithIndependentPublicCountsForEachDrinker()
        {
            controller.StartGame(GameMode.Deck);
            yield return null;
            controller.enabled = false;
            var trays = controller.ShotTrays;
            var view = Fresh(1000);
            view.Players[0].Shots = 2;
            view.Players[1].Shots = 1; // A late connection; no introductory poison replay.
            object token = new object();
            bool wanted = true;
            trays.ViewSource = () => view;
            trays.TableToken = () => token;
            trays.Wanted = () => wanted;
            yield return null;
            Assert.That(trays.IntroPlaying, Is.False);
            AssertOneSet(trays);

            view = Copy(view, 1001);
            view.Scene = Pull(77, 1, PullStage.Spin, true);
            view.Scene.Jam = true; view.Scene.Line = "not public yet";
            yield return Until(() => trays.ServingHand.Visible && trays.Serving, "the Devil should push the shared tray toward this drinker");
            Assert.That(trays.ServedSeat, Is.EqualTo(1));
            Assert.That(trays.DisplayedEmptyGlasses, Is.EqualTo(1));
            Assert.That(trays.ResultPoisonVisible, Is.False, "Hidden result fields cannot mark a glass during Spin.");
            AssertNoWeapon(trays.ServingHand);
            yield return Until(() => !trays.Serving, "outbound pass should settle");
            Assert.That(trays.ServingHand.Visible, Is.False);
            yield return Until(() => trays.Drinking, "one shot should be picked after delivery");
            var actor = GameObject.Find("Seat1").GetComponentInChildren<CharacterView>();
            yield return Until(() => trays.DrinkPosition.HasValue &&
                Vector3.Distance(trays.DrinkPosition.Value, actor.Head) < .45f, "the shot should reach the public drinker's mouth");
            Assert.That(trays.ResultPoisonVisible, Is.False);

            view = Copy(view, 1002);
            view.Players[1].Shots = 2;
            view.Scene = Pull(77, 1, PullStage.Result, false);
            yield return Until(() => trays.Returning && trays.ServingHand.Visible, "the House should take back the shared tray");
            yield return Until(() => !trays.Returning && !trays.Drinking, "return should settle");
            Assert.That(Vector3.Distance(trays.TrayPosition, trays.HomePosition), Is.LessThan(.01f));
            Assert.That(trays.ServingHand.Visible, Is.False);
            Assert.That(trays.EmptyGlasses(1), Is.EqualTo(2));
            Assert.That(trays.DisplayedEmptyGlasses, Is.EqualTo(2));
            Assert.That(trays.DisplayedFullGlasses, Is.EqualTo(4));
            Assert.That(trays.EmptyGlasses(0), Is.EqualTo(2), "Another player's counter was not consumed by the shared prop.");

            view = Copy(view, 1003);
            view.Scene = Pull(78, 2, PullStage.Spin, false);
            yield return Until(() => trays.Serving && trays.ServedSeat == 2, "same tray should serve another player");
            Assert.That(trays.DisplayedEmptyGlasses, Is.Zero);
            Assert.That(trays.DisplayedFullGlasses, Is.EqualTo(6));
            yield return Until(() => trays.Drinking, "second player's shot");
            view = Copy(view, 1004);
            view.Players[2].Alive = false;
            view.Scene = Pull(78, 2, PullStage.Result, true);
            yield return Until(() => trays.ResultPoisonVisible, "only the public result marks this drink poisoned");
            yield return Until(() => !trays.Drinking && !trays.Returning, "the shared tray survives a drinker's elimination");
            AssertOneSet(trays);
            Assert.That(trays.FullGlasses(1), Is.EqualTo(4));

            view = Copy(view, 1005);
            view.Scene = Pull(79, 1, PullStage.Spin, false);
            yield return Until(() => trays.ServingHand.Visible && trays.Serving, "return to the previous player");
            Assert.That(trays.DisplayedEmptyGlasses, Is.EqualTo(2), "Returning to a player restores their two public empties.");
            Assert.That(trays.DisplayedFullGlasses, Is.EqualTo(4));
            wanted = false;
            yield return null;
            Assert.That(trays.Showing, Is.False);
            Assert.That(trays.VisibleTrays, Is.Zero);
            Assert.That(trays.ServingHand.Visible, Is.False);
            Assert.That(trays.Devil.Busy, Is.False);
            Assert.That(trays.Ripple.Playing, Is.False);
            Assert.That(trays.SpikesLanded, Is.Zero, "Joining an ongoing table never respikes each served player's set.");
        }

        [UnityTest]
        public IEnumerator LatePublicResultAndRematch_DoNotReplayOrRetainOldGlassState()
        {
            controller.StartGame(GameMode.Deck);
            yield return null;
            controller.enabled = false;
            var trays = controller.ShotTrays;
            var view = Fresh(500);
            view.Players[3].Shots = 3;
            view.Scene = Pull(90, 3, PullStage.Result, false);
            object token = new object();
            trays.ViewSource = () => view;
            trays.TableToken = () => token;
            trays.Wanted = () => true;
            yield return null;
            Assert.That(trays.IntroPlaying, Is.False);
            Assert.That(trays.ServingHand.Visible, Is.False, "Late result begins at its public seat without a phantom hand pass.");
            yield return Until(() => !trays.Drinking && !trays.Returning, "late clean result should settle");
            Assert.That(trays.DisplayedEmptyGlasses, Is.EqualTo(3));
            Assert.That(trays.DisplayedFullGlasses, Is.EqualTo(3));
            view = Copy(view, 501);
            yield return Observe(.4f, () => Assert.That(trays.Drinking, Is.False, "Repeated result cannot consume another glass."));
            token = new object();
            view = Fresh(0);
            yield return null;
            Assert.That(trays.IntroPlaying, Is.True);
            Assert.That(trays.DisplayedEmptyGlasses, Is.Zero);
            Assert.That(trays.DisplayedFullGlasses, Is.EqualTo(6));
            Assert.That(trays.ServedSeat, Is.EqualTo(-1));
            yield return Until(() => !trays.IntroPlaying, "new match gets exactly one fresh intro");
            Assert.That(trays.SpikesLanded, Is.EqualTo(1));
            AssertOneSet(trays);
        }

        [UnityTest]
        public IEnumerator RevolverHouseRuleAndPoker_HaveNoSharedTray()
        {
            PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
            controller.StartGame(GameMode.Deck);
            yield return null; yield return null;
            Assert.That(controller.ShotTrays.Showing, Is.False);
            PunishmentSettings.SetStyle(PunishmentStyle.Moonshine);
            controller.StartGame(GameMode.Poker);
            yield return null; yield return null;
            Assert.That(controller.ShotTrays.Showing, Is.False);
            controller.StartGame(GameMode.Deck);
            yield return null; yield return null;
            AssertOneSet(controller.ShotTrays);
        }

        static void AssertOneSet(ShotTrays trays)
        {
            Assert.That(trays.VisibleTrays, Is.EqualTo(1));
            Assert.That(trays.GlassModels.Count, Is.EqualTo(6));
            Assert.That(trays.GlassModels.All(g => g.HasModel), Is.True, "Every serving glass needs the imported shell and both liquid meshes.");
            Assert.That(trays.GlassModels.All(g => g.Shell.sharedMaterials.All(m => m.shader.name == "TheRacket/HouseGlass")), Is.True);
            Assert.That(trays.GlassModels.All(g => g.GetComponentsInChildren<SpriteRenderer>().Length == 0), Is.True, "World glasses must not retain flat card-like sprites.");
            Assert.That(trays.GlassRenderers.Count, Is.EqualTo(6));
            Assert.That(trays.GlassRenderers.Count(r => r && r.gameObject.activeInHierarchy), Is.EqualTo(6));
            Assert.That(trays.GetComponentsInChildren<MeshFilter>().Count(m => m.name == "Shared serving plank"), Is.EqualTo(1));
        }
        static void AssertNoWeapon(DealerTrayHand hand)
        {
            foreach (var child in hand.GetComponentsInChildren<Transform>(true))
            {
                string name = child.name.ToLowerInvariant();
                foreach (string forbidden in new[] { "barrel", "cylinder", "trigger", "vial", "revolver" })
                    Assert.That(name, Does.Not.Contain(forbidden), "The serving hand must contain only the original hand mesh.");
            }
        }
        static LiarsDen.Core.Scene Pull(int id, int seat, PullStage stage, bool dead)
            => new LiarsDen.Core.Scene { Id = id, Pid = seat, Kind = SceneKind.Pull, Stage = stage, Dead = dead, Odds = "public odds" };
        static GameView Fresh(int version)
        {
            var view = new GameView { Mode = GameMode.Deck, Version = version, Me = 0, Players = new PlayerView[4] };
            for (int i = 0; i < 4; i++) view.Players[i] = new PlayerView { Pid = i, Alive = true, Name = "Player " + i };
            return view;
        }
        static GameView Copy(GameView v, int version)
        {
            var copy = Fresh(version); copy.Mode = v.Mode; copy.Me = v.Me; copy.Scene = v.Scene;
            for (int i = 0; i < 4; i++)
                copy.Players[i] = new PlayerView { Pid = i, Alive = v.Players[i].Alive, Name = v.Players[i].Name, Shots = v.Players[i].Shots };
            return copy;
        }
        static IEnumerator Until(Func<bool> ready, string message)
        {
            float deadline = Time.realtimeSinceStartup + 30, start = ShotTrays.Now;
            while (!ready())
            {
                Assert.That(ShotTrays.Now - start, Is.LessThan(9), message);
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), message);
                yield return null;
            }
        }
        static IEnumerator Observe(float seconds, Action assertion)
        {
            float deadline = Time.realtimeSinceStartup + 30, start = ShotTrays.Now;
            do
            {
                assertion();
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
                yield return null;
            } while (ShotTrays.Now - start < seconds);
            assertion();
        }
    }
}
