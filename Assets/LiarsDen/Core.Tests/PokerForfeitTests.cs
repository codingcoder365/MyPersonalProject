using System;
using System.Linq;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    public sealed class PokerForfeitTests
    {
        static Game NewGame()
        {
            var g = GameEngine.Create(GameMode.Poker, new[] {
                new HumanSeat("A", "a", "a"), new HumanSeat("B", "b", "b"), new HumanSeat("C", "c", "c")
            }, 0, new Random(9), false);
            Advance(g);
            return g;
        }
        static void Advance(Game g)
        { Assert.That(g.Wait, Is.Not.Null); Assert.That(GameEngine.Tick(g, g.Wait.At), Is.True); }
        static void Act(Game g, GameAction action)
        { Assert.That(GameEngine.Act(g, g.Turn, action, g.Now + 1), Is.Null); }

        [TestCase(false, false)] [TestCase(true, false)]
        [TestCase(false, true)] [TestCase(true, true)]
        public void OpponentDepartureResolvesUncontestedHandBeforeSurvivorCanAct(bool coward, bool stageWait)
        {
            var g = NewGame();
            int folded = g.Turn;
            Act(g, coward ? GameAction.Coward() : GameAction.Fold());
            Advance(g);
            int survivor = g.Turn;
            int departed = g.Players.Single(p => p.Alive && p.Pid != folded && p.Pid != survivor).Pid;
            if (stageWait)
            {
                Act(g, GameAction.Call()); Advance(g);
                Assert.That(g.Turn, Is.EqualTo(departed));
                Act(g, GameAction.Call()); Advance(g);
                Assert.That(g.Wait.Kind, Is.EqualTo(WaitKind.Turn));
                Assert.That(g.Turn, Is.EqualTo(survivor));
            }

            Assert.That(GameEngine.Forfeit(g, departed, g.Now + 1), Is.True);
            Assert.That(g.Over, Is.False); // Folded players still live until their public punishment.
            Assert.That(g.Phase, Is.EqualTo(Phase.Busy));
            Assert.That(g.Wait.Kind, Is.EqualTo(WaitKind.Pulls));
            Assert.That(g.Message, Does.Contain(g.Players[survivor].Name + " takes the hand"));
            Assert.That(g.Pulls.Select(p => p.Pid), Is.EqualTo(coward ? new int[0] : new[] { folded }));
            Assert.That(g.Scene, Is.Null); // Uncontested hands do not expose anyone's private cards.
            Assert.That(GameEngine.View(g, -1).Hand, Is.Null);
            Assert.That(GameEngine.Act(g, survivor, GameAction.Fold(), g.Now + 1), Is.EqualTo(Errors.NotYourTurn));
            Assert.That(GameEngine.Act(g, survivor, GameAction.AllIn(), g.Now + 1), Is.EqualTo(Errors.NotYourTurn));
            Advance(g);
            Assert.That(g.Scene == null || g.Scene.Pid != departed, Is.True);
        }

        [Test]
        public void DepartureDuringPublicPullPreservesOtherVictimsPublishedSceneAndWait()
        {
            var g = NewGame();
            int folded = g.Turn;
            Act(g, GameAction.Fold()); Advance(g);
            int winner = g.Turn;
            Act(g, GameAction.Call()); Advance(g);
            int departed = g.Turn;
            Act(g, GameAction.Fold()); Advance(g);
            Assert.That(g.Wait.Kind, Is.EqualTo(WaitKind.Pulls));
            Advance(g);
            Assert.That(g.Scene.Kind, Is.EqualTo(SceneKind.Pull));
            // The existing queue is seat-ordered, so forfeit whichever folded player is not on stage.
            int offStage = g.Scene.Pid == folded ? departed : folded;
            var scene = g.Scene; var wait = g.Wait;
            Assert.That(GameEngine.Forfeit(g, offStage, g.Now + 1), Is.True);
            Assert.That(g.Scene, Is.SameAs(scene));
            Assert.That(g.Wait, Is.SameAs(wait));
            Assert.That(g.Scene.Stage, Is.EqualTo(PullStage.Spin));
            Assert.That(g.Players[winner].Alive, Is.True);
        }
    }
}
