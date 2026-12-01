using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    public sealed class PublicStakesTests
    {
        [Test]
        public void EmptyChairsDoNotImplyEliminationsOrStartTheTenseTrack()
        {
            var view = new GameView { Mode = GameMode.Deck, Players = new[] {
                new PlayerView { Participating = true, Alive = true }, new PlayerView { Participating = true, Alive = true },
                new PlayerView { Participating = false, Alive = false }, new PlayerView { Participating = false, Alive = false } } };
            Assert.That(PublicStakes.Danger(view), Is.EqualTo(.10f).Within(.001f));
            var music = new MusicReactionState();
            music.Observe(view, PublicStakes.Danger(view), 0); music.Advance(5);
            Assert.That(music.Theme, Is.EqualTo(MusicTheme.AfterHours));
            Assert.That(music.StartingPlayers, Is.EqualTo(2), "Empty chairs must not inflate the starting field.");
            Assert.That(music.FinaleReached, Is.False);
            view.Players[0].Shots = 2;
            music.Observe(view, PublicStakes.Danger(view), 5.1); music.Advance(5.9);
            Assert.That(music.Theme, Is.EqualTo(MusicTheme.AfterHours), "Two survived shots are below the two-player finale threshold.");
            view.Players[0].Shots = 3;
            music.Observe(view, PublicStakes.Danger(view), 6); music.Advance(7);
            Assert.That(music.Theme, Is.EqualTo(MusicTheme.LastCall), "Three survived shots explicitly start the two-player finale groove.");
            Assert.That(music.Context, Is.EqualTo(MusicContext.Finale));
        }

        [Test]
        public void DangerUsesPublicRiskAndNeverThePrivateHandOrFutureOutcome()
        {
            var view = new GameView { Mode = GameMode.Deck, Players = new[] {
                new PlayerView { Pid = 0, Alive = true }, new PlayerView { Pid = 1, Alive = true },
                new PlayerView { Pid = 2, Alive = true }, new PlayerView { Pid = 3, Alive = true } } };
            float calm = PublicStakes.Danger(view);
            view.Me = 0; view.Hand = new List<Card> { Card.King, Card.King };
            Assert.That(PublicStakes.Danger(view), Is.EqualTo(calm));
            view.Me = 2; view.Hand = new List<Card> { Card.Joker, Card.Queen, Card.Ace };
            Assert.That(PublicStakes.Danger(view), Is.EqualTo(calm));
            view.Players[1].Shots = 4;
            float tense = PublicStakes.Danger(view);
            Assert.That(tense, Is.GreaterThan(calm));
            view.Scene = new Scene { Kind = SceneKind.Pull, Stage = PullStage.Spin, Pid = 1 };
            float suspense = PublicStakes.Danger(view);
            Assert.That(PublicStakes.HoldingBreath(view), Is.True);
            Assert.That(suspense, Is.GreaterThan(tense));
            view.Scene.Dead = true; // Even a malformed early result flag cannot leak the outcome in Spin.
            Assert.That(PublicStakes.Danger(view), Is.EqualTo(suspense));
            view.Scene.Stage = PullStage.Result;
            Assert.That(PublicStakes.HoldingBreath(view), Is.False);
            Assert.That(PublicStakes.Danger(view), Is.LessThan(suspense));
            view.Over = true;
            Assert.That(PublicStakes.Danger(view), Is.Zero);
            Assert.That(PublicStakes.Danger(null), Is.Zero);
        }

        [Test]
        public void PokerAllInAndPublicBulletBetsEscalateWithoutReadingCards()
        {
            var view = new GameView { Mode = GameMode.Poker, Players = new[] { new PlayerView { Alive = true, Bet = 1 } }, Poker = new PokerView { AllIn = -1 } };
            float low = PublicStakes.Danger(view);
            view.Players[0].Bet = 5;
            Assert.That(PublicStakes.Danger(view), Is.GreaterThan(low));
            view.Poker.AllIn = 0;
            Assert.That(PublicStakes.Danger(view), Is.GreaterThanOrEqualTo(.76f));
            view.Players[0].Bet = 500;
            Assert.That(PublicStakes.Danger(view), Is.InRange(0f, 1f));
        }
    }
}
