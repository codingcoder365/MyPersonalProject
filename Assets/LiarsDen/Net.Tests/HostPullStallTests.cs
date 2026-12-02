using System;
using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public sealed class HostPullStallTests
    {
        sealed class Wire:IPeerTransport
        {public void Send(int connection,string text){}public void Close(int connection){}}
        sealed class SafeRoll:Random
        {public SafeRoll():base(81){}public override double NextDouble()=>.99;}
        static HostSession Spin(GameMode mode,bool bots)
        {
            var room=new HostSession(new Wire(),new Random(7),"ABCD"){Mode=mode,FillEmptySeats=bots,PhoneControlsEnabled=true};
            for(int i=0;i<4;i++)room.OnMessage(i+1,new JsonWriter().BeginObject().Prop("op","hello").Prop("id","guest"+i)
                .Prop("name","Guest"+i).Prop("code","ABCD").Prop("emoji","🦝").EndObject().ToString(),0);
            Assert.That(room.Start(0,new Random(4)),Is.True);room.Tick(room.Game.Wait.At);
            var g=room.Game;g.Rng=new SafeRoll();g.Players[0].Gun.Bullet=5;g.Players[1].Gun.Bullet=5;
            g.After=new AfterPulls{Kind=mode,From=0};
            g.Pulls=new List<Pull>{new Pull{Pid=0,Bullets=1,Why="public punishment"},new Pull{Pid=1,Bullets=1,Why="second public punishment"}};
            g.Scene=null;g.Phase=Phase.Busy;g.Wait=new ScheduledWait{Kind=WaitKind.Pulls,At=g.Now+1};
            room.Tick(g.Wait.At);Assert.That(g.Scene.Stage,Is.EqualTo(PullStage.Spin));return room;
        }

        [TestCase(GameMode.Deck,false)] [TestCase(GameMode.Deck,true)]
        [TestCase(GameMode.Poker,false)] [TestCase(GameMode.Poker,true)]
        public void ExpiredPhoneAtTriggerDoesNotLeaveBusyWithoutDeadline(GameMode mode,bool bots)
        {
            var room=Spin(mode,bots);var g=room.Game;int round=g.RoundNumber;
            room.OnDisconnected(1,g.Now+1);room.Tick(g.Now+60000);
            Assert.That(bots?g.Players[0].Human:g.Players[0].Alive,Is.False);
            for(int i=0;i<12&&g.Phase==Phase.Busy&&!g.Over;i++)
            {
                Assert.That(g.Wait,Is.Not.Null);room.Tick(g.Wait.At);
            }
            Assert.That(g.Over,Is.False);Assert.That(g.Phase,Is.EqualTo(Phase.Turn));
            Assert.That(g.RoundNumber,Is.EqualTo(round+1));Assert.That(g.Scene,Is.Null);
            Assert.That(g.Players[0].ShotsSurvived,Is.EqualTo(bots?1:0));
        }

        [TestCase(GameMode.Deck,false)] [TestCase(GameMode.Deck,true)]
        [TestCase(GameMode.Poker,false)] [TestCase(GameMode.Poker,true)]
        public void AllPhonesExpiringDuringTriggerEndTheMatchRatherThanWaitingForInput(GameMode mode,bool bots)
        {
            var room=Spin(mode,bots);var g=room.Game;
            for(int i=1;i<=4;i++)room.OnDisconnected(i,g.Now+1);
            room.Tick(g.Now+60000);
            Assert.That(g.Over,Is.True);Assert.That(g.Phase,Is.EqualTo(Phase.Over));
            Assert.That(g.Wait,Is.Null);Assert.That(g.Scene,Is.Null);Assert.That(room.Matches,Is.EqualTo(1));
            room.Tick(g.Now+60000);Assert.That(room.Matches,Is.EqualTo(1));
        }
    }
}
