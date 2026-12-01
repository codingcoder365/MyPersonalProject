using System;
using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public sealed class ClientSessionTests
    {
        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void ReaderRoundTripsAllPublicAndPrivateViewsThroughCompleteGames(GameMode mode)
        {
            var scenes = new HashSet<SceneKind>(); var pulls = new HashSet<PullStage>();
            for (int seed = 1; seed <= 4; seed++)
            {
                var game = NewGame(mode, seed); var rng = new Random(seed * 51); long now = 0;
                for (int step = 0; step < 3000; step++)
                {
                    for (int seat = -1; seat < 4; seat++)
                    {
                        string wire = Protocol.ViewJson(GameEngine.View(game, seat));
                        Assert.IsTrue(ViewReader.TryRead(wire, out var view, out var error), mode + " / " + seed + " / " + step + ": " + error);
                        Assert.AreEqual(wire, Protocol.ViewJson(view), "typed parsing preserves the actual host contract");
                        if (seat < 0) Assert.IsNull(view.Hand);
                    }
                    if (game.Scene != null) { scenes.Add(game.Scene.Kind); if (game.Scene.Kind == SceneKind.Pull) pulls.Add(game.Scene.Stage); }
                    if (game.Over) break;
                    if (game.Phase == Phase.Turn)
                    {
                        int seat = game.Turn;
                        var action = mode == GameMode.Deck ?
                            (game.Players[seat].Hand.Count == 0 || game.Deck.Last != null && rng.Next(3) == 0 ? GameAction.Liar() : GameAction.Play(0)) :
                            game.Poker.AllIn >= 0 ? GameAction.Match() : rng.Next(8) == 0 ? GameAction.AllIn() : GameAction.Call();
                        Assert.IsNull(GameEngine.Act(game, seat, action, now));
                    }
                    else { now = Math.Max(now + 1, game.Wait.At); GameEngine.Tick(game, now); }
                }
                Assert.IsTrue(game.Over);
            }
            Assert.That(scenes, Does.Contain(mode == GameMode.Deck ? SceneKind.DeckReveal : SceneKind.Showdown));
            Assert.That(pulls, Does.Contain(PullStage.Spin)); Assert.That(pulls, Does.Contain(PullStage.Result));
        }

        [TestCase("players5")]
        [TestCase("players3")]
        [TestCase("duplicateSeat")]
        [TestCase("hand6")]
        [TestCase("cardRank")]
        [TestCase("fractionalTurn")]
        [TestCase("badMode")]
        [TestCase("badPhase")]
        [TestCase("hiddenGun")]
        [TestCase("otherHand")]
        [TestCase("spectatorHand")]
        [TestCase("earlyOutcome")]
        [TestCase("hugeMessage")]
        [TestCase("missingField")]
        public void ReaderRejectsMalformedOrPrivateFieldsAtomically(string fault)
        {
            var d = Raw(LocalView(GameMode.Deck)); var players = Arr(d["players"]);
            switch (fault)
            {
                case "players5": players.Add(players[0]); break;
                case "players3": players.RemoveAt(3); break;
                case "duplicateSeat": Obj(players[1])["pid"] = 0d; break;
                case "hand6": Arr(d["hand"]).Add("K"); break;
                case "cardRank": Arr(d["hand"])[0] = "X"; break;
                case "fractionalTurn": d["turn"] = .5d; break;
                case "badMode": d["mode"] = "other"; break;
                case "badPhase": d["phase"] = "spin"; break;
                case "hiddenGun": Obj(players[0])["gun"] = JsonReader.Parse("{\"bullet\":2}"); break;
                case "otherHand": Obj(players[1])["hand"] = new List<object> { "Q" }; break;
                case "spectatorHand": d["me"] = -1d; break;
                case "earlyOutcome": d["scene"] = JsonReader.Parse("{\"id\":9,\"kind\":\"pull\",\"pid\":0,\"why\":\"folded\",\"odds\":\"1 in 6\",\"stage\":\"spin\",\"dead\":true}"); break;
                case "hugeMessage": d["msg"] = new string('a', 2049); break;
                case "missingField": d.Remove("players"); break;
            }
            Assert.IsFalse(ViewReader.TryRead(d, out var view, out var error), fault);
            Assert.IsNull(view); Assert.IsNotEmpty(error);
        }

        [Test]
        public void ReaderBoundsPokerCardsRowsAndVisibleBoard_WithoutAcceptingUndealtCards()
        {
            var d = Raw(LocalView(GameMode.Poker));
            Obj(d["poker"])["board"] = JsonReader.Parse("[{\"r\":14,\"s\":0}]");
            Assert.IsFalse(ViewReader.TryRead(d, out _, out _), "pre-flop cannot expose a hidden board card");
            d = Raw(LocalView(GameMode.Poker)); Obj(Arr(d["hand"])[0])["s"] = 4d;
            Assert.IsFalse(ViewReader.TryRead(d, out _, out _));
            d = Raw(LocalView(GameMode.Poker)); Obj(Arr(d["hand"])[0])["r"] = double.NaN;
            Assert.IsFalse(ViewReader.TryRead(d, out _, out _));
            d = Raw(LocalView(GameMode.Poker)); Obj(d["poker"])["deck"] = new List<object>();
            Assert.IsFalse(ViewReader.TryRead(d, out _, out _), "the undealt deck is never a view field");
            var scene = Obj(JsonReader.Parse("{\"id\":4,\"kind\":\"showdown\",\"board\":[{\"r\":2,\"s\":0},{\"r\":3,\"s\":0},{\"r\":4,\"s\":0},{\"r\":5,\"s\":0},{\"r\":6,\"s\":0}],\"rows\":[],\"winners\":[0]}"));
            var row = JsonReader.Parse("{\"pid\":0,\"hand\":[{\"r\":7,\"s\":0},{\"r\":8,\"s\":0}],\"name\":\"Straight\",\"win\":true}");
            for (int i = 0; i < 5; i++) Arr(scene["rows"]).Add(row);
            d = Raw(LocalView(GameMode.Poker)); d["scene"] = scene;
            Assert.IsFalse(ViewReader.TryRead(d, out _, out _), "showdown rows are bounded to four seats");
            Assert.IsFalse(ViewReader.TryRead(new string(' ', ViewReader.MaxJsonCharacters + 1), out _, out _));
            Assert.IsFalse(ViewReader.TryRead("{bad json", out _, out _));
        }

        [Test]
        public void ReaderOwnsItsSnapshot_AndRetainsAllStandardCardRanksAndSuits()
        {
            for (int rank = 2; rank <= 14; rank++) for (int suit = 0; suit < 4; suit++)
            {
                var d = Raw(LocalView(GameMode.Poker));
                var rawCard = Obj(Arr(d["hand"])[0]); rawCard["r"] = (double)rank; rawCard["s"] = (double)suit;
                Assert.IsTrue(ViewReader.TryRead(d, out var view, out var error), error);
                Assert.AreEqual(new Card(rank, suit), view.Hand[0]);
                rawCard["r"] = 1d; Arr(d["hand"]).Clear();
                Assert.AreEqual(new Card(rank, suit), view.Hand[0], "input buffers must not own the typed snapshot");
            }
        }

        [Test]
        public void ClientDispatchesWelcomeLobbyStateAndError_WithCosmeticMetadataOutsideCore()
        {
            var sent = new List<string>(); var client = Connected(sent); int lobbies = 0, states = 0, errors = 0;
            client.LobbyReceived += () => lobbies++; client.StateReceived += _ => states++; client.ErrorReceived += _ => errors++;
            Assert.IsTrue(client.Receive(Lobby("moonshine"))); Assert.AreEqual(1, lobbies);
            Assert.AreEqual("moonshine", client.Punishment); Assert.AreEqual("ABCD", client.Code); Assert.AreEqual(7, client.You);
            CollectionAssert.AreEqual(new[] { "P0", "P1" }, client.LobbyNames); Assert.IsTrue(client.Seated);
            Assert.IsTrue(client.Receive(State(LocalView(GameMode.Deck), "moonshine"))); Assert.AreEqual(1, states);
            Assert.AreEqual("player", client.Role); Assert.IsNotNull(client.LatestView.Hand); Assert.IsTrue(client.CanAct);
            client.Receive("{\"op\":\"err\",\"e\":\"Not your turn.\"}");
            Assert.AreEqual(1, errors); Assert.AreEqual("Not your turn.", client.LastError);
            Assert.IsTrue(client.Receive(State(LocalView(GameMode.Deck), null)));
            Assert.AreEqual("revolver", client.Punishment, "old hosts without metadata keep their established style");
        }

        [Test]
        public void ClientRejectsBadStatesWithoutReplacingItsView_AndResetsVersionOnRematch()
        {
            var client = Connected(new List<string>()); var first = LocalView(GameMode.Deck); first.Version = 100;
            Assert.IsTrue(client.Receive(State(first))); var accepted = client.LatestView;
            Assert.IsFalse(client.Receive(State(first, "revolver", "watch")), "watch envelopes must not carry a player's private view");
            Assert.AreSame(accepted, client.LatestView);
            Assert.IsFalse(client.Receive("{\"op\":\"state\",\"role\":\"player\",\"v\":{}}")); Assert.AreSame(accepted, client.LatestView);
            var lower = LocalView(GameMode.Deck); lower.Version = 99;
            Assert.IsFalse(client.Receive(State(lower))); Assert.AreSame(accepted, client.LatestView);
            int revision = client.Version;
            Assert.IsTrue(client.Receive(Lobby("moonshine"))); Assert.IsNull(client.LatestView); Assert.Greater(client.Version, revision);
            lower.Version = 1; Assert.IsTrue(client.Receive(State(lower))); Assert.AreEqual(1, client.LatestView.Version);
        }

        [Test]
        public void ClientSendsOnlyLegalShapedIntent_DeduplicatesPendingActionsAndPreservesHeartbeatPending()
        {
            var sent = new List<string>(); var client = Connected(sent); var view = LocalView(GameMode.Deck);
            client.Receive(State(view)); sent.Clear();
            Assert.IsTrue(client.SendChoice(2)); Assert.IsTrue(client.SendChoice(2)); Assert.IsFalse(client.SendChoice(4));
            Assert.IsFalse(client.SendAction(GameAction.Play(0, 0))); Assert.IsFalse(client.SendAction(GameAction.Call()));
            Assert.AreEqual(1, sent.Count); Assert.AreEqual("{\"op\":\"choice\",\"count\":2}", sent[0]);
            Assert.IsTrue(client.SendAction(GameAction.Play(0, 2))); Assert.IsTrue(client.ActionPending);
            Assert.AreEqual("{\"op\":\"choice\",\"count\":0}", sent[1]);
            Assert.AreEqual("{\"op\":\"act\",\"a\":{\"type\":\"play\",\"idx\":[0,2]}}", sent[2]);
            client.Receive(State(view)); Assert.IsTrue(client.ActionPending, "same-version keepalive is not an action acknowledgement");
            Assert.IsFalse(client.SendAction(GameAction.Play(1))); Assert.IsFalse(client.SendChoice(1)); Assert.AreEqual(3, sent.Count);
            client.Receive("{\"op\":\"err\",\"e\":\"Try again.\"}"); Assert.IsFalse(client.ActionPending);
            Assert.IsTrue(client.SendAction(GameAction.Play(1)));
            view.Version++; client.Receive(State(view)); Assert.IsFalse(client.ActionPending);
        }

        [Test]
        public void ClientSpectatorsCannotAct_PokerChoiceIsOneBack_AndDisconnectErasesPrivateState()
        {
            var sent = new List<string>(); int closes = 0, disconnected = 0;
            var client = new ClientSession(sent.Add, () => closes++); client.Disconnected += () => disconnected++;
            client.SendHello("P0", "🦝", "steam-id", "ABCD"); client.Receive(Welcome);
            var poker = LocalView(GameMode.Poker); client.Receive(State(poker)); sent.Clear();
            Assert.IsFalse(client.SendChoice(2)); Assert.IsTrue(client.SendChoice(1));
            Assert.IsFalse(client.SendAction(GameAction.Switch(2))); Assert.IsTrue(client.SendAction(GameAction.Switch(0)));
            var spectator = GameEngine.View(NewGame(GameMode.Deck, 9), -1);
            client.Receive(Lobby("revolver")); client.Receive(State(spectator)); sent.Clear();
            Assert.IsNull(client.LatestView.Hand); Assert.IsFalse(client.SendAction(GameAction.Liar())); Assert.IsFalse(client.SendChoice(1)); Assert.IsEmpty(sent);
            client.Disconnect(); client.TransportDisconnected("late close");
            Assert.AreEqual(1, closes); Assert.AreEqual(1, disconnected); Assert.IsFalse(client.Connected); Assert.IsNull(client.LatestView);
            Assert.IsFalse(client.Receive(State(poker)), "old socket callbacks cannot restore a disconnected private hand");
        }

        [Test]
        public void ClientReplacementClosesOnce_AndRealHostSessionUsesTheSameHandshakeAndPrivateView()
        {
            var wire = new Loopback(); var host = new HostSession(wire, new Random(3), "ABCD");
            long now = 0; var client = new ClientSession(text => host.OnMessage(7, text, now), () => wire.Closes++);
            wire.Client = client;
            Assert.IsTrue(client.SendHello("Local", "🦊", "authenticated-steam-id", "ABCD")); Assert.IsTrue(client.Connected);
            host.Tick(now); Assert.AreEqual("Local", client.LobbyNames[0]);
            Assert.IsTrue(host.Start(now, new Random(8))); host.Game.Wait.Starter = 0; now = host.Game.Wait.At; host.Tick(now);
            Assert.AreEqual(0, client.LatestView.Me); Assert.AreEqual(5, client.LatestView.Hand.Count);
            Assert.IsTrue(client.SendAction(GameAction.Play(0))); now += 101; host.Tick(now);
            Assert.AreEqual(4, client.LatestView.Hand.Count); Assert.IsFalse(client.ActionPending);
            client.Receive("{\"op\":\"replaced\",\"reason\":\"Joined elsewhere.\"}");
            Assert.AreEqual(1, wire.Closes); Assert.IsNull(client.LatestView); Assert.IsFalse(client.Connected);
        }

        const string Welcome = "{\"op\":\"welcome\",\"code\":\"ABCD\",\"you\":7}";
        static ClientSession Connected(List<string> sent)
        { var c = new ClientSession(sent.Add); c.SendHello("P0", "🦝", "id", "ABCD"); Assert.IsTrue(c.Receive(Welcome)); return c; }
        static string Lobby(string punishment) => "{\"op\":\"lobby\",\"code\":\"ABCD\",\"mode\":\"deck\",\"punishment\":\"" + punishment + "\",\"seated\":true,\"waiting\":0,\"names\":[\"P0\",\"P1\"]}";
        static string State(GameView view, string punishment = "revolver", string role = null) =>
            "{\"op\":\"state\",\"role\":\"" + (role ?? (view.Me < 0 ? "watch" : "player")) + "\"," +
            (punishment == null ? "" : "\"punishment\":\"" + punishment + "\",") + "\"v\":" + Protocol.ViewJson(view) + "}";
        static Game NewGame(GameMode mode, int seed)
        { var humans = new List<HumanSeat>(); for (int i = 0; i < 4; i++) humans.Add(new HumanSeat("P" + i, "🦝", "key" + i)); return GameEngine.Create(mode, humans, 0, new Random(seed)); }
        static GameView LocalView(GameMode mode)
        { var g = NewGame(mode, 3); GameEngine.Tick(g, g.Wait.At); return GameEngine.View(g, g.Turn); }
        static Dictionary<string, object> Raw(GameView view) => Obj(JsonReader.Parse(Protocol.ViewJson(view)));
        static Dictionary<string, object> Obj(object value) => (Dictionary<string, object>)value;
        static List<object> Arr(object value) => (List<object>)value;
        sealed class Loopback : IPeerTransport
        {
            public ClientSession Client; public int Closes;
            public void Send(int connection, string text) { Assert.IsTrue(Client.Receive(text), Client.LastError); }
            public void Close(int connection) { Closes++; Client.TransportDisconnected(); }
        }
    }
}
