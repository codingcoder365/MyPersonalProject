using System;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    /// <summary>Complete matches through the real host/client wire contract; no hand/outcome mutations.</summary>
    public sealed class GameNightPartyLifecycleTests
    {
        sealed class Room : IPeerTransport
        {
            public readonly HostSession Host;
            public readonly Dictionary<int, ClientSession> Clients = new Dictionary<int, ClientSession>();
            public long Now;
            public Room(GameMode mode, bool bots, int seed)
            {
                Host = new HostSession(this, new Random(seed), "ABCD") {
                    Mode = mode, FillEmptySeats = bots, PhoneControlsEnabled = true, PushIntervalMs = 0
                };
                Host.PhoneCommandRequested += command => {
                    if (command == "start") {
                        if (Host.ShowQuickRules) Assert.That(Host.SetBriefing(true), Is.True);
                        else Assert.That(Host.Start(Now), Is.True);
                    }
                    else if (command == "continue") {
                        Host.SetBriefing(false); Host.ShowQuickRules = false;
                        Assert.That(Host.Start(Now), Is.True);
                    }
                    else if (command == "rematch") Host.BackToLobby(Now);
                };
            }
            public void Send(int connection, string text)
            {
                Assert.That(Clients[connection].Receive(text), Is.True,
                    "Every actual host envelope must parse: " + Clients[connection].LastError);
            }
            public void Close(int connection) { }
            public void Join(int connection)
            {
                var client = new ClientSession(json => Host.OnMessage(connection, json, Now));
                Clients.Add(connection, client);
                Assert.That(client.SendHello("Family " + connection, "🦝", "private-family-token-" + connection, Host.Code), Is.True);
                Host.Tick(Now);
            }
            public void Command(string fields)
            {
                Host.OnMessage(1, "{\"op\":\"room\"," + fields + "}", ++Now);
                Host.Tick(Now);
            }
            public void Start()
            {
                Command("\"action\":\"start\"");
                if (Host.BriefingActive) {
                    Assert.That(Host.Game, Is.Null, "The first-game TV guide must not deal behind the page.");
                    Assert.That(Clients.Values.All(c => c.BriefingActive && c.LatestView == null), Is.True);
                    Command("\"action\":\"continue\"");
                }
                Assert.That(Host.InGame, Is.True);
                Assert.That(Host.HostSeat, Is.EqualTo(-1));
            }
            public void Complete(int seed)
            {
                var actions = new Random(seed);
                int steps = 0;
                while (!Host.Game.Over && steps++ < 6000)
                {
                    var game = Host.Game;
                    if (game.Phase == Phase.Turn && game.Players[game.Turn].Human) {
                        var peer = Host.Peers.Single(p => p.Seat == game.Turn);
                        var client = Clients[peer.Connection];
                        Assert.That(client.CanAct, Is.True, "A live human turn must reach its phone.");
                        CollectionAssert.AreEqual(game.Players[game.Turn].Hand, client.LatestView.Hand);
                        var action = Choose(client.LatestView, actions);
                        Assert.That(client.SendAction(action), Is.True, action.ToString());
                        Assert.That(client.LastError, Is.Null, action.ToString());
                        Now++;
                    }
                    else {
                        Assert.That(game.Wait, Is.Not.Null, "A non-human phase cannot stall without a scheduled step.");
                        Now = Math.Max(Now + 1, game.Wait.At);
                    }
                    Host.Tick(Now);
                    foreach (var peer in Host.Peers) {
                        var view = Clients[peer.Connection].LatestView;
                        Assert.That(view, Is.Not.Null);
                        Assert.That(view.Me, Is.EqualTo(peer.Seat));
                        CollectionAssert.AreEqual(game.Players[peer.Seat].Hand, view.Hand);
                        Assert.That(view.Players.Count(p => p.Participating), Is.EqualTo(game.Players.Count(p => p.Participating)));
                    }
                }
                Assert.That(Host.Game.Over, Is.True, "Legal phone actions/bot waits must finish without engine mutations.");
                Assert.That(Clients.Values.All(c => c.LatestView.Over && !c.CanAct), Is.True);
            }
        }

        [TestCase(GameMode.Deck, 2, false)] [TestCase(GameMode.Deck, 3, false)] [TestCase(GameMode.Deck, 4, false)]
        [TestCase(GameMode.Poker, 2, false)] [TestCase(GameMode.Poker, 3, false)] [TestCase(GameMode.Poker, 4, false)]
        [TestCase(GameMode.Deck, 1, true)] [TestCase(GameMode.Deck, 2, true)] [TestCase(GameMode.Deck, 3, true)] [TestCase(GameMode.Deck, 4, true)]
        [TestCase(GameMode.Poker, 1, true)] [TestCase(GameMode.Poker, 2, true)] [TestCase(GameMode.Poker, 3, true)] [TestCase(GameMode.Poker, 4, true)]
        public void CompletePhoneMatches_RematchIntoOtherMode_RetainExactlyOneScorePerGame(GameMode mode, int humans, bool bots)
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var room = new Room(mode, bots, seed * 73);
                for (int i = 1; i <= humans; i++) room.Join(i);
                for (int match = 1; match <= 2; match++)
                {
                    room.Start();
                    Assert.That(room.Host.Game.Players.Count(p => p.Participating), Is.EqualTo(bots ? 4 : humans));
                    Assert.That(room.Host.Game.Players.Count(p => p.Human), Is.EqualTo(humans));
                    room.Complete(seed * 107 + match);
                    Assert.That(room.Host.Matches, Is.EqualTo(match));
                    Assert.That(room.Host.Scores.Sum(s => s.Wins), Is.EqualTo(match));
                    Assert.That(room.Clients[1].IsPhoneHost, Is.True, "An eliminated phone owner retains rematch control.");
                    for (int replay = 0; replay < 3; replay++) { room.Host.MarkDirty(); room.Host.Tick(++room.Now); }
                    Assert.That(room.Host.Matches, Is.EqualTo(match), "Repeated result pushes cannot award duplicate wins.");
                    room.Command("\"action\":\"rematch\"");
                    Assert.That(room.Host.Game, Is.Null);
                    Assert.That(room.Clients.Values.All(c => c.LatestView == null && !c.ActionPending && c.Matches == match), Is.True);
                    string next = room.Host.Mode == GameMode.Deck ? "poker" : "deck";
                    room.Command("\"action\":\"configure\",\"mode\":\"" + next + "\"");
                    Assert.That(Protocol.ModeName(room.Host.Mode), Is.EqualTo(next));
                    Assert.That(room.Host.ShowQuickRules, Is.False, "A normal rematch does not unexpectedly replay the first-game guide.");
                }
            }
        }

        static GameAction Choose(GameView v, Random random)
        {
            if (v.Mode == GameMode.Deck)
            {
                bool mayCall = v.Deck.Last != null && v.Deck.Last.Pid != v.Me;
                if (mayCall && (v.Hand.Count == 0 || random.NextDouble() < .46)) return GameAction.Liar();
                return GameAction.Play(Enumerable.Range(0, random.Next(1, Math.Min(3, v.Hand.Count) + 1)).ToArray());
            }
            if (v.Poker.AllIn >= 0) return random.NextDouble() < .62 ? GameAction.Match() : GameAction.Fold();
            double n = random.NextDouble();
            if (!v.Switched && v.Poker.Stage <= 1 && n < .10) return GameAction.Switch(random.Next(2));
            if (!v.CowardUsed && n < .16) return GameAction.Coward();
            return n < .34 ? GameAction.AllIn() : n < .54 ? GameAction.Fold() : GameAction.Call();
        }
    }
}
