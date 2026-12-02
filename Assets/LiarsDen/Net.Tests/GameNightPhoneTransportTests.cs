using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    /// <summary>Actual loopback sockets plus room authority: replacement/wake must preserve only the owner's hand.</summary>
    public sealed class GameNightPhoneTransportTests
    {
        PhoneServer server;
        HostSession room;
        string folder;
        long now;
        readonly List<Phone> phones = new List<Phone>();
        readonly HashSet<int> disconnected = new HashSet<int>();

        sealed class Phone : IDisposable
        {
            public readonly ClientWebSocket Socket = new ClientWebSocket();
            public readonly ClientSession State = new ClientSession(_ => { });
            public void Dispose() => Socket.Dispose();
        }

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "Racket-PhoneWake-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "index.html"), "Phone test");
            server = new PhoneServer(folder);
            server.Start(0);
            room = new HostSession(server, new Random(517), "ABCD")
            {
                HostPlays = false, PhoneControlsEnabled = true, FillEmptySeats = false,
                ReconnectGraceMs = 1000, PushIntervalMs = 0,
            };
            now = 10000;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var phone in phones) phone.Dispose();
            phones.Clear();
            server?.Dispose();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            disconnected.Clear();
        }

        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void ReplacementTabKeepsPrivateHandAndAuthority_AfterOldSocketActuallyCloses(GameMode mode)
        {
            room.Mode = mode;
            var original = Join("private-token-A", "Alice");
            var other = Join("private-token-B", "Bob");
            StartAtFirstHumanTurn();
            ReceiveDealtState(original); ReceiveDealtState(other);
            var hand = new List<Card>(original.State.LatestView.Hand);
            int oldConnection = room.Peers[0].Connection;
            int before = room.Game.Version;

            var replacement = Join("private-token-A", "Alice");
            ReadUntil(original, message => Op(message) == "replaced");
            Assert.That(Receive(original), Is.Null, "The old browser receives replaced, then a proper close frame.");
            using (var timeout = new CancellationTokenSource(3000))
                original.Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", timeout.Token).GetAwaiter().GetResult();
            PumpUntil(() => disconnected.Contains(oldConnection));
            ReceiveDealtState(replacement);

            Assert.That(room.Peers.Count, Is.EqualTo(2));
            Assert.That(room.Peers[0].Connected, Is.True);
            Assert.That(room.Peers[0].Connection, Is.Not.EqualTo(oldConnection));
            Assert.That(room.IsPhoneHost(room.Peers[0]), Is.True);
            Assert.That(replacement.State.LatestView.Me, Is.Zero);
            CollectionAssert.AreEqual(hand, replacement.State.LatestView.Hand);
            Assert.That(other.State.LatestView.Me, Is.EqualTo(1));
            Assert.That(room.Game.Version, Is.EqualTo(before), "Connection replacement itself never takes a game action.");

            string action = mode == GameMode.Deck ? "{\"op\":\"act\",\"a\":{\"type\":\"play\",\"idx\":[0]}}"
                : "{\"op\":\"act\",\"a\":{\"type\":\"call\"}}";
            room.OnMessage(oldConnection, action, now); // A queued stale event can arrive after the replacement.
            Assert.That(room.Game.Version, Is.EqualTo(before));
            Send(replacement, action);
            PumpUntil(() => room.Game.Version > before);
            ReadUntil(replacement, message => Op(message) == "state" && replacement.State.LatestView.Version > before);
            Assert.That(replacement.State.LastError, Is.Null);
        }

        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void BrokenSocketWakesInsideGrace_WithoutLosingSeatHandOrPhoneHost(GameMode mode)
        {
            room.Mode = mode;
            var original = Join("wake-token-A", "Alice");
            Join("wake-token-B", "Bob");
            StartAtFirstHumanTurn();
            ReceiveDealtState(original);
            var hand = new List<Card>(original.State.LatestView.Hand);
            var owner = room.Peers[0];
            original.Socket.Abort();
            PumpUntil(() => !owner.Connected);
            now += 500;
            var woken = Join("wake-token-A", "Alice");
            ReceiveDealtState(woken);
            Assert.That(room.Peers[0], Is.SameAs(owner));
            Assert.That(owner.Connected, Is.True);
            Assert.That(owner.Seat, Is.Zero);
            Assert.That(room.IsPhoneHost(owner), Is.True);
            CollectionAssert.AreEqual(hand, woken.State.LatestView.Hand);
            Assert.That(room.Game.Players[0].Human, Is.True);
            Assert.That(room.Game.Players[0].Alive, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WakeAfterGraceGetsOnlyPublicView_AndCannotStealTheNewOwner(bool fillBots)
        {
            room.FillEmptySeats = fillBots;
            var original = Join("late-token-A", "Alice");
            Join("late-token-B", "Bob");
            Join("late-token-C", "Carol");
            StartAtFirstHumanTurn();
            ReceiveDealtState(original);
            var oldOwner = room.Peers[0];
            original.Socket.Abort(); PumpUntil(() => !oldOwner.Connected);
            now += room.ReconnectGraceMs + 1;
            room.Tick(now);
            Assert.That(room.Game.Over, Is.False, "The other two humans keep playing.");
            Assert.That(room.PhoneHostName, Is.EqualTo("Bob"));
            if (fillBots) Assert.That(room.Game.Players[0].Human, Is.False);
            else Assert.That(room.Game.Players[0].Alive, Is.False);

            var late = Join("late-token-A", "Alice");
            var state = ReadUntil(late, message => Op(message) == "state");
            var view = (Dictionary<string, object>)state["v"];
            Assert.That(late.State.Role, Is.EqualTo("watch"));
            Assert.That(late.State.LatestView.Me, Is.EqualTo(-1));
            Assert.That(late.State.LatestView.Hand, Is.Null);
            Assert.That(view.ContainsKey("hand"), Is.False);
            Assert.That(state["phoneHost"], Is.EqualTo(false));
            int commands = 0; room.PhoneCommandRequested += _ => commands++;
            Send(late, "{\"op\":\"room\",\"action\":\"invite\"}");
            PumpUntil(() => room.Peers.Count == 3 && server.ConnectionCount == 3);
            // Process the queued command, then receive its explicit authority rejection.
            PumpUntilMessage(late, "err");
            Assert.That(commands, Is.Zero);
            Assert.That(room.PhoneHostName, Is.EqualTo("Bob"));
        }

        Phone Join(string identity, string name)
        {
            int previous = room.Peers.FirstOrDefault(x => x.ClientId == identity)?.Connection ?? -1;
            var phone = new Phone(); phones.Add(phone);
            using (var timeout = new CancellationTokenSource(3000))
                phone.Socket.ConnectAsync(new Uri("ws://127.0.0.1:" + server.Port + "/ws"), timeout.Token).GetAwaiter().GetResult();
            Send(phone, new JsonWriter().BeginObject().Prop("op", "hello").Prop("code", "ABCD")
                .Prop("id", identity).Prop("name", name).Prop("emoji", "🦝").EndObject().ToString());
            PumpUntil(() => room.Peers.Any(x => x.ClientId == identity && x.Connected && x.Connection != previous));
            ReadUntil(phone, message => Op(message) == "welcome");
            return phone;
        }

        void StartAtFirstHumanTurn()
        {
            Assert.That(room.Start(now, new Random(72)), Is.True);
            room.Game.Wait.Starter = 0; // One valid initial deal, chosen deterministically for this transport fixture.
            for (int i = 0; i < 8 && room.Game.Phase != Phase.Turn; i++)
            {
                Assert.That(room.Game.Wait, Is.Not.Null);
                now = room.Game.Wait.At; room.Tick(now);
            }
            Assert.That(room.Game.Turn, Is.Zero); Assert.That(room.Game.Phase, Is.EqualTo(Phase.Turn));
        }

        void ReceiveDealtState(Phone phone)
        {
            ReadUntil(phone, message => Op(message) == "state" && phone.State.LatestView.Hand != null
                && phone.State.LatestView.Hand.Count == (room.Mode == GameMode.Deck ? 5 : 2));
        }

        void Pump()
        {
            while (server.TryDequeue(out var e))
            {
                if (e.Kind == PhoneServer.EventKind.Message) room.OnMessage(e.Connection, e.Text, now);
                if (e.Kind == PhoneServer.EventKind.Disconnected)
                { disconnected.Add(e.Connection); room.OnDisconnected(e.Connection, now); }
            }
            room.Tick(now);
        }

        void PumpUntil(Func<bool> done)
        {
            var clock = Stopwatch.StartNew();
            do { Pump(); if (done()) return; Thread.Sleep(4); } while (clock.ElapsedMilliseconds < 3000);
            Assert.Fail("Timed out waiting for the actual socket event.");
        }

        void PumpUntilMessage(Phone phone, string op)
        {
            // Receive concurrently so the test thread can continue the same main-thread room pump.
            var task = System.Threading.Tasks.Task.Run(() => ReadUntil(phone, message => Op(message) == op));
            PumpUntil(() => task.IsCompleted); task.GetAwaiter().GetResult();
        }

        Dictionary<string, object> ReadUntil(Phone phone, Func<Dictionary<string, object>, bool> done)
        {
            for (int i = 0; i < 32; i++)
            {
                string text = Receive(phone); Assert.That(text, Is.Not.Null);
                Assert.That(phone.State.Receive(text), Is.True, phone.State.LastError);
                StringAssert.DoesNotContain("private-token", text);
                StringAssert.DoesNotContain("wake-token", text);
                StringAssert.DoesNotContain("late-token", text);
                var message = JsonReader.TryParseObject(text);
                if (done(message)) return message;
            }
            Assert.Fail("Expected message was not found within the bounded receive queue."); return null;
        }

        static string Op(Dictionary<string, object> message) => (string)message["op"];
        static void Send(Phone phone, string text)
        {
            using (var timeout = new CancellationTokenSource(3000))
                phone.Socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, timeout.Token).GetAwaiter().GetResult();
        }
        static string Receive(Phone phone)
        {
            using (var timeout = new CancellationTokenSource(3000))
            using (var data = new MemoryStream())
            {
                var buffer = new byte[1024]; WebSocketReceiveResult read;
                do
                {
                    read = phone.Socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token).GetAwaiter().GetResult();
                    if (read.MessageType == WebSocketMessageType.Close) return null;
                    Assert.That(read.MessageType, Is.EqualTo(WebSocketMessageType.Text)); data.Write(buffer, 0, read.Count);
                } while (!read.EndOfMessage);
                return Encoding.UTF8.GetString(data.ToArray());
            }
        }
    }
}
