using System;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    /// <summary>Placement points, ties, The House, awards, and their bounded, backward-compatible wire format.</summary>
    public sealed class RoomPointsAndAwardsTests
    {
        static Game Table(int humans)
        {
            var seats = Enumerable.Range(0, humans).Select(i => new HumanSeat("P" + i, "🦝", "k" + i)).ToList();
            return GameEngine.Create(GameMode.Deck, seats, 0, new Random(9), fillBots: humans == 4 ? true : false);
        }

        static string[] Keys(int n) => Enumerable.Range(0, 4).Select(i => i < n ? "human:" + i : null).ToArray();

        /// <summary>End a match: seats in <paramref name="outRounds"/> with a positive round are out; one survivor wins.</summary>
        static void Finish(Game g, int winner, params int[] outRounds)
        {
            for (int i = 0; i < outRounds.Length; i++)
                if (outRounds[i] > 0) { g.Players[i].Alive = false; g.Players[i].OutRound = outRounds[i]; }
            g.Over = true;
            g.Result = winner >= 0 ? new GameResult { Winner = winner, Name = g.Players[winner].Name, Emoji = g.Players[winner].Emoji }
                                   : new GameResult { Winner = -1, Name = "The House", Emoji = "😈" };
        }

        [Test]
        public void PlacementPointsGiveOnePerOpponentOutlasted()
        {
            var scores = new SessionScores();
            var g = Table(4);
            scores.Begin(g, Keys(4));
            Finish(g, 2, 1, 3, 0, 2);                           // P0 out first, P3 next, P1 last, P2 wins
            Assert.That(scores.Record(g), Is.True);
            int Points(string name) => scores.Rows.Single(r => r.Name == name).Points;
            Assert.That(Points("P2"), Is.EqualTo(3));
            Assert.That(Points("P1"), Is.EqualTo(2));
            Assert.That(Points("P3"), Is.EqualTo(1));
            Assert.That(Points("P0"), Is.EqualTo(0));
            Assert.That(scores.Rows.Select(r => r.Name).ToArray(), Is.EqualTo(new[] { "P2", "P1", "P3", "P0" }), "ranked by points");
            Assert.That(scores.Record(g), Is.False, "a match is recorded once");
        }

        [Test]
        public void SameRoundEliminationsTieAndTheHouseTakesTheWinnersShare()
        {
            var scores = new SessionScores();
            var g = Table(4);
            scores.Begin(g, Keys(4));
            Finish(g, 3, 2, 2, 1, 0);                           // P0 and P1 out in the same round: they tie
            scores.Record(g);
            Assert.That(scores.Rows.Single(r => r.Name == "P0").Points, Is.EqualTo(1));
            Assert.That(scores.Rows.Single(r => r.Name == "P1").Points, Is.EqualTo(1));

            var h = Table(2);
            scores.Begin(h, Keys(2));
            Finish(h, -1, 1, 1);
            scores.Record(h);
            var house = scores.Rows.Single(r => r.Name == "The House");
            Assert.That(house.Wins, Is.EqualTo(1));
            Assert.That(house.Points, Is.EqualTo(1), "two-player table: the winner's share is one point");
        }

        [Test]
        public void AwardsGoToTheBestHumanAndAccumulateOverTheNight()
        {
            var scores = new SessionScores();
            var g = Table(2);
            scores.Begin(g, Keys(2));
            g.Players[0].LiesTold = 4; g.Players[0].LiesCaught = 1;      // 3 lies got through
            g.Players[1].GoodCalls = 2; g.Players[1].BadCalls = 1; g.Players[1].ShotsSurvived = 2;
            Finish(g, 1, 1, 0);
            scores.Record(g);
            var p0 = scores.Rows.Single(r => r.Name == "P0");
            var p1 = scores.Rows.Single(r => r.Name == "P1");
            Assert.That(p0.Awards, Does.Contain("Smooth Talker ×3"));
            Assert.That(p1.Awards, Is.SupersetOf(new[] { "Eagle Eye ×2", "Nine Lives ×2", "Wrongful Accuser ×1" }));

            var next = Table(2);
            scores.Begin(next, Keys(2));
            next.Players[0].GoodCalls = 3;
            Finish(next, 0, 0, 1);
            scores.Record(next);
            Assert.That(scores.Rows.Single(r => r.Name == "P0").Awards, Does.Contain("Eagle Eye ×3"), "totals carry across rematches");
            Assert.That(scores.Rows.Single(r => r.Name == "P1").Awards, Has.None.StartsWith("Eagle Eye"));
            Assert.That(scores.Rows.Where(r => !r.Human).SelectMany(r => r.Awards), Is.Empty, "bots and The House never take awards");
        }

        [Test]
        public void WireCarriesPointsAndAwards_ParserStaysBoundedAndAcceptsOlderHosts()
        {
            var w = new JsonWriter().BeginObject().Prop("op", "lobby").Prop("code", "ABCD").Prop("mode", "deck").Prop("seated", true)
                .Prop("waiting", 0).Name("names").BeginArray().Value("P0").Value("P1").EndArray().Prop("matches", 1);
            Protocol.WriteScores(w, new[] { new ScoreEntry(1, "P0", "🦝", 1, true, 3, new[] { "Eagle Eye ×2" }) });
            string json = w.EndObject().ToString();
            Assert.That(json, Does.Contain("\"points\":3").And.Contain("\"awards\":[\"Eagle Eye ×2\"]"));

            var client = new ClientSession(_ => { });
            Assert.That(client.Receive("{\"op\":\"welcome\",\"code\":\"ABCD\",\"you\":1}"), Is.True);
            Assert.That(client.Receive(json), Is.True, client.LastError);
            Assert.That(client.Scores[0].Points, Is.EqualTo(3));
            Assert.That(client.Scores[0].Awards, Is.EqualTo(new[] { "Eagle Eye ×2" }));

            const string lobby = "{\"op\":\"lobby\",\"code\":\"ABCD\",\"mode\":\"deck\",\"seated\":true,\"waiting\":0,\"names\":[\"P1\",\"P2\"],\"matches\":1,\"scores\":[";
            Assert.That(client.Receive(lobby + "{\"id\":1,\"name\":\"P1\",\"emoji\":\"a\",\"wins\":1,\"human\":true}]}"), Is.True, "older hosts omit points/awards");
            Assert.That(client.Scores[0].Points, Is.Zero);
            Assert.That(client.Receive(lobby + "{\"id\":1,\"name\":\"P1\",\"emoji\":\"a\",\"wins\":1,\"human\":true,\"points\":13}]}"), Is.False, "max 12 aggregate identity points per game");
            Assert.That(client.Receive(lobby + "{\"id\":1,\"name\":\"P1\",\"emoji\":\"a\",\"wins\":1,\"human\":true,\"awards\":[\"" + new string('x', 41) + "\"]}]}"), Is.False);
            Assert.That(client.Receive(lobby + "{\"id\":1,\"name\":\"P1\",\"emoji\":\"a\",\"wins\":1,\"human\":true,\"awards\":[1]}]}"), Is.False);
        }
    }
}
