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
    /// <summary>"Learn from the Devil": the guided round runs on the real engine, pauses for the House, and hands back cleanly.</summary>
    public sealed class DevilTutorialTests
    {
        const string ScenePath = "Assets/LiarsDen/Scenes/Solo.unity";
        static readonly Card K = Card.King, Q = Card.Queen, A = Card.Ace, J = Card.Joker;
        TableController controller;
        DevilTutorial tutorial;

        [UnitySetUp]
        public IEnumerator LoadTable()
        {
            yield return SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Single);
            yield return null;
            controller = UnityEngine.Object.FindAnyObjectByType<TableController>();
            Assert.That(controller, Is.Not.Null);
            controller.AutoPlay = false;
            controller.CaptureMoments = false;
            tutorial = controller.Tutorial;
            Assert.That(tutorial, Is.Not.Null, "TableController must build the tutorial host.");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (controller) UnityEngine.Object.Destroy(controller.gameObject);
            yield return null;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isLoaded)
            {
                var empty = SceneManager.CreateScene("TutorialTestCleanup-" + Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator MenuButton_OpensTheLesson_OnlyWhenChosen()
        {
            Assert.That(tutorial.Active, Is.False, "The lesson must never start on its own.");
            var ui = GameObject.Find("UI").transform;
            ui.Find("Menu/Tutorial").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(tutorial.Active, Is.True);
            Assert.That(tutorial.BeatId, Is.EqualTo("intro"));
            Assert.That(tutorial.Gated, Is.True);
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.False);
            Assert.That(ui.Find("Devil Tutorial/Panel/Skip").gameObject.activeSelf, Is.True, "Skip must be on screen from the first beat.");
            var players = controller.Game.Players;
            Assert.That(players.Select(p => p.Name), Is.EqualTo(new[] { "You", "Lucky Lou", "Madame Vex", "Big Tony" }));
        }

        [UnityTest]
        public IEnumerator HonestPath_TeachesTheRound_ThenHandsTheTableToRealBots()
        {
            controller.StartTutorial();
            yield return null;
            var g = controller.Game;
            Assert.That(tutorial.Scripted, Is.True);
            Assert.That(tutorial.BeatId, Is.EqualTo("intro"));

            // The engine's one-second deal delay must stay frozen while the House talks.
            yield return new WaitForSecondsRealtime(1.6f);
            Assert.That(g.Deck, Is.Null, "Nothing may be dealt while a beat waits for Next.");
            Advance();
            Assert.That(tutorial.BeatId, Is.EqualTo("stakes"));
            Advance();

            yield return Until(() => tutorial.BeatId == "table", 5f, "the rigged first deal");
            Assert.That(g.Deck.Table, Is.EqualTo(Card.King));
            Assert.That(g.Players[0].Hand, Is.EqualTo(new[] { K, Q, J, A, K }));
            Assert.That(g.Turn, Is.Zero, "You start the lesson.");
            Assert.That(tutorial.PointingAt, Is.EqualTo(DevilTutorial.Pointer.TableCard));
            Assert.That(GameEngine.View(g, 0).Hand, Is.EqualTo(new[] { K, Q, J, A, K }));
            Advance();
            Assert.That(tutorial.BeatId, Is.EqualTo("hand"));
            Assert.That(tutorial.PointingAt, Is.EqualTo(DevilTutorial.Pointer.Hand));
            Advance();
            Assert.That(tutorial.BeatId, Is.EqualTo("move"));
            Assert.That(tutorial.Gated, Is.False);
            tutorial.OnSelection(2);
            Assert.That(tutorial.PointingAt, Is.EqualTo(DevilTutorial.Pointer.Claim));
            tutorial.OnSelection(0);
            Assert.That(tutorial.PointingAt, Is.EqualTo(DevilTutorial.Pointer.Hand));

            Assert.That(controller.Act(GameAction.Play(0, 4)), Is.Null, "Play the two Kings.");
            yield return Until(() => tutorial.BeatId == "reveal" && tutorial.Gated, 8f, "Lou's call and the reveal");
            Assert.That(g.Scene.Kind, Is.EqualTo(SceneKind.DeckReveal));
            Assert.That(g.Scene.Accused, Is.Zero);
            Assert.That(g.Scene.Caller, Is.EqualTo(1));
            Assert.That(g.Scene.Lied, Is.False);
            yield return new WaitForSecondsRealtime(3.2f); // longer than the engine's 2.8 s reveal
            Assert.That(g.Scene, Is.Not.Null);
            Assert.That(g.Scene.Kind, Is.EqualTo(SceneKind.DeckReveal), "The reveal must hold while the House explains it.");
            Advance();

            yield return Until(() => tutorial.BeatId == "pull" && tutorial.Gated, 6f, "the odds explanation");
            Assert.That(g.Scene.Kind, Is.EqualTo(SceneKind.Pull));
            Assert.That(g.Scene.Pid, Is.EqualTo(1));
            Advance();

            yield return Until(() => tutorial.BeatId == "round2" && tutorial.Gated, 10f, "the rigged second deal");
            Assert.That(g.Players[1].Alive, Is.True, "Nobody dies during the lesson.");
            Assert.That(g.Players[1].Gun.Shots, Is.EqualTo(1));
            Assert.That(g.Deck.Table, Is.EqualTo(Card.Queen));
            Assert.That(g.Players[0].Hand, Is.EqualTo(new[] { Q, K, Q, J, Q }));
            Assert.That(g.Turn, Is.EqualTo(1), "The loser leads the next round.");
            var roundTwo = g.Deck;
            Advance();

            yield return Until(() => tutorial.BeatId == "count" && tutorial.Gated, 12f, "Tony's three-card bluff");
            Assert.That(g.Deck.Last.Pid, Is.EqualTo(3));
            Assert.That(g.Deck.Claims[3], Is.EqualTo(3));
            Assert.That(tutorial.BeatText, Does.Contain("That's 9. Impossible."));
            Advance();
            Assert.That(tutorial.BeatId, Is.EqualTo("call"));
            Assert.That(tutorial.PointingAt, Is.EqualTo(DevilTutorial.Pointer.Liar));

            Assert.That(controller.Act(GameAction.Liar()), Is.Null);
            yield return Until(() => tutorial.BeatId == "reveal" && tutorial.Gated, 8f, "Tony's reveal");
            Assert.That(g.Scene.Accused, Is.EqualTo(3));
            Assert.That(g.Scene.Lied, Is.True);
            Advance();

            yield return Until(() => tutorial.BeatId == "finale" && tutorial.Gated, 12f, "the finale");
            Assert.That(g.Players[3].Alive, Is.True);
            Assert.That(g.Players[3].Gun.Shots, Is.EqualTo(1));
            Assert.That(g.Deck, Is.SameAs(roundTwo), "The finale holds the table before round three.");
            var skip = GameObject.Find("UI").transform.Find("Devil Tutorial/Panel/Skip");
            Assert.That(skip.gameObject.activeSelf, Is.False, "The finale pages offer their own exits.");
            Advance();
            Assert.That(tutorial.BeatId, Is.EqualTo("poker"));
            Advance(); // Keep playing

            Assert.That(tutorial.Active, Is.False);
            AssertHandedToBots(g);
            yield return Until(() => !ReferenceEquals(g.Deck, roundTwo) && g.Deck.Last != null && g.Deck.Last.Pid != 0, 10f, "a real bot to play round three");
            Assert.That(g.Players[0].Hand.Count, Is.EqualTo(5), "Round three is a normal shuffled deal.");
            Assert.That(g.BotFallbacks, Is.Zero);
        }

        [UnityTest]
        public IEnumerator LiePath_CaughtPlayerSurvivesTheLesson_AndLeadsRoundTwo()
        {
            controller.StartTutorial();
            yield return null;
            var g = controller.Game;
            Advance();
            Advance();
            yield return Until(() => tutorial.BeatId == "table", 5f, "the rigged first deal");
            Advance();
            Advance();
            Assert.That(controller.Act(GameAction.Play(1)), Is.Null, "Play the Queen and call it a King.");
            yield return Until(() => tutorial.BeatId == "reveal" && tutorial.Gated, 8f, "Lou's call");
            Assert.That(g.Scene.Lied, Is.True);
            Assert.That(g.Scene.Accused, Is.Zero);
            Advance();
            yield return Until(() => tutorial.BeatId == "pull" && tutorial.Gated, 6f, "your pour");
            Assert.That(g.Scene.Pid, Is.Zero);
            Advance();
            yield return Until(() => tutorial.BeatId == "round2" && tutorial.Gated, 10f, "round two");
            Assert.That(g.Players[0].Alive, Is.True);
            Assert.That(g.Players[0].Gun.Shots, Is.EqualTo(1));
            Assert.That(g.Turn, Is.Zero);
            Advance();
            Assert.That(tutorial.BeatId, Is.EqualTo("lead"));
            Assert.That(tutorial.PointingAt, Is.EqualTo(DevilTutorial.Pointer.Hand));

            tutorial.Skip();
            Assert.That(tutorial.Active, Is.False);
            AssertHandedToBots(g);
        }

        [UnityTest]
        public IEnumerator SkipAtIntro_PlaysANormalGameWithRealBots()
        {
            controller.StartTutorial();
            yield return null;
            var g = controller.Game;
            tutorial.Skip();
            Assert.That(tutorial.Active, Is.False);
            AssertHandedToBots(g);
            yield return Until(() => g.Deck != null && g.Phase == Phase.Turn, 5f, "the first deal");
            Assert.That(g.Players.All(p => p.Hand.Count == 5), Is.True);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(GameObject.Find("UI").transform.Find("Devil Tutorial/Input Blocker").gameObject.activeSelf, Is.False);
            Assert.That(controller.Game, Is.SameAs(g));
        }

        [UnityTest]
        public IEnumerator LeavingOrStartingAnotherGame_EndsTheLessonSilently()
        {
            controller.StartTutorial();
            yield return null;
            Assert.That(tutorial.Active, Is.True);
            controller.StartGame(GameMode.Deck);
            yield return null;
            Assert.That(tutorial.Active, Is.False);
            Assert.That(controller.Game.Players.Skip(1).All(p => !p.Human), Is.True, "A normal solo game has normal bots.");

            controller.StartTutorial();
            yield return null;
            Assert.That(tutorial.Active, Is.True);
            var leave = GameObject.Find("UI").GetComponentsInChildren<Button>().First(b => b.name == "Leave");
            leave.onClick.Invoke();
            yield return null;
            Assert.That(tutorial.Active, Is.False);
            Assert.That(controller.Game, Is.Null);
            Assert.That(GameObject.Find("UI").transform.Find("Menu").gameObject.activeInHierarchy, Is.True);
        }

        static void AssertHandedToBots(Game g)
        {
            for (int seat = 1; seat < 4; seat++)
            {
                var p = g.Players[seat];
                Assert.That(p.Human, Is.False, p.Name);
                Assert.That(p.Name, Is.EqualTo(Content.Bots[seat - 1].Name), "Botify's robot suffix must be removed.");
                Assert.That(p.Lines, Is.SameAs(Content.Bots[seat - 1].Lines));
                Assert.That(p.Bluff, Is.EqualTo(Content.Bots[seat - 1].Bluff));
            }
            Assert.That(g.Players[0].Human, Is.True);
            foreach (var p in g.Players)
            {
                Assert.That(p.Alive, Is.True, p.Name);
                Assert.That(p.Gun.Bullet, Is.InRange(p.Gun.Shots, 5), p.Name + " must have a live chamber still to come.");
            }
        }

        void Advance()
        {
            int guard = 0;
            while (tutorial.Typing && guard++ < 4) tutorial.Next();
            tutorial.Next();
        }

        static IEnumerator Until(Func<bool> condition, float timeout, string what)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Timed out waiting for " + what + ".");
                yield return null;
            }
        }
    }
}
