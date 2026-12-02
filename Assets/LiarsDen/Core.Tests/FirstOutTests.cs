using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    public sealed class FirstOutTests
    {
        sealed class CallerRandom : Random
        {
            readonly double choice;
            public CallerRandom(double choice) { this.choice = choice; }
            public override double NextDouble() => choice;
            public override int Next(int max) => 0;
        }
        static List<HumanSeat> Humans(int count) => Enumerable.Range(0,count).Select(i=>new HumanSeat("P"+i,"🦝","k"+i)).ToList();
        static Game Table(int max=5,int humans=4,bool bots=false,DeckRule rule=DeckRule.Standard,int seed=19)
        {
            var g=GameEngine.Create(GameMode.Deck,Humans(humans),0,new Random(seed),bots,rule,max);
            GameEngine.Tick(g,g.Wait.At);g.Turn=0;g.Phase=Phase.Turn;g.Wait=null;return g;
        }
        static void FinalPlay(Game g,bool truthful=true)
        {
            g.Deck.Table=Card.King;
            g.Players[0].Hand=new List<Card>{Card.King,Card.King,Card.King,Card.King,truthful?Card.Joker:Card.Queen};
            Assert.That(GameEngine.Act(g,0,GameAction.Play(0,1,2,3,4),g.Now+1),Is.Null);
            Assert.That(GameEngine.View(g,-1).Deck.FinalClaim,Is.EqualTo(-1),"The card-flight wait is not actionable.");
            GameEngine.Tick(g,g.Wait.At);
            Assert.That(g.Turn,Is.EqualTo(1));Assert.That(GameEngine.View(g,-1).Deck.FinalClaim,Is.Zero);
        }

        [Test]
        public void ClassicRejectsFourAndAccept_AndPokerIgnoresFive()
        {
            var g=Table(3);int version=g.Version;var before=g.Players[0].Hand.ToArray();
            Assert.That(GameEngine.Act(g,0,GameAction.Play(0,1,2,3),g.Now+1),Is.EqualTo(Errors.PlayOneToThree));
            Assert.That(GameEngine.Act(g,0,GameAction.Accept(),g.Now+1),Is.EqualTo(Errors.BadAction));
            Assert.That(g.Version,Is.EqualTo(version));CollectionAssert.AreEqual(before,g.Players[0].Hand);
            Assert.Throws<ArgumentOutOfRangeException>(()=>GameEngine.Create(GameMode.Deck,Humans(2),0,null,false,DeckRule.Standard,4));
            var poker=GameEngine.Create(GameMode.Poker,Humans(2),0,new Random(9),false,DeckRule.Shifty,5);
            Assert.That(poker.MaxPlayCards,Is.EqualTo(3));Assert.That(poker.DeckRule,Is.EqualTo(DeckRule.Standard));
        }

        [Test]
        public void EmptyHandRequiresFinalDecision_AcceptWinsOnlyRoundAndDealsFreshHands()
        {
            var g=Table();FinalPlay(g);int round=g.RoundNumber,version=g.Version;
            Assert.That(GameEngine.Act(g,1,GameAction.Play(0),g.Now+1),Is.Not.Null);
            Assert.That(g.Version,Is.EqualTo(version));
            Assert.That(GameEngine.Act(g,2,GameAction.Accept(),g.Now+1),Is.EqualTo(Errors.NotYourTurn));
            Assert.That(GameEngine.Act(g,1,GameAction.Accept(),g.Now+1),Is.Null);
            Assert.That(g.Message,Does.Contain("P0").And.Contain("wins the round"));
            Assert.That(GameEngine.View(g,-1).Deck.RoundWinner,Is.Zero);
            Assert.That(g.Wait.Kind,Is.EqualTo(WaitKind.Round));Assert.That(g.Wait.At-g.Now,Is.EqualTo(Timing.AllFold));
            Assert.That(g.Over,Is.False);Assert.That(g.Result,Is.Null);Assert.That(GameEngine.FinalClaim(g),Is.EqualTo(-1));
            Assert.That(GameEngine.Tick(g,g.Wait.At-1),Is.False);GameEngine.Tick(g,g.Wait.At);
            Assert.That(g.RoundNumber,Is.EqualTo(round+1));Assert.That(g.Turn,Is.Zero);
            Assert.That(g.Deck.Last,Is.Null);Assert.That(g.Players.All(p=>p.Hand.Count==5),Is.True);
            Assert.That(GameEngine.View(g,-1).Deck.RoundWinner,Is.EqualTo(-1));
            Assert.That(g.Players.All(p=>p.Gun.Shots==0),Is.True,"An accepted round win adds no punishment.");
        }

        [TestCase(true)] [TestCase(false)]
        public void FinalCallRevealsAllFiveAndKeepsExistingTruthPunishment(bool truthful)
        {
            var g=Table();FinalPlay(g,truthful);
            Assert.That(GameEngine.Act(g,1,GameAction.Liar(),g.Now+1),Is.Null);GameEngine.Tick(g,g.Wait.At);
            Assert.That(g.Scene.Kind,Is.EqualTo(SceneKind.DeckReveal));Assert.That(g.Scene.Cards.Count,Is.EqualTo(5));
            Assert.That(g.Scene.Truth.Count,Is.EqualTo(5));Assert.That(g.Scene.Lied,Is.EqualTo(!truthful));
            Assert.That(g.Pulls.Single().Pid,Is.EqualTo(truthful?1:0));
            Assert.That(g.After.From,Is.Zero,"The truthful winner starts, while a caught finisher remains the punishment origin.");
            if(truthful)Assert.That(g.Message,Does.Contain("P0 told the truth and wins the round"));
            else Assert.That(g.Message,Does.Not.Contain("wins the round"));
            Assert.That(g.Over,Is.False);Assert.That(GameEngine.FinalClaim(g),Is.EqualTo(-1));
        }

        [TestCase(.99,false)] [TestCase(0,true)]
        public void BotChoosesAcceptOrLiarInsteadOfForbiddenPlay(double draw,bool calls)
        {
            var g=Table(5,1,true);FinalPlay(g);
            g.Deck.Claims=new int[4];g.Players[1].Hand=new List<Card>{Card.King,Card.Queen,Card.Queen,Card.Ace,Card.Ace};
            g.Rng=new CallerRandom(draw);GameEngine.Tick(g,g.Wait.At);
            Assert.That(g.BotFallbacks,Is.Zero);
            Assert.That(g.Wait.Kind,Is.EqualTo(calls?WaitKind.DeckReveal:WaitKind.Round));
            Assert.That(g.Players[1].Hand.Count,Is.EqualTo(5));
        }

        [Test]
        public void ChallengerForfeitTransfersDecisionToNextAlivePlayer()
        {
            var g=Table();FinalPlay(g);
            Assert.That(GameEngine.Forfeit(g,1,g.Now+1),Is.True);
            Assert.That(g.Turn,Is.EqualTo(2));Assert.That(GameEngine.FinalClaim(g),Is.Zero);
            Assert.That(GameEngine.Act(g,2,GameAction.Accept(),g.Now+1),Is.Null);
            GameEngine.Tick(g,g.Wait.At);Assert.That(g.Turn,Is.Zero);Assert.That(g.Players[1].Hand,Is.Empty);
        }

        [TestCase(false)] [TestCase(true)]
        public void FinisherForfeitBeforeDecisionCancelsClaimWithoutAward(bool duringFlight)
        {
            var g=Table();
            if(duringFlight)Assert.That(GameEngine.Act(g,0,GameAction.Play(0,1,2,3,4),g.Now+1),Is.Null);
            else FinalPlay(g);
            Assert.That(GameEngine.Forfeit(g,0,g.Now+1),Is.True);
            Assert.That(GameEngine.FinalClaim(g),Is.EqualTo(-1));Assert.That(g.Deck.Last,Is.Null);
            Assert.That(g.Message,Does.Not.Contain("wins"));Assert.That(g.Wait.Kind,Is.EqualTo(WaitKind.Round));
            GameEngine.Tick(g,g.Wait.At);
            Assert.That(g.Turn,Is.EqualTo(1));Assert.That(g.Players[0].Alive,Is.False);Assert.That(g.Players[0].Hand,Is.Empty);
            Assert.That(g.Over,Is.False);
        }

        [Test]
        public void AcceptedWinnerLeavingDuringNoticeCannotStartDeadSeat()
        {
            var g=Table();FinalPlay(g);Assert.That(GameEngine.Act(g,1,GameAction.Accept(),g.Now+1),Is.Null);
            GameEngine.Forfeit(g,0,g.Now+1);Assert.That(g.Wait.Starter,Is.EqualTo(1));
            GameEngine.Tick(g,g.Wait.At);Assert.That(g.Turn,Is.EqualTo(1));Assert.That(g.Phase,Is.EqualTo(Phase.Turn));
        }

        [TestCase(DeckRule.Standard,1,true)] [TestCase(DeckRule.Shifty,1,true)]
        [TestCase(DeckRule.Standard,2,false)] [TestCase(DeckRule.Shifty,2,false)]
        [TestCase(DeckRule.Standard,3,false)] [TestCase(DeckRule.Shifty,3,false)]
        [TestCase(DeckRule.Standard,4,false)] [TestCase(DeckRule.Shifty,4,false)]
        public void FullSeededFirstOutGamesFinishWithoutBotFallbackOrPrivacyLeak(DeckRule rule,int humans,bool bots)
        {
            for(int seed=0;seed<12;seed++)
            {
                var g=GameEngine.Create(GameMode.Deck,Humans(humans),0,new Random(seed+4400),bots,rule,5);
                var policy=new Random(seed*23+8);int steps=0;
                while(!g.Over && steps++<6000)
                {
                    if(g.Phase==Phase.Turn && g.Players[g.Turn].Human)
                    {
                        var hand=g.Players[g.Turn].Hand;bool canCall=g.Deck.Last!=null&&g.Deck.Last.Pid!=g.Turn;
                        GameAction action;
                        if(GameEngine.FinalClaim(g)>=0)action=policy.NextDouble()<.6?GameAction.Liar():GameAction.Accept();
                        else if(canCall&&(hand.Count==0||policy.NextDouble()<.45))action=GameAction.Liar();
                        else action=GameAction.Play(Enumerable.Range(0,policy.Next(1,Math.Min(5,hand.Count)+1)).ToArray());
                        Assert.That(GameEngine.Act(g,g.Turn,action,g.Now+1),Is.Null);
                    }
                    else {Assert.That(g.Wait,Is.Not.Null);GameEngine.Tick(g,Math.Max(g.Now+1,g.Wait.At));}
                    ViewChecks.AssertNoLeak(g,GameEngine.View(g,-1),-1);
                }
                Assert.That(g.Over,Is.True,"First Out seed "+seed);Assert.That(g.BotFallbacks,Is.Zero);
            }
        }
    }
}
