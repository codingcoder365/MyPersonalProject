using System;
using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    public sealed class DealerShadowCueTests
    {
        static GameView Deal(int n, GameMode mode = GameMode.Deck, int stage = 0) => new GameView
        {
            Mode = mode, Phase = Phase.Turn, Fx = new FxEvent { Kind = FxKind.Deal, N = n },
            Deck = mode == GameMode.Deck ? new DeckView() : null,
            Poker = mode == GameMode.Poker ? new PokerView { Stage = stage } : null
        };

        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void ActualInitialGameViewPrimesBeforeAutomaticDeal(GameMode mode)
        {
            var game = GameEngine.Create(mode, new[] { new HumanSeat { Name = "Tester", Emoji = "raccoon" } }, 0, new Random(12));
            var cue = new DealerShadowCue();
            Assert.That(cue.Observe(GameEngine.View(game, -1)), Is.False);
            Assert.That(game.Fx, Is.Null);
            GameEngine.Tick(game, game.Wait.At);
            var deal = GameEngine.View(game, -1);
            Assert.That(deal.Fx.Kind, Is.EqualTo(FxKind.Deal));
            Assert.That(cue.Observe(deal), Is.True);
            Assert.That(cue.Observe(deal), Is.False);
        }

        [Test]
        public void LateJoinBaselineNeverReplaysAnAlreadyFinishedDeal()
        {
            var cue = new DealerShadowCue();
            Assert.That(cue.Observe(Deal(17)), Is.False);
            var same = Deal(17); same.Version = 99;
            Assert.That(cue.Observe(same), Is.False);
            Assert.That(cue.Observe(Deal(18)), Is.True);
            Assert.That(cue.Observe(Deal(16)), Is.False);
        }

        [Test]
        public void PokerCommunityCardDealsDoNotSummonTheHouse()
        {
            var cue = new DealerShadowCue();
            cue.Observe(new GameView { Mode = GameMode.Poker });
            Assert.That(cue.Observe(Deal(1, GameMode.Poker)), Is.True);
            for (int stage = 1; stage <= 3; stage++)
                Assert.That(cue.Observe(Deal(stage + 1, GameMode.Poker, stage)), Is.False);
            Assert.That(cue.Observe(Deal(5, GameMode.Poker)), Is.True);
        }

        [Test]
        public void SceneOrGameOverConsumesCueWithoutStartingAFlourish()
        {
            var cue = new DealerShadowCue(); cue.Observe(new GameView());
            var blocked = Deal(1); blocked.Scene = new Scene { Kind = SceneKind.Pull, Stage = PullStage.Spin };
            Assert.That(cue.Observe(blocked), Is.False);
            blocked.Scene = null;
            Assert.That(cue.Observe(blocked), Is.False);
            blocked = Deal(2); blocked.Over = true;
            Assert.That(cue.Observe(blocked), Is.False);
            blocked = Deal(3); blocked.Fx.Kind = FxKind.Card;
            Assert.That(cue.Observe(blocked), Is.False);
            Assert.That(cue.Observe(Deal(4)), Is.True);
        }

        [Test]
        public void PrivateHandAndViewerIdentityCannotAffectCue()
        {
            var spectator = new DealerShadowCue(); var player = new DealerShadowCue();
            spectator.Observe(new GameView()); player.Observe(new GameView());
            var publicView = Deal(1); publicView.Me = -1;
            var seatedView = Deal(1); seatedView.Me = 2;
            seatedView.Hand = new List<Card> { Card.Ace, Card.Joker }; seatedView.MyTurn = true;
            Assert.That(player.Observe(seatedView), Is.EqualTo(spectator.Observe(publicView)));
            seatedView.Hand.Clear(); seatedView.Version++;
            Assert.That(player.Observe(seatedView), Is.False);
        }

        [Test]
        public void ClearOrMenuResetsWithoutReplayingFirstSnapshot()
        {
            var cue = new DealerShadowCue(); cue.Observe(new GameView());
            Assert.That(cue.Observe(Deal(51)), Is.True);
            cue.Reset();
            Assert.That(cue.Observe(Deal(51)), Is.False);
            Assert.That(cue.Observe(null), Is.False);
            Assert.That(cue.Observe(new GameView()), Is.False);
            Assert.That(cue.Observe(Deal(1)), Is.True);
        }
    }
}
