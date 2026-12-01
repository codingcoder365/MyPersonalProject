using System;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public sealed class GlamourRosterNetTests
    {
        sealed class Wire : IPeerTransport
        {
            public readonly List<string> Messages = new List<string>();
            public void Send(int connection, string text) => Messages.Add(text);
            public void Close(int connection) { }
            public string Last(string op) => Messages.Last(x => x.StartsWith("{\"op\":\"" + op + "\""));
        }

        [TestCase("🐱", GameMode.Deck)]
        [TestCase("🐺", GameMode.Deck)]
        [TestCase("🐱", GameMode.Poker)]
        [TestCase("🐺", GameMode.Poker)]
        public void NewAvatarSurvivesPhoneHelloPrivateViewAndScoreMetadataWithoutChangingTheDeal(string emoji, GameMode mode)
        {
            var wire = new Wire();
            var room = new HostSession(wire, new Random(9), "ABCD") { Mode = mode };
            room.OnMessage(1, new JsonWriter().BeginObject().Prop("op", "hello").Prop("code", "ABCD")
                .Prop("id", "private-reconnect-key").Prop("name", "Player").Prop("emoji", emoji).EndObject().ToString(), 0);
            Assert.That(room.Start(0, new Random(1234)), Is.True);
            room.Tick(Timing.Round + 1);
            var client = new ClientSession(_ => { });
            Assert.That(client.Receive(wire.Last("welcome")), Is.True, client.LastError);
            Assert.That(client.Receive(wire.Last("state")), Is.True, client.LastError);
            Assert.That(client.LatestView.Players[0].Emoji, Is.EqualTo(emoji));
            Assert.That(client.LatestView.Hand, Is.EqualTo(room.Game.Players[0].Hand));
            Assert.That(client.Scores.Single(row => row.Human).Emoji, Is.EqualTo(emoji));
            Assert.That(wire.Last("state"), Does.Not.Contain("private-reconnect-key"));

            var baseline = GameEngine.Create(mode, new[] { new HumanSeat("Player", "🦝", "unused") }, 0, new Random(1234));
            GameEngine.Tick(baseline, Timing.Round + 1);
            Assert.That(room.Game.Turn, Is.EqualTo(baseline.Turn));
            for (int i = 0; i < 4; i++)
            {
                Assert.That(room.Game.Players[i].Hand, Is.EqualTo(baseline.Players[i].Hand));
                Assert.That(room.Game.Players[i].Gun.Bullet, Is.EqualTo(baseline.Players[i].Gun.Bullet));
                Assert.That(room.Game.Players[i].Bluff, Is.EqualTo(baseline.Players[i].Bluff));
                Assert.That(room.Game.Players[i].Suspicion, Is.EqualTo(baseline.Players[i].Suspicion));
                if (i > 0) Assert.That(room.Game.Players[i].Emoji, Is.EqualTo(baseline.Players[i].Emoji));
            }
            Assert.That(Protocol.CleanEmoji("unrecognized avatar"), Is.EqualTo("🦝"));
        }
    }
}
