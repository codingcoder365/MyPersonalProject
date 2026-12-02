using System;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public sealed class FirstOutProtocolTests
    {
        sealed class Wire : IPeerTransport
        {
            public readonly Dictionary<int,string> Welcome=new Dictionary<int,string>(),State=new Dictionary<int,string>(),Lobby=new Dictionary<int,string>();
            public void Close(int c) { }
            public void Send(int c,string text)
            {
                string op=(string)JsonReader.TryParseObject(text)["op"];
                if(op=="welcome")Welcome[c]=text;else if(op=="state")State[c]=text;else if(op=="lobby")Lobby[c]=text;
            }
        }
        static void Join(HostSession room,int c)=>room.OnMessage(c,"{\"op\":\"hello\",\"code\":\"ABCD\",\"name\":\"P"+c+"\",\"emoji\":\"🦝\",\"id\":\"private-"+c+"\"}",0);
        static void Configure(HostSession room,int c,string fields)=>room.OnMessage(c,"{\"op\":\"room\",\"action\":\"configure\","+fields+"}",0);
        static HostSession Room(Wire wire,int players=4,int max=5,bool fill=false)
        {
            var r=new HostSession(wire,new Random(41),"ABCD"){PhoneControlsEnabled=true,FillEmptySeats=fill,MaxPlayCards=max,PushIntervalMs=0};
            for(int c=1;c<=players;c++)Join(r,c);return r;
        }
        static void Start(HostSession r)
        {Assert.That(r.Start(1,new Random(19)),Is.True);r.Tick(r.Game.Wait.At);}
        static void Send(HostSession r,int seat,GameAction action)
        {r.OnMessage(seat+1,"{\"op\":\"act\",\"a\":"+Protocol.ActionJson(action)+"}",r.Game.Now+1);r.Tick(r.Game.Now);}
        static ClientSession Client(Wire w,int c,Action<string> send=null)
        {
            var client=new ClientSession(send??(_=>{}));Assert.That(client.Receive(w.Welcome[c]),Is.True);
            if(w.State.ContainsKey(c))Assert.That(client.Receive(w.State[c]),Is.True,client.LastError);return client;
        }
        static int Empty(HostSession r)
        {
            int finisher=r.Game.Turn;Send(r,finisher,GameAction.Play(0,1,2,3,4));
            Assert.That(r.Game.Players[finisher].Hand,Is.Empty);r.Tick(r.Game.Wait.At);return finisher;
        }

        [Test]
        public void WholeHandSettingIsHostOnlyAtomicFrozenAndRetainedAcrossRematch()
        {
            var w=new Wire();var r=Room(w,2,3);
            Configure(r,2,"\"maxPlayCards\":5");Assert.That(r.MaxPlayCards,Is.EqualTo(3));
            foreach(string bad in new[]{"4","6","3.5","true","\"5\"","null"})
            {Configure(r,1,"\"mode\":\"poker\",\"maxPlayCards\":"+bad);Assert.That(r.Mode,Is.EqualTo(GameMode.Deck));Assert.That(r.MaxPlayCards,Is.EqualTo(3));}
            Configure(r,1,"\"maxPlayCards\":5");Assert.That(r.MaxPlayCards,Is.EqualTo(5));
            Assert.That(r.SetBriefing(true),Is.True);Configure(r,1,"\"maxPlayCards\":3");r.MaxPlayCards=3;
            Assert.That(r.MaxPlayCards,Is.EqualTo(5));r.SetBriefing(false);Start(r);
            Configure(r,1,"\"maxPlayCards\":3");r.MaxPlayCards=3;Assert.That(r.MaxPlayCards,Is.EqualTo(5));
            var client=Client(w,1);Assert.That(client.MaxPlayCards,Is.EqualTo(5));
            GameEngine.Forfeit(r.Game,1,r.Game.Now+1);r.Tick(r.Game.Now);Assert.That(r.Matches,Is.EqualTo(1));
            r.BackToLobby(r.Game.Now+1);Assert.That(r.MaxPlayCards,Is.EqualTo(5));
            Assert.That(client.Receive(w.Lobby[1]),Is.True,client.LastError);Assert.That(client.MaxPlayCards,Is.EqualTo(5));
            r.Mode=GameMode.Poker;Start(r);Assert.That(r.Game.MaxPlayCards,Is.EqualTo(3));Assert.That(r.MaxPlayCards,Is.EqualTo(5));
            Assert.That(client.Receive(w.State[1]),Is.True,client.LastError);
            client.TransportDisconnected();Assert.That(client.MaxPlayCards,Is.EqualTo(3));
        }

        [Test]
        public void FiveCountIsCosmetic_FinalChanceRejectsChoiceAndPlay_AcceptDoesNotScoreMatch()
        {
            var w=new Wire();var r=Room(w);Start(r);int seat=r.Game.Turn;
            var client=Client(w,seat+1,text=>r.OnMessage(seat+1,text,r.Game.Now+1));int version=r.Game.Version;
            Assert.That(client.SendChoice(5),Is.True);Assert.That(r.SelectedCardCount(seat),Is.EqualTo(5));
            Assert.That(r.Game.Version,Is.EqualTo(version));r.Tick(r.Game.Now);
            Assert.That(client.Receive(w.State[seat+1]),Is.True,client.LastError);
            Assert.That(client.SelectedCardCounts[seat],Is.EqualTo(5));
            Assert.That(client.SendAction(GameAction.Play(0,1,2,3,4)),Is.True);r.Tick(r.Game.Wait.At);
            int challenger=r.Game.Turn;var responding=Client(w,challenger+1,text=>r.OnMessage(challenger+1,text,r.Game.Now+1));
            Assert.That(responding.LatestView.Deck.FinalClaim,Is.EqualTo(seat));
            Assert.That(r.SelectedCardCounts.All(x=>x==0),Is.True);Assert.That(responding.SendChoice(1),Is.False);
            r.OnMessage(challenger+1,"{\"op\":\"choice\",\"count\":1}",r.Game.Now);
            Assert.That(r.SelectedCardCount(challenger),Is.Zero);
            Assert.That(responding.SendAction(GameAction.Play(0)),Is.False);
            Assert.That(responding.SendAction(GameAction.Accept()),Is.True);r.Tick(r.Game.Now);
            Assert.That(responding.Receive(w.State[challenger+1]),Is.True,responding.LastError);
            Assert.That(responding.LatestView.Deck.RoundWinner,Is.EqualTo(seat));Assert.That(r.Matches,Is.Zero);
            Assert.That(r.Scores.All(s=>s.Wins==0&&s.Points==0&&s.Awards.Count==0),Is.True);
            r.Tick(r.Game.Wait.At);Assert.That(r.Game.Players[seat].Hand.Count,Is.EqualTo(5));Assert.That(r.Matches,Is.Zero);
            Assert.That(w.State[challenger+1],Does.Not.Contain("private-").And.Not.Contain("\"bullet\"").And.Not.Contain("LiesTold"));
        }

        [Test]
        public void ClassicStillRejectsFourChoice_AndMalformedPublicClaimsDoNotReplaceClientState()
        {
            var w=new Wire();var r=Room(w,4,3);Start(r);int seat=r.Game.Turn;
            r.OnMessage(seat+1,"{\"op\":\"choice\",\"count\":4}",r.Game.Now);Assert.That(r.SelectedCardCount(seat),Is.Zero);
            var client=Client(w,seat+1);var retained=client.LatestView;string valid=w.State[seat+1];
            foreach(string invalid in new[]{valid.Replace("\"maxPlayCards\":3","\"maxPlayCards\":4"),
                valid.Replace("\"finalClaim\":-1","\"finalClaim\":0"),valid.Replace("\"roundWinner\":-1","\"roundWinner\":0")})
            {Assert.That(client.Receive(invalid),Is.False);Assert.That(client.LatestView,Is.SameAs(retained));}
            string legacy=valid.Replace("\"maxPlayCards\":3,","").Replace("\"finalClaim\":-1,","").Replace("\"roundWinner\":-1,","");
            Assert.That(client.Receive(legacy),Is.True,client.LastError);Assert.That(client.MaxPlayCards,Is.EqualTo(3));
            Assert.That(client.LatestView.Deck.FinalClaim,Is.EqualTo(-1));
        }

        [Test]
        public void FinalFiveCardRevealRoundTripsWhileBusyAndNeverPublishesOtherHands()
        {
            var w=new Wire();var r=Room(w);Start(r);int finisher=Empty(r);int challenger=r.Game.Turn;
            Send(r,challenger,GameAction.Liar());r.Tick(r.Game.Wait.At);
            Assert.That(r.Game.Scene.Cards.Count,Is.EqualTo(5));
            for(int c=1;c<=4;c++)
            {
                var client=Client(w,c);Assert.That(client.LatestView.Scene.Cards.Count,Is.EqualTo(5));
                Assert.That(client.LatestView.Scene.Truth.Count,Is.EqualTo(5));
                Assert.That(client.LatestView.Deck.FinalClaim,Is.EqualTo(-1));
                CollectionAssert.AreEqual(r.Game.Players[c-1].Hand,client.LatestView.Hand);
                Assert.That(client.LatestView.Players[finisher].Cards,Is.Zero);
            }
            string invalid=Protocol.ViewJson(GameEngine.View(r.Game,-1)).Replace("\"maxPlayCards\":5","\"maxPlayCards\":3");
            Assert.That(ViewReader.TryRead(invalid,out _,out _),Is.False,"A Classic view cannot smuggle a five-card claim/reveal.");
        }

        [Test]
        public void SameAvatarBotTakeoversCanAggregateMoreThanThreePointsInOneMatch()
        {
            var w=new Wire();var r=Room(w,4,3,true);Start(r);
            var watch=Client(w,3);
            GameEngine.Forfeit(r.Game,new[]{2,3},r.Game.Now+1);r.Tick(r.Game.Now);
            long left=r.Game.Now+1;r.OnDisconnected(1,left);r.OnDisconnected(2,left);
            r.Tick(left+r.ReconnectGraceMs);
            Assert.That(r.Game.Over,Is.True);Assert.That(r.Game.Result.Winner,Is.EqualTo(-1));Assert.That(r.Matches,Is.EqualTo(1));
            var bot=r.Scores.Single(s=>!s.Human&&s.Emoji=="🦝");Assert.That(bot.Points,Is.EqualTo(4));
            Assert.That(watch.Receive(w.State[3]),Is.True,watch.LastError);
            Assert.That(watch.Scores.Single(s=>s.Id==bot.Id).Points,Is.EqualTo(4));
            r.Tick(r.Game.Now+1);Assert.That(r.Scores.Single(s=>s.Id==bot.Id).Points,Is.EqualTo(4),"Recorded once.");
        }

        [TestCase("standard")] [TestCase("shifty")]
        public void CompleteFirstOutWireMatchesKeepViewsAndMatchPointsCoherent(string rule)
        {
            for(int seed=0;seed<4;seed++)
            {
                var w=new Wire();var r=Room(w,2,5,false);r.DeckRule=rule;Start(r);
                var clients=new[]{Client(w,1),Client(w,2)};var policy=new Random(seed+91);int steps=0;
                while(!r.Game.Over && steps++<6000)
                {
                    var g=r.Game;
                    if(g.Phase==Phase.Turn)
                    {
                        bool call=g.Deck.Last!=null&&g.Deck.Last.Pid!=g.Turn;GameAction a;
                        if(GameEngine.FinalClaim(g)>=0)a=policy.NextDouble()<.6?GameAction.Liar():GameAction.Accept();
                        else if(call&&(g.Players[g.Turn].Hand.Count==0||policy.NextDouble()<.5))a=GameAction.Liar();
                        else a=GameAction.Play(Enumerable.Range(0,policy.Next(1,g.Players[g.Turn].Hand.Count+1)).ToArray());
                        Send(r,g.Turn,a);
                    }
                    else {Assert.That(g.Wait,Is.Not.Null);r.Tick(g.Wait.At);}
                    for(int c=1;c<=2;c++){Assert.That(clients[c-1].Receive(w.State[c]),Is.True,clients[c-1].LastError);CollectionAssert.AreEqual(g.Players[c-1].Hand,clients[c-1].LatestView.Hand);}
                }
                Assert.That(r.Game.Over,Is.True);Assert.That(r.Matches,Is.EqualTo(1));Assert.That(r.Scores.Sum(s=>s.Wins),Is.EqualTo(1));
                Assert.That(r.Scores.Sum(s=>s.Points),Is.EqualTo(1),"A two-player match gives one placement point, regardless of hand wins.");
            }
        }
    }
}
