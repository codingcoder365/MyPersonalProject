using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public sealed class HostStallReconnectTests
    {
        sealed class Wire : IPeerTransport
        {
            public readonly Dictionary<int,List<string>> Messages=new Dictionary<int,List<string>>();
            public void Send(int connection,string text) { if(!Messages.ContainsKey(connection)) Messages[connection]=new List<string>(); Messages[connection].Add(text); }
            public void Close(int connection) { }
            public string State(int connection) => Messages[connection].Last(m=>m.StartsWith("{\"op\":\"state\"",StringComparison.Ordinal));
        }
        static string Hello(string identity,string code="ABCD") => new JsonWriter().BeginObject().Prop("op","hello").Prop("id",identity)
            .Prop("code",code).Prop("name",identity).Prop("emoji","🦝").EndObject().ToString();
        static HostSession Room(Wire wire,GameMode mode,bool bots)
        {
            var room=new HostSession(wire,new Random(7),"ABCD") { Mode=mode,FillEmptySeats=bots,PhoneControlsEnabled=true };
            room.OnMessage(1,Hello("Alice"),0);room.OnMessage(2,Hello("Bob"),0);
            Assert.That(room.Start(0,new Random(8)),Is.True);room.Game.Wait.Starter=0;room.Tick(room.Game.Wait.At);
            Assert.That(room.Game.Phase,Is.EqualTo(Phase.Turn));return room;
        }
        static ClientSession ReadClient(Wire wire,int connection)
        {
            var client=new ClientSession(_=>{});
            string welcome=wire.Messages[connection].First(m=>m.StartsWith("{\"op\":\"welcome\"",StringComparison.Ordinal));
            Assert.That(client.Receive(welcome),Is.True,client.LastError);
            Assert.That(client.Receive(wire.State(connection)),Is.True,client.LastError);
            return client;
        }
        static PhoneServer Server() => new PhoneServer(Path.GetTempPath());
        static long Stamp(long observed,long now,long arrived) => observed-(long)((now-arrived)*(double)Stopwatch.Frequency/1000d);
        static void Post(PhoneServer server,int connection,string text,long arrived,long now,long observed)
            => Assert.That(server.Post(PhoneServer.EventKind.Message,connection,text,Stamp(observed,now,arrived)),Is.True);

        [Test]
        public void HelloLookaheadIsBoundedIndependentlyOfLifecycleBacklog_AndDequeueRemovesEachReservation()
        {
            using(var server=Server())
            {
                for(int i=0;i<2000;i++) Assert.That(server.Post(PhoneServer.EventKind.Connected,1000+i),Is.True);
                for(int i=0;i<PhoneServer.MaxPendingMessages;i++) Assert.That(server.Post(PhoneServer.EventKind.Message,1,Hello("Alice")),Is.True);
                Assert.That(server.Post(PhoneServer.EventKind.Message,1,Hello("Alice")),Is.False);
                Assert.That(server.PendingHellos().Length,Is.EqualTo(PhoneServer.MaxPendingMessages));
                for(int i=0;i<2000;i++) Assert.That(server.TryDequeue(out _),Is.True);
                Assert.That(server.PendingHellos().Length,Is.EqualTo(PhoneServer.MaxPendingMessages),"Lifecycle events never enter reconnect lookahead.");
                Assert.That(server.TryDequeue(out _),Is.True);
                Assert.That(server.PendingHellos().Length,Is.EqualTo(PhoneServer.MaxPendingMessages-1));
                while(server.TryDequeue(out _)) { }
                Assert.That(server.PendingHellos(),Is.Empty);Assert.That(server.PendingMessageCount,Is.Zero);
            }
        }
        [TestCase(GameMode.Deck,false)] [TestCase(GameMode.Deck,true)]
        [TestCase(GameMode.Poker,false)] [TestCase(GameMode.Poker,true)]
        public void TimelyHelloBehindUnrelatedJoinSurvivesHostStallWithItsOwnPrivateHand(GameMode mode,bool bots)
        {
            var wire=new Wire();var room=Room(wire,mode,bots);using(var server=Server())
            {
                var original=room.Peers.Single(p=>p.ClientId=="Alice");var hand=room.Game.Players[0].Hand.ToArray();int version=room.Game.Version;
                room.OnDisconnected(1,2000);const long now=30000;long stamp=Stopwatch.GetTimestamp();
                Post(server,99,Hello("Watcher"),25000,now,stamp);
                Post(server,3,Hello("Alice"),3000,now,stamp);
                room.ProcessPhoneEvents(server,now,256,stamp);room.Tick(now);
                Assert.That(room.Peers.Single(p=>p.ClientId=="Alice"),Is.SameAs(original));
                Assert.That(original.Seat,Is.Zero);Assert.That(original.Connection,Is.EqualTo(3));
                Assert.That(room.Game.Players[0].Human && room.Game.Players[0].Alive,Is.True);
                Assert.That(room.Game.Version,Is.EqualTo(version),"Transport recovery cannot play or forfeit a hand.");
                var client=ReadClient(wire,3);
                CollectionAssert.AreEqual(hand,client.LatestView.Hand);
                var watcher=ReadClient(wire,99);
                Assert.That(watcher.LatestView.Me,Is.EqualTo(-1));Assert.That(watcher.LatestView.Hand,Is.Null);
            }
        }

        [TestCase(false,false)] [TestCase(true,false)] [TestCase(false,true)] [TestCase(true,true)]
        public void LateReceiptKeepsTheExistingGraceAndCannotRecoverTheOldPrivateSeat(bool bots,bool queuedDisconnect)
        {
            var wire=new Wire();var room=Room(wire,GameMode.Deck,bots);using(var server=Server())
            {
                const long now=30000;long stamp=Stopwatch.GetTimestamp();
                if(queuedDisconnect) server.Post(PhoneServer.EventKind.Disconnected,1,null,Stamp(stamp,now,2000));
                else room.OnDisconnected(1,2000);
                Post(server,3,Hello("Alice"),12001,now,stamp);room.ProcessPhoneEvents(server,now,256,stamp);room.Tick(now);
                var peer=room.Peers.Single(p=>p.ClientId=="Alice");Assert.That(peer.Seat,Is.EqualTo(-1));
                Assert.That(bots ? room.Game.Players[0].Human : room.Game.Players[0].Alive,Is.False);
                var client=ReadClient(wire,3);
                Assert.That(client.LatestView.Hand,Is.Null);Assert.That(client.Role,Is.EqualTo("watch"));
            }
        }

        [TestCase(false,false)] [TestCase(true,false)] [TestCase(false,true)] [TestCase(true,true)]
        public void InvalidOrLateHelloCannotCancelOrInheritAnotherTimelyReconnect(bool wrongCode,bool queuedDisconnect)
        {
            var wire=new Wire();var room=Room(wire,GameMode.Deck,false);using(var server=Server())
            {
                var original=room.Peers.Single(p=>p.ClientId=="Alice");var hand=room.Game.Players[0].Hand.ToArray();int version=room.Game.Version;
                const long now=30000;long stamp=Stopwatch.GetTimestamp();
                if(queuedDisconnect) server.Post(PhoneServer.EventKind.Disconnected,1,null,Stamp(stamp,now,2000));
                else room.OnDisconnected(1,2000);
                Post(server,99,Hello("Alice",wrongCode ? "NOPE" : "ABCD"),wrongCode ? 2500 : 12001,now,stamp);
                Post(server,3,Hello("Alice"),3000,now,stamp);
                Assert.That(room.ProcessPhoneEvents(server,now,queuedDisconnect ? 2 : 1,stamp),Is.EqualTo(queuedDisconnect ? 2 : 1));
                room.Tick(now);
                Assert.That(original.Connected,Is.False,"A late hello cannot borrow the timely hello's private seat.");
                Assert.That(room.Game.Players[0].Alive && room.Game.Players[0].Human,Is.True);
                Assert.That(room.Game.Version,Is.EqualTo(version));
                Assert.That(wire.Messages[99].Any(m=>m.StartsWith("{\"op\":\"reject\"",StringComparison.Ordinal)),Is.True);
                Assert.That(wire.Messages[99].Any(m=>m.StartsWith("{\"op\":\"state\"",StringComparison.Ordinal)),Is.False);
                room.ProcessPhoneEvents(server,now,1,stamp);room.Tick(now);
                Assert.That(room.Peers.Single(p=>p.ClientId=="Alice"),Is.SameAs(original));
                Assert.That(original.Connection,Is.EqualTo(3));Assert.That(original.Seat,Is.Zero);
                Assert.That(room.Game.Version,Is.EqualTo(version));
                CollectionAssert.AreEqual(hand,ReadClient(wire,3).LatestView.Hand);
            }
        }
        [Test]
        public void HelloBeyondFrameBudgetIsReservedButMessagesStillDrainInBoundedBatches()
        {
            var wire=new Wire();var room=Room(wire,GameMode.Poker,false);using(var server=Server())
            {
                room.OnDisconnected(1,2000);const long now=30000;long stamp=Stopwatch.GetTimestamp();
                Post(server,99,Hello("Watcher"),25000,now,stamp);
                for(int i=0;i<300;i++) Post(server,99,"{\"op\":\"noop\"}",26000,now,stamp);
                Post(server,3,Hello("Alice"),3000,now,stamp);
                Assert.That(room.ProcessPhoneEvents(server,now,32,stamp),Is.EqualTo(32));room.Tick(now);
                Assert.That(room.Game.Players[0].Alive,Is.True);Assert.That(room.Peers.Single(p=>p.ClientId=="Alice").Connected,Is.False);
                int rounds=0;
                while(server.PendingMessageCount>0 && rounds++<12)
                { Assert.That(room.ProcessPhoneEvents(server,now,32,stamp),Is.LessThanOrEqualTo(32));room.Tick(now); }
                Assert.That(server.PendingMessageCount,Is.Zero);Assert.That(room.Peers.Single(p=>p.ClientId=="Alice").Seat,Is.Zero);
                Assert.That(room.Game.Over,Is.False);
            }
        }

        [Test]
        public void QueuedDisconnectIsDatedAtReceipt_AndDuplicateHelloDoesNotReplayOrSteal()
        {
            var wire=new Wire();var room=Room(wire,GameMode.Deck,false);using(var server=Server())
            {
                const long now=30000;long stamp=Stopwatch.GetTimestamp();int version=room.Game.Version;
                server.Post(PhoneServer.EventKind.Disconnected,1,null,Stamp(stamp,now,2000));
                Post(server,3,Hello("Alice"),3000,now,stamp);Post(server,3,Hello("Alice"),3100,now,stamp);
                room.ProcessPhoneEvents(server,now,256,stamp);room.Tick(now);
                Assert.That(room.Peers.Count,Is.EqualTo(2));Assert.That(room.Peers.Single(p=>p.ClientId=="Alice").Connection,Is.EqualTo(3));
                Assert.That(room.Game.Version,Is.EqualTo(version));
                Assert.That(wire.Messages[3].Count(m=>m.StartsWith("{\"op\":\"welcome\"",StringComparison.Ordinal)),Is.EqualTo(1));
            }
        }

        [Test]
        public void WrongRoomHelloDoesNotReserveExpiredIdentity_AndInputBacklogIsCapped()
        {
            var wire=new Wire();var room=Room(wire,GameMode.Deck,true);using(var server=Server())
            {
                room.OnDisconnected(1,2000);const long now=30000;long stamp=Stopwatch.GetTimestamp();
                Post(server,3,Hello("Alice","NOPE"),3000,now,stamp);room.ProcessPhoneEvents(server,now,256,stamp);room.Tick(now);
                Assert.That(room.Game.Players[0].Human,Is.False);Assert.That(wire.Messages[3].Any(m=>m.Contains("\"op\":\"reject\"")),Is.True);
                for(int i=0;i<PhoneServer.MaxPendingMessages;i++) Assert.That(server.Post(PhoneServer.EventKind.Message,99,"{}"),Is.True);
                Assert.That(server.Post(PhoneServer.EventKind.Message,99,"{}"),Is.False);
                Assert.That(server.PendingMessageCount,Is.EqualTo(PhoneServer.MaxPendingMessages));
                Assert.That(server.Post(PhoneServer.EventKind.Disconnected,99),Is.True,"An overloaded sender still delivers its disconnect lifecycle.");
                while(server.TryDequeue(out _)) { }
                Assert.That(server.PendingMessageCount,Is.Zero);
            }
        }
    }
}
