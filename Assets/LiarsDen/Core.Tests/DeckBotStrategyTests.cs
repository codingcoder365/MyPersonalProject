using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    public sealed class DeckBotStrategyTests
    {
        static Game Turn(int limit,int profile,int seed,Card[] hand,int shots=0)
        {
            var g=GameEngine.Create(GameMode.Deck,new[]{new HumanSeat("Human","🦝","h")},0,new Random(11),true,DeckRule.Standard,limit);
            GameEngine.Tick(g,g.Wait.At);
            g.Deck.Table=Card.King;g.Deck.Last=null;g.Deck.Claims=new int[4];g.Turn=1;g.Phase=Phase.Turn;
            var p=g.Players[1];var character=Content.Bots[profile];
            p.Name=character.Name;p.Bluff=character.Bluff;p.Suspicion=character.Suspicion;p.Lines=character.Lines;
            p.Hand=new List<Card>(hand);p.TruthPlayed=0;p.Gun.Shots=shots;
            g.Wait=new ScheduledWait{At=g.Now,Kind=WaitKind.Bot};g.Rng=new Random(seed);return g;
        }
        static Card[] Play(Game g)
        {
            Assert.That(GameEngine.Tick(g,g.Wait.At),Is.True);
            Assert.That(g.BotFallbacks,Is.Zero);Assert.That(g.Deck.Last,Is.Not.Null);
            Assert.That(g.Deck.Last.Pid,Is.EqualTo(1));return g.Deck.Last.Cards.ToArray();
        }
        static bool Truth(Card card)=>card==Card.King||card.IsJoker;

        [TestCase(3)] [TestCase(5)]
        public void HonestCardsNeverGetContaminatedAcrossPersonalitiesAndSeeds(int limit)
        {
            var hand=new[]{Card.King,Card.Joker,Card.King,Card.Queen,Card.Ace};
            for(int profile=0;profile<3;profile++)for(int seed=0;seed<300;seed++)
            {
                var cards=Play(Turn(limit,profile,seed,hand));
                Assert.That(cards.All(Truth),Is.True,"profile "+profile+" seed "+seed);
                Assert.That(cards.Length,Is.InRange(1,3));
                if(limit==5)Assert.That(cards.Length,Is.EqualTo(3),"First Out makes progress with the whole honest group.");
            }
        }

        [Test]
        public void FirstOutTakesFullyTruthfulFinishInsteadOfSavingSafeCards()
        {
            for(int count=1;count<=5;count++)for(int profile=0;profile<3;profile++)for(int seed=0;seed<40;seed++)
            {
                var g=Turn(5,profile,seed,Enumerable.Range(0,count).Select(i=>i%2==0?Card.King:Card.Joker).ToArray());
                Assert.That(Play(g).Length,Is.EqualTo(count));Assert.That(g.Players[1].Hand,Is.Empty);
                GameEngine.Tick(g,g.Wait.At);Assert.That(GameEngine.FinalClaim(g),Is.EqualTo(1));
            }
        }

        [Test]
        public void ForcedBluffsAreSmall_PersonalityAndPublicRiskStillMatter()
        {
            var hand=new[]{Card.Queen,Card.Ace,Card.Queen,Card.Ace,Card.Queen};
            int[] low=new int[3],high=new int[3];
            for(int profile=0;profile<3;profile++)for(int seed=0;seed<800;seed++)
            {
                var normal=Play(Turn(5,profile,seed,hand));var risky=Play(Turn(5,profile,seed,hand,4));
                Assert.That(normal.Length,Is.InRange(1,2));Assert.That(risky.Length,Is.InRange(1,2));
                if(normal.Length==2)low[profile]++;if(risky.Length==2)high[profile]++;
            }
            Assert.That(low[2],Is.GreaterThan(low[0]));Assert.That(low[0],Is.GreaterThan(low[1]),"Tony > Lou > Vex for two-card bluff frequency.");
            for(int i=0;i<3;i++){Assert.That(high[i],Is.GreaterThan(0));Assert.That(high[i],Is.LessThan(low[i]));}
        }

        [Test]
        public void BotChoiceDoesNotDependOnOtherPrivateHandsOrLoadedChambers()
        {
            for(int seed=0;seed<120;seed++)
            {
                var hand=seed%2==0?new[]{Card.King,Card.King,Card.Queen}:new[]{Card.Queen,Card.Ace,Card.Queen};
                var a=Turn(5,seed%3,seed,hand);var b=Turn(5,seed%3,seed,hand);
                foreach(var p in b.Players){p.Gun.Bullet=(p.Gun.Bullet+3)%6;if(p.Pid!=1)p.Hand=new List<Card>{Card.Ace,Card.Ace,Card.Ace,Card.Ace,Card.Ace};}
                CollectionAssert.AreEqual(Play(a),Play(b),"Only own cards and public risk may affect the choice.");
            }
        }

        [TestCase(3,DeckRule.Standard)] [TestCase(3,DeckRule.Shifty)]
        [TestCase(5,DeckRule.Standard)] [TestCase(5,DeckRule.Shifty)]
        public void SeededMixedTablesStillFinishWithoutBotFallback(int limit,DeckRule rule)
        {
            for(int seed=0;seed<20;seed++)
            {
                var g=GameEngine.Create(GameMode.Deck,new[]{new HumanSeat("Human","🦝","h")},0,new Random(seed+8120),true,rule,limit);
                var policy=new Random(seed+123);int steps=0;
                while(!g.Over&&steps++<8000)
                {
                    if(g.Phase==Phase.Turn&&g.Players[g.Turn].Human)
                    {
                        var p=g.Players[g.Turn];bool canCall=g.Deck.Last!=null&&g.Deck.Last.Pid!=g.Turn;GameAction action;
                        if(GameEngine.FinalClaim(g)>=0)action=policy.NextDouble()<.55?GameAction.Liar():GameAction.Accept();
                        else if(canCall&&(p.Hand.Count==0||policy.NextDouble()<.45))action=GameAction.Liar();
                        else action=GameAction.Play(Enumerable.Range(0,policy.Next(1,Math.Min(limit,p.Hand.Count)+1)).ToArray());
                        Assert.That(GameEngine.Act(g,g.Turn,action,g.Now+1),Is.Null);
                    }
                    else{Assert.That(g.Wait,Is.Not.Null);GameEngine.Tick(g,g.Wait.At);}
                }
                Assert.That(g.Over,Is.True,"seed "+seed);Assert.That(g.BotFallbacks,Is.Zero);
            }
        }

        [TestCase(3)] [TestCase(5)]
        public void SeededDecisionMetricsCompareFrozenLegacyPolicyWithActualEngine(int limit)
        {
            // Opening decision only, no last claim: isolates the reported play-selection behavior.
            // The frozen legacy policy below is historical measurement, not another implementation of the new policy.
            const int samples=512;
            var hands=new[]{new[]{Card.King,Card.King,Card.Joker,Card.Queen},
                new[]{Card.King,Card.King,Card.Joker,Card.Queen,Card.Ace},
                new[]{Card.King,Card.King,Card.Joker,Card.King,Card.King}};
            for(int profile=0;profile<3;profile++)for(int h=0;h<hands.Length;h++)
            {
                int oldMixed=0,newMixed=0,oldPure=0,newPure=0,oldHonestFinish=0,newHonestFinish=0;
                for(int seed=0;seed<samples;seed++)
                {
                    var old=LegacyPick(hands[h],Content.Bots[profile].Bluff,limit,new Random(seed));
                    var current=Play(Turn(limit,profile,seed,hands[h]));
                    if(old.Any(Truth)&&old.Any(c=>!Truth(c)))oldMixed++;
                    if(current.Any(Truth)&&current.Any(c=>!Truth(c)))newMixed++;
                    if(old.All(Truth)){oldPure++;if(old.Length==hands[h].Length)oldHonestFinish++;}
                    if(current.All(Truth)){newPure++;if(current.Length==hands[h].Length)newHonestFinish++;}
                }
                TestContext.WriteLine("BOT_METRIC limit="+limit+" name="+Content.Bots[profile].Name+" truth="+hands[h].Count(Truth)+" lies="+hands[h].Count(c=>!Truth(c))+" n="+samples+
                    " mixed="+oldMixed+"->"+newMixed+" pure="+oldPure+"->"+newPure+" honestFinish="+oldHonestFinish+"->"+newHonestFinish);
                Assert.That(newMixed,Is.Zero);Assert.That(newPure,Is.EqualTo(samples));
                if(limit==5&&h==2)Assert.That(newHonestFinish,Is.EqualTo(samples));
            }
        }

        static Card[] LegacyPick(Card[] hand,double bluff,int limit,Random rng)
        {
            var ti=new List<int>();var li=new List<int>();for(int i=0;i<hand.Length;i++)(Truth(hand[i])?ti:li).Add(i);
            List<int> pick;
            if(ti.Count>0&&rng.NextDouble()>bluff*.35)
            {
                Shuffle(rng,ti);pick=ti.GetRange(0,1+rng.Next(Math.Min(limit,ti.Count)));
                if(li.Count>0&&pick.Count<limit&&rng.NextDouble()<bluff*.4)pick.Add(li[rng.Next(li.Count)]);
            }
            else
            {
                var all=Enumerable.Range(0,hand.Length).ToList();Shuffle(rng,all);
                int n=rng.NextDouble()<.65?1:Math.Min(limit==3?2:limit,hand.Length);pick=all.GetRange(0,Math.Min(n,all.Count));
            }
            return pick.Select(i=>hand[i]).ToArray();
        }
        static void Shuffle(Random random,List<int> cards)
        {for(int i=cards.Count-1;i>0;i--){int j=random.Next(i+1);int swap=cards[i];cards[i]=cards[j];cards[j]=swap;}}
    }
}
