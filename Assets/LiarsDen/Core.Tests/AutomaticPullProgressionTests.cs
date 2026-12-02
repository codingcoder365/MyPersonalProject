using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    public sealed class AutomaticPullProgressionTests
    {
        sealed class Roll : Random
        {
            readonly double value;
            public Roll(bool fatal) : base(82) { value=fatal?.01:.99; }
            public override double NextDouble()=>value;
        }
        static Game Spin(GameMode mode,bool fatal=false,bool nextVictim=false,long start=0)
        {
            var g=GameEngine.Create(mode,TestUtil.Seats(4),start,new Random(31),false);
            GameEngine.Tick(g,g.Wait.At);
            g.Rng=new Roll(fatal);g.Players[0].Gun.Bullet=fatal?0:5;
            g.Players[1].Gun.Bullet=5;
            g.After=new AfterPulls{Kind=mode,From=0};
            g.Pulls=new List<Pull>{new Pull{Pid=0,Bullets=1,Why="committed public punishment"}};
            if(nextVictim)g.Pulls.Add(new Pull{Pid=1,Bullets=1,Why="next public punishment"});
            GameEngine.NextPull(g);
            Assert.That(g.Scene.Stage,Is.EqualTo(PullStage.Spin));
            Assert.That(g.Wait.Kind,Is.EqualTo(WaitKind.PullResult));
            Assert.That(g.Wait.At-g.Now,Is.InRange(Timing.Spin,Timing.Spin+Timing.SpinJitter-1));
            return g;
        }
        static void FinishQueuedPulls(Game g)
        {
            for(int i=0;i<12&&g.Phase==Phase.Busy&&!g.Over;i++)
            {
                Assert.That(g.Wait,Is.Not.Null,"A busy punishment must always have its next automatic step.");
                Assert.That(GameEngine.Tick(g,g.Wait.At),Is.True);
            }
            Assert.That(g.Over||g.Phase==Phase.Turn,Is.True,"No input was supplied while resolving punishment.");
            Assert.That(g.Scene,Is.Null);
        }

        [TestCase(GameMode.Deck,false,0L)] [TestCase(GameMode.Deck,true,0L)]
        [TestCase(GameMode.Poker,false,0L)] [TestCase(GameMode.Poker,true,0L)]
        [TestCase(GameMode.Deck,false,3600000L)] [TestCase(GameMode.Deck,true,3600000L)]
        [TestCase(GameMode.Poker,false,3600000L)] [TestCase(GameMode.Poker,true,3600000L)]
        public void TriggerResultAndRedealAreAutomatic_EvenAfterAnHourWithoutTicks(GameMode mode,bool fatal,long late)
        {
            var g=Spin(mode,fatal);int round=g.RoundNumber;long due=g.Wait.At;
            Assert.That(GameEngine.Act(g,0,mode==GameMode.Deck?GameAction.Play(0):GameAction.Call(),g.Now),Is.EqualTo(Errors.NotYourTurn));
            Assert.That(GameEngine.Tick(g,due-1),Is.False);
            Assert.That(GameEngine.View(g,-1).Scene.Dead,Is.False,"The pending outcome remains hidden during spin.");
            long resumed=due+late;
            Assert.That(GameEngine.Tick(g,resumed),Is.True);
            Assert.That(g.Scene.Stage,Is.EqualTo(PullStage.Result));Assert.That(g.Scene.Dead,Is.EqualTo(fatal));
            Assert.That(g.Wait.Kind,Is.EqualTo(WaitKind.PullDone));
            Assert.That(g.Wait.At,Is.EqualTo(resumed+Timing.Result),"A resumed result gets its normal visible hold, not the stale pre-stall deadline.");
            Assert.That(GameEngine.Tick(g,resumed),Is.False);
            FinishQueuedPulls(g);
            Assert.That(g.RoundNumber,Is.EqualTo(round+1));Assert.That(g.Players[0].Alive,Is.EqualTo(!fatal));
            Assert.That(g.Players[g.Turn].Alive,Is.True);
        }

        [TestCase(GameMode.Deck,false)] [TestCase(GameMode.Deck,true)]
        [TestCase(GameMode.Poker,false)] [TestCase(GameMode.Poker,true)]
        public void ForfeitingCurrentVictimDuringSpinOrResultAdvancesTheQueue(GameMode mode,bool afterResult)
        {
            var g=Spin(mode,nextVictim:true);
            if(afterResult)GameEngine.Tick(g,g.Wait.At);
            Assert.That(GameEngine.Forfeit(g,0,g.Now+60000),Is.True);
            Assert.That(g.Players[0].Alive,Is.False);
            Assert.That(g.Scene.Kind,Is.EqualTo(SceneKind.Pull));Assert.That(g.Scene.Pid,Is.EqualTo(1));
            Assert.That(g.Scene.Stage,Is.EqualTo(PullStage.Spin));Assert.That(g.Wait.Kind,Is.EqualTo(WaitKind.PullResult));
            FinishQueuedPulls(g);
            Assert.That(g.Players[0].ShotsSurvived,Is.EqualTo(afterResult?1:0),"A cancelled hidden result must not be applied later.");
        }

        [TestCase(GameMode.Deck)] [TestCase(GameMode.Poker)]
        public void UnrelatedDepartureKeepsCommittedTriggerDeadline_AndAllDeparturesEndCleanly(GameMode mode)
        {
            var g=Spin(mode);long due=g.Wait.At;var scene=g.Scene;
            Assert.That(GameEngine.Forfeit(g,2,g.Now+10),Is.True);
            Assert.That(g.Scene,Is.SameAs(scene));Assert.That(g.Wait.At,Is.EqualTo(due));
            FinishQueuedPulls(g);
            var abandoned=Spin(mode);
            Assert.That(GameEngine.Forfeit(abandoned,new[]{0,1,2,3},abandoned.Now+60000),Is.True);
            Assert.That(abandoned.Over,Is.True);Assert.That(abandoned.Phase,Is.EqualTo(Phase.Over));
            Assert.That(abandoned.Wait,Is.Null);Assert.That(abandoned.Scene,Is.Null);
            Assert.That(GameEngine.Tick(abandoned,abandoned.Now+60000),Is.False);
        }

        [TestCase(GameMode.Deck)] [TestCase(GameMode.Poker)]
        public void TriggerDeadlinesRemainLongBeyondSigned32BitUptime(GameMode mode)
        {
            var g=Spin(mode,start:(long)int.MaxValue-500);
            Assert.That(g.Wait.At,Is.GreaterThan(int.MaxValue));
            FinishQueuedPulls(g);
        }
    }
}
