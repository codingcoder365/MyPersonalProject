using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    public sealed class LastCallMusicTests
    {
        [TestCase(4, 1, 0, false)]
        [TestCase(4, 2, 0, true)]
        [TestCase(3, 1, 0, false)]
        [TestCase(3, 2, 0, true)]
        [TestCase(2, 0, 2, false)]
        [TestCase(2, 0, 3, true)]
        [TestCase(4, 0, 3, false)]
        public void FinaleUsesOriginalParticipatingField_AndExactPublicThreshold(int started, int dead, int shots, bool expected)
        {
            var score = new MusicReactionState(); var view = View(started);
            score.Observe(view, .1f, 0);
            for (int i = started - dead; i < started; i++) view.Players[i].Alive = false;
            view.Players[0].Shots = shots;
            // Empty slots deliberately contain unusable stale values; neither counts nor wear may include them.
            for (int i = started; i < 4; i++) view.Players[i].Shots = 5;
            score.Observe(view, .1f, 1); score.Advance(2);
            Assert.That(score.StartingPlayers, Is.EqualTo(started));
            Assert.That(score.FinaleReached, Is.EqualTo(expected));
            Assert.That(score.Theme == MusicTheme.LastCall, Is.EqualTo(expected));
        }

        [Test]
        public void PublicSpectaclesTemporarilyInterruptFinale_ThenReturnWithoutThrashingOrReadingFutureOutcome()
        {
            var a = new MusicReactionState(); var b = new MusicReactionState();
            var plain = View(2); var hidden = View(2);
            plain.Players[0].Shots = hidden.Players[0].Shots = 3;
            a.Observe(plain, .1f, 0); b.Observe(hidden, .1f, 0);
            Assert.That(a.Theme, Is.EqualTo(MusicTheme.LastCall));
            plain.Scene = new Scene { Id = 7, Kind = SceneKind.Pull, Stage = PullStage.Spin };
            hidden.Scene = new Scene { Id = 7, Kind = SceneKind.Pull, Stage = PullStage.Spin, Dead = true, Jam = true,
                Lied = true, Truth = new List<bool> { false }, Cards = new List<Card> { Card.Joker }, Line = "future" };
            hidden.Hand = new List<Card> { Card.Ace, Card.Queen };
            a.Observe(plain, .87f, 1); b.Observe(hidden, .87f, 1);
            Assert.That(a.Theme, Is.EqualTo(MusicTheme.HeldBreath));
            Assert.That(b.Theme, Is.EqualTo(a.Theme)); Assert.That(b.Context, Is.EqualTo(a.Context));
            plain.Scene = hidden.Scene = null;
            a.Observe(plain, .1f, 2); b.Observe(hidden, .1f, 2);
            a.Advance(3.39); Assert.That(a.Theme, Is.EqualTo(MusicTheme.HeldBreath));
            a.Advance(3.41); b.Advance(3.41);
            Assert.That(a.Theme, Is.EqualTo(MusicTheme.LastCall)); Assert.That(b.Theme, Is.EqualTo(a.Theme));
            for (int i = 4; i < 20; i++) { a.Observe(plain, i % 2 == 0 ? .1f : .8f, i); Assert.That(a.Theme, Is.EqualTo(MusicTheme.LastCall)); }
        }

        [Test]
        public void LateJoinCountsEliminatedSeats_MenuAndGameOverResetTheFinale_PokerDoesNotReadDeckShots()
        {
            var score = new MusicReactionState(); var view = View(4);
            view.Players[2].Alive = view.Players[3].Alive = false;
            score.Observe(view, .3f, 10);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.LastCall));
            view.Over = true; score.Observe(view, 1, 11);
            Assert.That(score.Theme, Is.EqualTo(MusicTheme.Resolution)); Assert.That(score.StartingPlayers, Is.Zero);
            view = View(2); view.Mode = GameMode.Poker; view.Players[0].Shots = 5;
            view.Poker = new PokerView { AllIn = -1 };
            score.Observe(view, .1f, 12); score.Advance(20);
            Assert.That(score.FinaleReached, Is.False); Assert.That(score.Theme, Is.EqualTo(MusicTheme.AfterHours));
            score.Observe(null, 0, 21); score.Observe(View(3), .1f, 22);
            Assert.That(score.StartingPlayers, Is.EqualTo(3)); Assert.That(score.FinaleReached, Is.False);
        }

        internal static GameView View(int count)
        {
            var view = new GameView { Mode = GameMode.Deck, Phase = Phase.Turn, Me = -1, Players = new PlayerView[4] };
            for (int i = 0; i < 4; i++) view.Players[i] = new PlayerView { Pid = i, Participating = i < count, Alive = i < count };
            return view;
        }
    }
}
