using System;
using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class RoomInteractionPlayModeTests
    {
        const string ScenePath = "Assets/LiarsDen/Scenes/Solo.unity";
        TableController controller;
        CasinoAtmosphere room;
        AdaptiveMusic music;
        GameView view;
        int oldJukebox;
        Ray bellRay, diceRay, jukeboxRay;

        [UnitySetUp]
        public IEnumerator Create()
        {
            oldJukebox = PlayerPrefs.GetInt("racket.jukebox", 1);
            yield return SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Single);
            yield return null;
            controller = UnityEngine.Object.FindAnyObjectByType<TableController>();
            controller.AutoPlay = controller.CaptureMoments = false;
            controller.StartGame(GameMode.Deck);
            yield return null;
            controller.enabled = false; // Isolate cosmetics from the authoritative scheduled deal.
            room = UnityEngine.Object.FindAnyObjectByType<CasinoAtmosphere>();
            music = controller.GetComponent<AdaptiveMusic>();
            view = GameEngine.View(controller.Game, -1); view.Scene = null; view.Over = false;
            room.Apply(view);
            Physics.SyncTransforms();
            bellRay = HitRay("Service bell - click for bad advice");
            diceRay = HitRay("Lucky dice - click to tempt fate");
            jukeboxRay = HitRay("Salvaged Jukebox");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            PlayerPrefs.SetInt("racket.jukebox", oldJukebox);
            if (controller) UnityEngine.Object.Destroy(controller.gameObject);
            yield return null;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(SceneManager.CreateScene("RoomPolishCleanup-" + Guid.NewGuid().ToString("N")));
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator JukeboxOwnsItsIndicator_AndNeverDimsTheImportedPendantBulb()
        {
            var bulbs = room.GetComponentsInChildren<Renderer>()
                .SelectMany(renderer => renderer.sharedMaterials)
                .Where(material => material && material.name.Contains("CP_GlowAmber"))
                .Distinct().ToArray();
            Assert.That(bulbs.Length, Is.GreaterThan(0), "Use the actual imported pendant materials.");
            var colors = bulbs.Select(material => material.color).ToArray();
            var indicator = GameObject.Find("Jukebox amber indicator").GetComponent<Renderer>();
            Assert.That(indicator.transform.parent.name, Is.EqualTo("Salvaged Jukebox"));
            Assert.That(bulbs.Contains(indicator.sharedMaterial), Is.False);
            music.SetJukeboxEnabled(true);
            yield return null;
            float lit = indicator.sharedMaterial.color.grayscale;
            Assert.That(room.TryToggleJukebox(jukeboxRay), Is.True);
            yield return null;
            Assert.That(music.JukeboxEnabled, Is.False);
            Assert.That(indicator.sharedMaterial.color.grayscale, Is.LessThan(lit * .5f));
            for (int i = 0; i < bulbs.Length; i++) Assert.That(bulbs[i].color, Is.EqualTo(colors[i]));
            Assert.That(room.TryToggleJukebox(jukeboxRay), Is.True);
            yield return null;
            Assert.That(indicator.sharedMaterial.color.grayscale, Is.GreaterThan(lit * .9f));
            for (int i = 0; i < bulbs.Length; i++) Assert.That(bulbs[i].color, Is.EqualTo(colors[i]));
        }

        [UnityTest]
        public IEnumerator PublicScenesSuppressToys_AndHintsNeverReplaceActionErrors()
        {
            var hud = UnityEngine.Object.FindAnyObjectByType<Hud>();
            hud.Toast("Wait for your turn.");
            string error = GameObject.Find("UI").transform.Find("HUD/Toast/Text").GetComponent<Text>().text;
            int version = controller.Game.Version;
            Assert.That(room.TryRingBell(bellRay), Is.True);
            var hint = GameObject.Find("UI").transform.Find("Room interaction hint").GetComponent<Text>();
            Assert.That(hint.text, Does.Contain("The House:"));
            Assert.That(hint.raycastTarget, Is.False);
            Assert.That(hint.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(GameObject.Find("UI").transform.Find("HUD/Toast/Text").GetComponent<Text>().text, Is.EqualTo(error));
            var toy = controller.GetComponents<AudioSource>().Single(source => source.clip && source.clip.name == "sfx_service_bell");
            foreach (var kind in new[] { SceneKind.DeckReveal, SceneKind.Showdown, SceneKind.Pull })
            {
                view.Scene = new LiarsDen.Core.Scene { Id = 10, Kind = kind, Stage = PullStage.Spin };
                room.Apply(view);
                AssertBlocked();
                Assert.That(toy.isPlaying, Is.False, "A scheduled public scene also stops an old toy tail.");
                Assert.That(hint.GetComponent<CanvasGroup>().alpha, Is.Zero);
            }
            view.Scene.Stage = PullStage.Result; room.Apply(view); AssertBlocked();
            view.Scene = null; view.Over = true; room.Apply(view); AssertBlocked();
            view.Over = false; room.Apply(view);
            Assert.That(room.ToysAvailable, Is.True);
            Assert.That(room.TryRollDice(diceRay), Is.True);
            Assert.That(controller.Game.Version, Is.EqualTo(version), "Room interactions cannot touch rules state.");
            yield return null;
        }

        void AssertBlocked()
        {
            bool playing = music.JukeboxEnabled;
            Assert.That(room.ToysAvailable, Is.False);
            Assert.That(room.TryRingBell(bellRay), Is.False);
            Assert.That(room.TryRollDice(diceRay), Is.False);
            Assert.That(room.TryToggleJukebox(jukeboxRay), Is.False);
            Assert.That(music.JukeboxEnabled, Is.EqualTo(playing));
        }
        static Ray HitRay(string name)
        {
            var collider = GameObject.Find(name).GetComponent<Collider>();
            var center = collider.bounds.center;
            return Camera.main.ScreenPointToRay(Camera.main.WorldToScreenPoint(center));
        }
    }
}
