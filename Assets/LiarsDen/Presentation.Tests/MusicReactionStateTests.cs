using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    public sealed class MusicReactionStateTests
    {
        [TestCase(SceneKind.DeckReveal)]
        [TestCase(SceneKind.Showdown)]
        public void PublicRevealSelectsTenseEvenBelowTheOldDangerThreshold(SceneKind kind)
        {
            var score = new MusicReactionState(); var view = View();
            score.Observe(view, .10f, 0);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.AfterHours));
            view.Scene = new Scene { Kind = kind, Id = 1 };
            score.Observe(view, .64f, .1);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.HeldBreath), "A reveal must not wait for .66 risk or an eight-second dwell.");
        }

        [Test]
        public void DeckAccusationChangesMusicBeforeTheRevealButPokerCallDoesNot()
        {
            var score = new MusicReactionState(); var view = View();
            view.Phase = Phase.Busy; view.Fx = new FxEvent { Kind = FxKind.Call, N = 1 };
            score.Observe(view, .10f, 0);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.HeldBreath));
            Assert.That(score.Context, Is.EqualTo(MusicContext.Accusation));
            score.Observe(null, 0, 1);
            view.Mode = GameMode.Poker; view.Poker = new PokerView { AllIn = -1 };
            score.Observe(view, .17f, 2); score.Advance(8);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.AfterHours));
        }

        [TestCase(PullStage.Spin)]
        [TestCase(PullStage.Result)]
        public void JoiningDuringAPublicPullStartsTheTenseArrangement(PullStage stage)
        {
            var score = new MusicReactionState(); var view = View();
            view.Scene = new Scene { Kind = SceneKind.Pull, Stage = stage, Id = 1 };
            score.Observe(view, stage == PullStage.Spin ? .87f : .08f, 10);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.HeldBreath));
            Assert.That(score.Context, Is.EqualTo(stage == PullStage.Spin ? MusicContext.Pull : MusicContext.Aftermath));
        }

        [TestCase(3, 4)]
        public void VisibleDeckWearAndFinalDuelEscalateWithoutNeedingExtremeDanger(int shots, int alive)
        {
            var score = new MusicReactionState(); var view = View();
            view.Players[0].Shots = shots;
            for (int i = alive; i < 4; ++i) view.Players[i].Alive = false;
            score.Observe(view, shots > 0 ? .216f : .30f, 0);
            score.Advance(.64);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.AfterHours), "A short risk change should not jerk the song.");
            score.Advance(.66);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.HeldBreath));
            Assert.That(score.Context, Is.EqualTo(MusicContext.RisingStakes));
        }

        [Test]
        public void PokerAllInAndSustainedPublicRiskEscalateButShortSpikesDoNot()
        {
            var score = new MusicReactionState(); var view = View();
            view.Mode = GameMode.Poker; view.Poker = new PokerView { AllIn = -1 };
            score.Observe(view, .46f, 0);
            score.Observe(view, .17f, .4); score.Advance(1);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.AfterHours));
            view.Poker.AllIn = 2; score.Observe(view, .17f, 2); score.Advance(2.66);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.HeldBreath));
            score.Observe(null, 0, 3); view.Poker.AllIn = -1;
            score.Observe(view, .46f, 4); score.Advance(4.66);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.HeldBreath));
        }

        [Test]
        public void RecoveryWaitsForCalmAndKeepsTheTenseTrackWhenPublicRiskRemains()
        {
            var score = new MusicReactionState(); var view = View();
            view.Scene = new Scene { Kind = SceneKind.DeckReveal, Id = 1 }; score.Observe(view, .64f, 0);
            view.Scene = new Scene { Kind = SceneKind.Pull, Stage = PullStage.Spin, Id = 2 }; score.Observe(view, .87f, 1);
            view.Scene.Stage = PullStage.Result; score.Observe(view, .08f, 3);
            view.Scene = null; score.Observe(view, .1f, 4);
            score.Advance(6.9); Assert.That(score.Theme, Is.EqualTo(MusicTheme.HeldBreath));
            score.Advance(7.01); Assert.That(score.Theme, Is.EqualTo(MusicTheme.AfterHours));

            view.Scene = new Scene { Kind = SceneKind.Pull, Stage = PullStage.Spin, Id = 3 }; score.Observe(view, .87f, 10);
            view.Scene.Stage = PullStage.Result; view.Players[0].Shots = 3; score.Observe(view, .09f, 12);
            view.Scene = null; score.Observe(view, .216f, 14); score.Advance(60);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.HeldBreath), "A public one-in-three chamber remains tense after the gag.");
        }

        [Test]
        public void MidRiskSnapshotsDoNotThrashAndRepeatedCalmSnapshotsDoNotPostponeRecovery()
        {
            var score = new MusicReactionState(); var view = View();
            score.Observe(view, .5f, 0); score.Advance(.7);
            for (int i = 1; i < 30; ++i)
            {
                score.Observe(view, i % 2 == 0 ? .32f : .39f, i);
                Assert.That(score.Theme, Is.EqualTo(MusicTheme.HeldBreath));
            }
            score.Observe(view, .1f, 30);
            for (int i = 1; i < 30; ++i) score.Observe(view, .1f, 30 + i * .1);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.HeldBreath));
            score.Advance(33.01);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.AfterHours));
        }

        [Test]
        public void SpinThemeCannotDisclosePredeterminedOutcomeOrPrivateHand()
        {
            var a = new MusicReactionState(); var b = new MusicReactionState();
            var plain = View(); var secretChanged = View();
            plain.Scene = new Scene { Id = 7, Kind = SceneKind.Pull, Stage = PullStage.Spin, Dead = false, Jam = false, Line = "" };
            secretChanged.Scene = new Scene { Id = 7, Kind = SceneKind.Pull, Stage = PullStage.Spin, Dead = true, Jam = true, Line = "unrevealed", Lied = true,
                Truth = new List<bool> { false }, Cards = new List<Card> { Card.Joker } };
            plain.Hand = new List<Card> { Card.King }; secretChanged.Hand = new List<Card> { Card.Queen, Card.Ace };
            for (int i = 0; i < 40; ++i)
            {
                a.Observe(plain, .87f, i * .1); b.Observe(secretChanged, .87f, i * .1);
                Assert.That(b.Theme, Is.EqualTo(a.Theme)); Assert.That(b.Context, Is.EqualTo(a.Context));
            }
        }

        [Test]
        public void MenuAndNewGameDiscardThePreviousDangerHold()
        {
            var score = new MusicReactionState(); var view = View();
            view.Scene = new Scene { Kind = SceneKind.Pull, Stage = PullStage.Spin };
            score.Observe(view, .87f, 0);
            score.Observe(null, 0, .1);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.Menu));
            score.Observe(View(), .1f, .2); score.Advance(.3);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.AfterHours));
            view.Over = true; score.Observe(view, .99f, .4);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.Resolution));
            score.Advance(60);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.Resolution), "The result screen keeps its ending arrangement.");
            Assert.That(score.Context, Is.EqualTo(MusicContext.Resolution));
            score.Observe(null, 0, 61);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.Menu));
        }

        [Test]
        public void ResolutionUsesOnlyThePublicOverFlag_AndDoesNotChooseWinnerOrOutcomeMusic()
        {
            var a = new MusicReactionState(); var b = new MusicReactionState();
            var first = View(); var second = View(); first.Over = second.Over = true;
            first.Result = new GameResult { Winner = 0 }; second.Result = new GameResult { Winner = 3 };
            first.Hand = new List<Card> { Card.Ace }; second.Hand = new List<Card> { Card.Joker };
            second.Scene = new Scene { Kind = SceneKind.Pull, Stage = PullStage.Result, Dead = true, Jam = true };
            a.Observe(first, 0, 1); b.Observe(second, 1, 1);
            Assert.That(a.Theme, Is.EqualTo(MusicTheme.Resolution));
            Assert.That(b.Theme, Is.EqualTo(a.Theme)); Assert.That(b.Context, Is.EqualTo(a.Context));
            second.Over = false; second.Scene = null; b.Observe(second, .1f, 2);
            Assert.That(b.Theme, Is.EqualTo(MusicTheme.AfterHours), "A new game starts without a stale resolution hold.");
        }

        static GameView View()
        {
            var view = new GameView { Mode = GameMode.Deck, Phase = Phase.Turn, Players = new PlayerView[4] };
            for (int i = 0; i < 4; ++i) view.Players[i] = new PlayerView { Pid = i, Alive = true };
            return view;
        }
    }
}
