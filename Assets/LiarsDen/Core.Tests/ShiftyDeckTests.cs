using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    public sealed class ShiftyDeckTests
    {
        sealed class RecordingRandom : Random
        {
            public readonly List<int> Bounds = new List<int>();
            public RecordingRandom(int seed) : base(seed) { }
            public override int Next(int max) { Bounds.Add(max); return base.Next(max); }
        }
        sealed class ReluctantCaller : Random
        {
            public override double NextDouble() => .99;
            public override int Next(int max) => 0;
        }
        static List<HumanSeat> Humans(int n) => Enumerable.Range(0,n).Select(i=>new HumanSeat("P"+i,"🦝","h"+i)).ToList();
        static string Mix(DeckComposition d) => d.Kings+"/"+d.Queens+"/"+d.Aces+"/"+d.Jokers;

        [Test]
        public void DefaultStandardPreservesLegacyRandomCallSequenceAndWholeDeck()
        {
            var rng=new RecordingRandom(981);
            var game=GameEngine.Create(GameMode.Deck,Humans(4),0,rng,false);
            GameEngine.Tick(game,game.Wait.At);
            var expected=new List<int>{6,6,6,6,Content.HouseLines.Length,4};
            expected.AddRange(Enumerable.Range(2,19).Reverse());
            expected.Add(Card.DeckTableCards.Length); expected.Add(Content.HouseLines.Length);
            CollectionAssert.AreEqual(expected,rng.Bounds,"Standard must not advance RNG to pick an unnecessary modifier.");
            Assert.That(game.DeckRule,Is.EqualTo(DeckRule.Standard));
            Assert.That(Mix(game.Deck.Composition),Is.EqualTo("6/6/6/2"));
            AssertWholeDeck(game);
        }

        [Test]
        public void ShiftyDealsExactlyPublicMix_WithIndependentViewCopiesAndNoRemainderLeak()
        {
            var permutations=new HashSet<string>();
            for(int seed=0;seed<36;seed++)
            {
                var game=GameEngine.Create(GameMode.Deck,Humans(4),0,new Random(seed),false,DeckRule.Shifty);
                GameEngine.Tick(game,game.Wait.At);
                AssertWholeDeck(game);
                var mix=game.Deck.Composition;
                CollectionAssert.AreEquivalent(new[]{4,6,8},new[]{mix.Kings,mix.Queens,mix.Aces});
                Assert.That(mix.Jokers,Is.EqualTo(2)); permutations.Add(Mix(mix));
                var watch=GameEngine.View(game,-1);
                Assert.That(watch.Deck.Composition,Is.Not.SameAs(mix));
                Assert.That(watch.Hand,Is.Null);
                string publicMix=Mix(watch.Deck.Composition);
                Assert.That(GameEngine.Act(game,game.Turn,GameAction.Play(0,1,2),game.Now+1),Is.Null);
                Assert.That(Mix(GameEngine.View(game,-1).Deck.Composition),Is.EqualTo(publicMix),"Published composition is not decremented by hidden cards.");
                for(int seat=-1;seat<4;seat++) ViewChecks.AssertNoLeak(game,GameEngine.View(game,seat),seat);
            }
            Assert.That(permutations.Count,Is.EqualTo(6),"The seeded sample should exercise every rank assignment.");
        }

        [TestCase(4,5,true)]
        [TestCase(8,7,false)]
        public void BotImpossibleClaimDeductionUsesPublicRankCopiesPlusJokers(int kings,int claims,bool calls)
        {
            var game=GameEngine.Create(GameMode.Deck,Humans(1),0,new Random(9),true,DeckRule.Shifty);
            GameEngine.Tick(game,game.Wait.At);
            game.Deck.Composition=new DeckComposition(kings,6,kings==4?8:4,2);
            game.Deck.Table=Card.King;
            game.Deck.Last=new LastPlay{Pid=0,Cards=new List<Card>{Card.King}};
            game.Deck.Claims=new[]{claims,0,0,0};
            game.Players[1].Hand=new List<Card>{Card.King,Card.King,Card.Queen,Card.Queen,Card.Ace};
            game.Players[1].TruthPlayed=0;
            game.Turn=1; game.Phase=Phase.Turn; game.Wait=new ScheduledWait{At=game.Now,Kind=WaitKind.Bot};
            game.Rng=new ReluctantCaller();
            GameEngine.Tick(game,game.Now);
            Assert.That(game.Fx.Kind,Is.EqualTo(calls?FxKind.Call:FxKind.Card));
            Assert.That(game.BotFallbacks,Is.Zero);
        }

        [TestCase(1,true)] [TestCase(2,true)] [TestCase(3,true)]
        [TestCase(2,false)] [TestCase(3,false)] [TestCase(4,false)]
        public void SeededShiftyMatchesFinish_WithLegalBotsAndFreshPublicMixEachRound(int humans,bool bots)
        {
            for(int seed=0;seed<20;seed++)
            {
                var game=GameEngine.Create(GameMode.Deck,Humans(humans),0,new Random(5000+seed),bots,DeckRule.Shifty);
                var policy=new Random(seed*31+7); int steps=0,rounds=0; DeckState old=null;
                while(!game.Over && steps++<6000)
                {
                    if(game.Phase==Phase.Turn && game.Players[game.Turn].Human)
                    {
                        var hand=game.Players[game.Turn].Hand;
                        bool call=game.Deck.Last!=null && game.Deck.Last.Pid!=game.Turn;
                        var action=call && (hand.Count==0 || policy.NextDouble()<.45) ? GameAction.Liar()
                            : GameAction.Play(Enumerable.Range(0,policy.Next(1,Math.Min(3,hand.Count)+1)).ToArray());
                        Assert.That(GameEngine.Act(game,game.Turn,action,game.Now+1),Is.Null);
                    }
                    else { Assert.That(game.Wait,Is.Not.Null); GameEngine.Tick(game,Math.Max(game.Now+1,game.Wait.At)); }
                    if(game.Deck!=null && !ReferenceEquals(old,game.Deck)) {
                        old=game.Deck; rounds++;
                        CollectionAssert.AreEquivalent(new[]{4,6,8},new[]{old.Composition.Kings,old.Composition.Queens,old.Composition.Aces});
                        Assert.That(old.Composition.Total,Is.EqualTo(20));
                        foreach(var player in game.Players.Where(p=>p.Alive))Assert.That(player.Hand.Count,Is.EqualTo(5));
                    }
                    ViewChecks.AssertNoLeak(game,GameEngine.View(game,-1),-1);
                }
                Assert.That(game.Over,Is.True,"Shifty seed "+seed+" must finish");
                Assert.That(rounds,Is.GreaterThan(0)); Assert.That(game.BotFallbacks,Is.Zero);
            }
        }

        [Test]
        public void PokerIgnoresDeckPreset_AndInvalidPresetIsRejected()
        {
            var a=GameEngine.Create(GameMode.Poker,Humans(4),0,new Random(87),false);
            var b=GameEngine.Create(GameMode.Poker,Humans(4),0,new Random(87),false,DeckRule.Shifty);
            GameEngine.Tick(a,a.Wait.At);GameEngine.Tick(b,b.Wait.At);
            for(int i=0;i<4;i++) {CollectionAssert.AreEqual(a.Players[i].Hand,b.Players[i].Hand);Assert.That(a.Players[i].Gun.Bullet,Is.EqualTo(b.Players[i].Gun.Bullet));}
            CollectionAssert.AreEqual(a.Poker.Board,b.Poker.Board);
            Assert.That(b.DeckRule,Is.EqualTo(DeckRule.Standard));
            Assert.Throws<ArgumentOutOfRangeException>(()=>GameEngine.Create(GameMode.Deck,Humans(4),0,null,true,(DeckRule)99));
        }

        static void AssertWholeDeck(Game game)
        {
            var cards=game.Players.SelectMany(p=>p.Hand).ToArray();
            Assert.That(cards.Length,Is.EqualTo(20));
            foreach(var rank in new[]{Card.King,Card.Queen,Card.Ace,Card.Joker})
                Assert.That(cards.Count(c=>c==rank),Is.EqualTo(game.Deck.Composition.Count(rank)));
        }
    }
}
