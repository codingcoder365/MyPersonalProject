using System;
using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    /// <summary>Two real typed PC sessions over a queued, in-memory version of IPeerTransport.</summary>
    public sealed class OnlineSessionIntegrationTests
    {
        sealed class Envelope { public int Connection; public string Text; public bool ToHost; }
        sealed class Room : IPeerTransport
        {
            public readonly HostSession Host;
            public readonly Dictionary<int, ClientSession> Clients = new Dictionary<int, ClientSession>();
            public readonly Dictionary<int, List<string>> Delivered = new Dictionary<int, List<string>>();
            public readonly Dictionary<int, int> ActionCounts = new Dictionary<int, int>();
            readonly Queue<Envelope> messages = new Queue<Envelope>();
            readonly HashSet<int> open = new HashSet<int>();
            public long Now;
            bool alive = true;
            public int ViewsChecked;

            public Room(GameMode mode = GameMode.Deck)
            {
                Host = new HostSession(this, new Random(37), "ABCD")
                { HostPlays = true, HostName = "Host", Mode = mode, Punishment = "moonshine", PushIntervalMs = 0 };
            }

            public ClientSession Add(int connection, string name, string id, string emoji = "🦊")
            {
                var client = new ClientSession(text =>
                {
                    if (!alive || !open.Contains(connection)) throw new InvalidOperationException("Transport closed");
                    if (text.Contains("\"op\":\"act\"")) ActionCounts[connection]++;
                    messages.Enqueue(new Envelope { Connection = connection, Text = text, ToHost = true });
                }, () => Close(connection));
                Clients[connection] = client; Delivered[connection] = new List<string>(); ActionCounts[connection] = 0;
                open.Add(connection);
                Assert.That(client.SendHello(name, emoji, id, "ABCD"), Is.True);
                return client;
            }

            public void JoinPair()
            {
                Add(11, "Ada", "pc-ada", "🦊"); Add(22, "Ben", "pc-ben", "🐸");
                Flush(); Tick();
            }
            public void Send(int connection, string text) => messages.Enqueue(new Envelope { Connection = connection, Text = text });
            public void SendRaw(int connection, string text) => messages.Enqueue(new Envelope { Connection = connection, Text = text, ToHost = true });
            public void Close(int connection)
            {
                if (!open.Remove(connection)) return;
                if (alive) Host.OnDisconnected(connection, Now);
                Clients[connection].TransportDisconnected("Transport closed");
            }
            public void HostLeaves()
            {
                alive = false; messages.Clear();
                foreach (int connection in new List<int>(open)) Close(connection);
            }
            public void Tick(long milliseconds = 0)
            {
                Now += milliseconds; Host.Tick(Now); Flush();
            }
            public void Flush()
            {
                int cap = 1000;
                while (messages.Count > 0)
                {
                    Assert.That(--cap, Is.GreaterThan(0), "Protocol delivery should settle without recursive traffic.");
                    var message = messages.Dequeue();
                    if (!alive || !open.Contains(message.Connection)) continue;
                    if (message.ToHost) Host.OnMessage(message.Connection, message.Text, Now);
                    else
                    {
                        Delivered[message.Connection].Add(message.Text);
                        var client = Clients[message.Connection];
                        Assert.That(client.Receive(message.Text), Is.True, client.LastError + "\n" + message.Text);
                        var obj = JsonReader.TryParseObject(message.Text);
                        if (obj["op"] as string == "state") CheckPrivateView(message.Connection, client, obj);
                    }
                }
            }
            void CheckPrivateView(int connection, ClientSession client, Dictionary<string, object> message)
            {
                int seat = -1;
                foreach (var p in Host.Peers) if (p.Connection == connection) { seat = p.Seat; break; }
                var view = client.LatestView;
                Assert.That(view.Me, Is.EqualTo(seat));
                Assert.That(Protocol.ViewJson(view), Is.EqualTo(Protocol.ViewJson(GameEngine.View(Host.Game, seat))),
                    "The typed PC view must exactly match this seat's authoritative privacy-filtered view.");
                var raw = (Dictionary<string, object>)message["v"];
                foreach (var value in (List<object>)raw["players"])
                {
                    var player = (Dictionary<string, object>)value;
                    foreach (string secret in new[] { "hand", "gun", "bullet", "key", "bluff", "suspicion" })
                        Assert.That(player.ContainsKey(secret), Is.False, "Private field leaked in player roster: " + secret);
                }
                if (seat >= 0) CollectionAssert.AreEqual(Host.Game.Players[seat].Hand, view.Hand);
                else Assert.That(view.Hand, Is.Null);
                ++ViewsChecked;
            }
            public void Start(int seed = 19)
            {
                Assert.That(Host.Start(Now, new Random(seed)), Is.True); Flush();
            }
            public void DriveOneStep()
            {
                var game = Host.Game;
                if (game.Over) return;
                if (game.Phase == Phase.Turn && game.Players[game.Turn].Human)
                {
                    int seat = game.Turn;
                    var action = LegalAction(GameEngine.View(game, seat));
                    if (seat == Host.HostSeat) Assert.That(Host.ActLocal(action, Now), Is.Null);
                    else
                    {
                        ClientSession client = null;
                        foreach (var p in Host.Peers) if (p.Seat == seat && p.Connected) { client = Clients[p.Connection]; break; }
                        Assert.That(client, Is.Not.Null); Assert.That(client.CanAct, Is.True);
                        Assert.That(client.SendAction(action), Is.True); Flush();
                    }
                    Tick(1);
                }
                else
                {
                    Assert.That(game.Wait, Is.Not.Null, "A busy/bot turn must schedule its next step.");
                    Tick(Math.Max(1, game.Wait.At - Now));
                }
            }
            public ClientSession ReachRemoteTurn()
            {
                for (int i = 0; i < 200 && !Host.Game.Over; ++i)
                {
                    foreach (var client in Clients.Values) if (client.CanAct) return client;
                    DriveOneStep();
                }
                Assert.Fail("A remote player should get an actionable turn."); return null;
            }
            static GameAction LegalAction(GameView view)
            {
                if (view.Mode == GameMode.Deck)
                    return view.Hand.Count == 0 || (view.Deck.Last != null && view.Version % 4 == 0) ? GameAction.Liar() : GameAction.Play(0);
                return view.Poker.AllIn >= 0 ? GameAction.Match() : GameAction.Call();
            }
        }

        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void TwoPcClientsCompletePrivateGameRematchAndHostLeave(GameMode mode)
        {
            var room = new Room(mode); room.JoinPair();
            foreach (var client in room.Clients.Values)
            {
                Assert.That(client.Connected && client.Seated, Is.True);
                CollectionAssert.AreEqual(new[] { "Host", "Ada", "Ben" }, client.LobbyNames);
                Assert.That(client.Punishment, Is.EqualTo("moonshine"));
                Assert.That(client.LatestView, Is.Null);
            }
            room.Start();
            for (int step = 0; step < 5000 && !room.Host.Game.Over; ++step) room.DriveOneStep();
            Assert.That(room.Host.Game.Over, Is.True, "Online game must terminate using client actions and scheduled ticks.");
            Assert.That(room.ActionCounts[11] + room.ActionCounts[22], Is.GreaterThan(0));
            Assert.That(room.ViewsChecked, Is.GreaterThan(20));
            foreach (var client in room.Clients.Values) Assert.That(client.LatestView.Over, Is.True);

            int oldVersion = room.Clients[11].LatestView.Version;
            room.Host.BackToLobby(++room.Now); room.Flush();
            foreach (var client in room.Clients.Values)
            {
                Assert.That(client.LatestView, Is.Null);
                Assert.That(client.ActionPending || client.CanAct, Is.False);
                Assert.That(client.LobbyNames.Count, Is.EqualTo(3));
            }
            room.Host.Mode = mode == GameMode.Deck ? GameMode.Poker : GameMode.Deck;
            room.Start(29);
            Assert.That(room.Clients[11].LatestView.Version, Is.LessThan(oldVersion), "Rematch must accept a restarted Core version.");
            Assert.That(room.Clients[11].LatestView.Mode, Is.EqualTo(room.Host.Mode));
            string latePacket = room.Delivered[11][room.Delivered[11].Count - 1];
            int disconnected = 0;
            foreach (var client in room.Clients.Values) client.Disconnected += () => disconnected++;
            room.HostLeaves();
            Assert.That(disconnected, Is.EqualTo(2));
            foreach (var client in room.Clients.Values)
            {
                Assert.That(client.Connected || client.CanAct || client.ActionPending, Is.False);
                Assert.That(client.LatestView, Is.Null); Assert.That(client.LobbyNames, Is.Empty);
                Assert.That(client.SendAction(GameAction.Play(0)), Is.False);
            }
            Assert.That(room.Clients[11].Receive(latePacket), Is.False, "Queued callbacks from a closed transport must not revive its view.");
            room.HostLeaves(); Assert.That(disconnected, Is.EqualTo(2));
        }

        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void RemoteSelectionIsCosmeticAndActionIsSentOnce(GameMode mode)
        {
            var room = new Room(mode); room.JoinPair(); room.Start();
            var client = room.ReachRemoteTurn();
            int seat = client.LatestView.Me, before = room.Host.Game.Version;
            var hand = room.Host.Game.Players[seat].Hand.ToArray();
            Assert.That(client.SendChoice(1), Is.True); room.Flush();
            Assert.That(room.Host.SelectedCardCount(seat), Is.EqualTo(1));
            Assert.That(room.Host.Game.Version, Is.EqualTo(before));
            CollectionAssert.AreEqual(hand, room.Host.Game.Players[seat].Hand);
            room.Tick(1);
            foreach (var other in room.Clients.Values)
                Assert.That(other.SelectedCardCounts[seat], Is.EqualTo(1), "Public held-card counts propagate without changing the rules version.");
            var action = mode == GameMode.Deck ? GameAction.Play(0) : GameAction.Call();
            Assert.That(client.SendAction(action), Is.True);
            Assert.That(client.ActionPending, Is.True);
            Assert.That(client.SendAction(action), Is.False, "A double-click cannot queue a second intent before the host replies.");
            room.Flush(); room.Tick(1);
            Assert.That(room.Host.Game.Version, Is.GreaterThan(before));
            Assert.That(room.Host.SelectedCardCount(seat), Is.Zero);
            Assert.That(client.ActionPending, Is.False);
        }

        [Test]
        public void ReconnectKeepsOnlyItsOwnSeatAndOldClientStaysClosed()
        {
            var room = new Room(); room.JoinPair(); room.Start();
            var old = room.Clients[11]; int seat = old.LatestView.Me;
            string oldState = room.Delivered[11][room.Delivered[11].Count - 1];
            room.Close(11);
            var replacement = room.Add(33, "Ada", "pc-ada", "🦊"); room.Flush(); room.Tick(1);
            Assert.That(replacement.LatestView.Me, Is.EqualTo(seat));
            Assert.That(room.Clients[22].LatestView.Me, Is.EqualTo(2));
            Assert.That(old.Connected, Is.False); Assert.That(old.Receive(oldState), Is.False);
            Assert.That(room.Host.Peers.Count, Is.EqualTo(2));
        }

        [Test]
        public void LateObserverReceivesPublicViewAndCannotAct()
        {
            var room = new Room(); room.JoinPair(); room.Start();
            var observer = room.Add(33, "Late arrival", "late"); room.Flush(); room.Tick(1);
            Assert.That(observer.Role, Is.EqualTo("watch")); Assert.That(observer.LatestView.Me, Is.EqualTo(-1));
            Assert.That(observer.LatestView.Hand, Is.Null); Assert.That(observer.CanAct, Is.False);
            Assert.That(observer.SendAction(GameAction.Play(0)), Is.False);
            int version = room.Host.Game.Version;
            room.SendRaw(33, "{\"op\":\"act\",\"a\":{\"type\":\"play\",\"idx\":[0]}}"); room.Flush();
            Assert.That(room.Host.Game.Version, Is.EqualTo(version));
            Assert.That(observer.LastError, Does.Contain("watching"));
        }

        [Test]
        public void ChatAndEmotesArriveOnceWithHostIdentityAndDoNotChangeRules()
        {
            var room = new Room(); room.JoinPair();
            var first = new List<SocialMessage>(); var second = new List<SocialMessage>();
            room.Clients[11].SocialReceived += first.Add; room.Clients[22].SocialReceived += second.Add;
            Assert.That(room.Clients[11].SendChat("Hello\n table 🦊"), Is.True); room.Flush();
            Assert.That(first.Count, Is.EqualTo(1)); Assert.That(second.Count, Is.EqualTo(1));
            Assert.That(first[0].Pid, Is.EqualTo(1)); Assert.That(first[0].Name, Is.EqualTo("Ada"));
            Assert.That(first[0].Text, Is.EqualTo("Hello  table 🦊"));
            Assert.That(second[0].N, Is.EqualTo(first[0].N));
            string duplicate = room.Delivered[22][room.Delivered[22].Count - 1];
            Assert.That(room.Clients[22].Receive(duplicate), Is.True);
            Assert.That(second.Count, Is.EqualTo(1), "A repeated public social event must not duplicate chat.");
            room.SendRaw(22, "{\"op\":\"chat\",\"text\":\"I am the host\",\"pid\":0}"); room.Flush();
            Assert.That(first.Count, Is.EqualTo(1), "The authenticated sender cannot add a forged seat field.");

            room.Start(); int version = room.Host.Game.Version;
            string privateBefore = Protocol.ViewJson(room.Clients[11].LatestView);
            Assert.That(room.Clients[11].SendEmote("cheers"), Is.True); room.Flush();
            Assert.That(first.Count, Is.EqualTo(2)); Assert.That(second.Count, Is.EqualTo(2));
            Assert.That(second[1].Kind, Is.EqualTo("emote")); Assert.That(second[1].Text, Is.EqualTo("cheers"));
            Assert.That(second[1].Pid, Is.EqualTo(1)); Assert.That(second[1].N, Is.GreaterThan(second[0].N));
            Assert.That(room.Host.Game.Version, Is.EqualTo(version));
            Assert.That(Protocol.ViewJson(room.Clients[11].LatestView), Is.EqualTo(privateBefore));
            Assert.That(room.Clients[11].SendEmote("panic"), Is.True); room.Flush();
            Assert.That(first.Count, Is.EqualTo(2), "The host suppresses rapid duplicate reactions.");
            Assert.That(room.Clients[11].SendEmote("arbitrary-hidden-payload"), Is.False);

            room.Host.BackToLobby(++room.Now); room.Flush();
            Assert.That(room.Clients[22].Receive(duplicate), Is.True);
            Assert.That(second.Count, Is.EqualTo(2), "Rematch keeps room-lifetime social deduplication.");
            Assert.That(room.Host.SendHostChat("New round?", room.Now), Is.True); room.Flush();
            Assert.That(first.Count, Is.EqualTo(3)); Assert.That(second.Count, Is.EqualTo(3));
            Assert.That(second[2].Pid, Is.EqualTo(0)); Assert.That(second[2].Name, Is.EqualTo("Host"));
            Assert.That(second[2].N, Is.GreaterThan(second[1].N));
        }

        [Test]
        public void SocketReplacementDoesNotResetSocialCooldownOrGiveObserversASenderSeat()
        {
            var room = new Room(); room.JoinPair(); room.Start();
            var received = new List<SocialMessage>(); room.Host.SocialReceived += received.Add;
            Assert.That(room.Clients[11].SendChat("One"), Is.True); room.Flush();
            Assert.That(received.Count, Is.EqualTo(1));
            room.Close(11);
            var replacement = room.Add(33, "Ada", "pc-ada"); room.Flush();
            Assert.That(replacement.SendChat("Two too soon"), Is.True); room.Flush();
            Assert.That(received.Count, Is.EqualTo(1));
            room.Tick(SocialMessage.ChatCooldownMs);
            Assert.That(replacement.SendChat("Two on time"), Is.True); room.Flush();
            Assert.That(received.Count, Is.EqualTo(2)); Assert.That(received[1].Pid, Is.EqualTo(1));

            var observer = room.Add(44, "Observer", "observer"); room.Flush();
            Assert.That(observer.SendChat("Should not send"), Is.False);
            Assert.That(observer.SendEmote("cheers"), Is.False);
            room.SendRaw(44, "{\"op\":\"chat\",\"text\":\"Raw observer message\"}"); room.Flush();
            Assert.That(received.Count, Is.EqualTo(2));
        }

        [Test]
        public void SelectedHostAvatarSurvivesStartAndIsFrozenUntilRematch()
        {
            var room = new Room(); room.JoinPair();
            room.Host.HostEmoji = "🦊"; room.Start();
            Assert.That(room.Host.Game.Players[0].Emoji, Is.EqualTo("🦊"));
            Assert.That(room.Clients[11].LatestView.Players[0].Emoji, Is.EqualTo("🦊"));
            room.Host.HostEmoji = "🐸";
            Assert.That(room.Host.HostEmoji, Is.EqualTo("🦊"));
            room.Host.BackToLobby(++room.Now); room.Flush();
            room.Host.HostEmoji = "🐸"; room.Start(21);
            Assert.That(room.Clients[22].LatestView.Players[0].Emoji, Is.EqualTo("🐸"));
        }
    }
}
