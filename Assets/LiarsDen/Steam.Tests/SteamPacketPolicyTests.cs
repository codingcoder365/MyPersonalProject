using System;
using System.Text;
using System.Collections.Generic;
using LiarsDen.Net;
using NUnit.Framework;

namespace LiarsDen.Steam.Tests
{
    public sealed class SteamPacketPolicyTests
    {
        sealed class CaptureTransport : IPeerTransport
        {
            public readonly List<int> Closed = new List<int>();
            public void Send(int connection, string text) { }
            public void Close(int connection) { Closed.Add(connection); }
        }

        [Test]
        public void AuthenticatedBindingPreventsStealingAnotherHostSessionSeat()
        {
            var transport = new CaptureTransport();
            var host = new HostSession(transport, new Random(17), "ABCD") { HostPlays = true };
            const string spoof = "{\"op\":\"hello\",\"id\":\"11\",\"code\":\"ABCD\",\"name\":\"Crook\"}";
            Assert.That(SteamPacketPolicy.TryBindClientJson(spoof, 11, out var first), Is.True);
            Assert.That(SteamPacketPolicy.TryBindClientJson(spoof, 22, out var second), Is.True);
            host.OnMessage(1, first, 0); host.OnMessage(2, second, 0);
            Assert.That(host.Peers.Count, Is.EqualTo(2));
            Assert.That(host.Peers[0].ClientId, Is.EqualTo("11"));
            Assert.That(host.Peers[1].ClientId, Is.EqualTo("22"));
            Assert.That(transport.Closed, Is.Empty);
            host.OnMessage(3, second, 10);
            Assert.That(transport.Closed, Is.EqualTo(new[] { 2 }));
            Assert.That(host.Peers[0].Connection, Is.EqualTo(1));
            Assert.That(host.Peers[1].Connection, Is.EqualTo(3));
        }
        [Test]
        public void LobbyFilterSeparatesThisGameProtocolAndDevelopmentScope()
        {
            Assert.That(SteamPacketPolicy.MatchesLobby(SteamPacketPolicy.ProjectId, "3", "development-480", 480, 4, 2, "ABCD"), Is.True);
            Assert.That(SteamPacketPolicy.MatchesLobby("spacewar", "3", "development-480", 480, 4, 2, "ABCD"), Is.False);
            Assert.That(SteamPacketPolicy.MatchesLobby(SteamPacketPolicy.ProjectId, "1", "development-480", 480, 4, 2, "ABCD"), Is.False);
            Assert.That(SteamPacketPolicy.MatchesLobby(SteamPacketPolicy.ProjectId, "3", "app-12345", 480, 4, 2, "ABCD"), Is.False);
            Assert.That(SteamPacketPolicy.MatchesLobby(SteamPacketPolicy.ProjectId, "3", "development-480", 480, 20, 2, "ABCD"), Is.False);
            Assert.That(SteamPacketPolicy.MatchesLobby(SteamPacketPolicy.ProjectId, "3", "development-480", 480, 4, 5, "ABCD"), Is.False);
            Assert.That(SteamPacketPolicy.MatchesLobby(SteamPacketPolicy.ProjectId, "3", "development-480", 480, 4, 2, "abcd"), Is.False);
        }

        [TestCase("1", (byte)1)]
        [TestCase("2", (byte)2)]
        [TestCase("4", (byte)4)]
        public void MismatchedSchemaVersionsCannotDiscoverOrSendPackets(string advertisedVersion, byte packetVersion)
        {
            Assert.That(SteamPacketPolicy.ProtocolVersion, Is.EqualTo("3"));
            Assert.That(SteamPacketPolicy.MatchesLobby(SteamPacketPolicy.ProjectId, advertisedVersion,
                SteamPacketPolicy.Scope(480), 480, 4, 2, "ABCD"), Is.False,
                "Older strict readers reject deck composition; do not offer them as compatible rooms.");
            Assert.That(SteamPacketPolicy.MatchesLobby(SteamPacketPolicy.ProjectId, advertisedVersion,
                SteamPacketPolicy.Scope(12345), 12345, 4, 2, "ABCD"), Is.False);
            var packet = SteamPacketPolicy.EncodeJson("{\"op\":\"hello\"}");
            Assert.That(packet[3], Is.EqualTo(3));
            Assert.That(SteamPacketPolicy.TryDecode(packet, out _, out _), Is.True);
            packet[3] = packetVersion;
            Assert.That(SteamPacketPolicy.TryDecode(packet, out _, out _), Is.False,
                "The transport also rejects stale direct packets, not only browser discovery.");
        }

        [Test]
        public void ClaimedReconnectIdentityIsReplacedByAuthenticatedSteamId()
        {
            const ulong authenticated = 76561198012345678;
            Assert.That(SteamPacketPolicy.TryBindClientJson("{\"op\":\"hello\",\"id\":\"victim-seat\",\"code\":\"abcd\",\"name\":\"<Crook>\",\"emoji\":\"bad\"}", authenticated, out var bound), Is.True);
            var obj = JsonReader.TryParseObject(bound);
            Assert.That(obj["id"], Is.EqualTo(authenticated.ToString()));
            Assert.That(obj["code"], Is.EqualTo("ABCD"));
            Assert.That(obj["name"], Is.EqualTo("Crook"));
            Assert.That(obj["emoji"], Is.EqualTo("🦝"));
            Assert.That(bound, Does.Not.Contain("victim-seat"));
            Assert.That(SteamPacketPolicy.TryBindClientJson(bound, 0, out _), Is.False);
        }

        [Test]
        public void ClientsCannotInjectHostStateOrWelcome()
        {
            foreach (string op in new[] { "state", "lobby", "welcome", "error", "voice", "start" })
                Assert.That(SteamPacketPolicy.TryBindClientJson("{\"op\":\"" + op + "\"}", 42, out _), Is.False);
            Assert.That(SteamPacketPolicy.TryBindClientJson("{\"op\":\"choice\",\"count\":2}", 42, out _), Is.True);
            Assert.That(SteamPacketPolicy.TryBindClientJson("{\"op\":\"act\",\"a\":\"liar\"}", 42, out _), Is.True);
            Assert.That(SteamPacketPolicy.TryBindClientJson("{\"op\":\"emote\",\"id\":\"suspicious\"}", 42, out _), Is.True);
            Assert.That(SteamPacketPolicy.TryBindClientJson("{\"op\":\"chat\",\"text\":\"Nice bluff.\"}", 42, out _), Is.True);
        }

        [Test]
        public void UnicodeJsonRoundTripsAndInvalidUtf8DoesNotReachParser()
        {
            const string json = "{\"op\":\"hello\",\"name\":\"Fox 🦊\"}";
            Assert.That(SteamPacketPolicy.TryDecode(SteamPacketPolicy.EncodeJson(json), out var kind, out var payload), Is.True);
            Assert.That(kind, Is.EqualTo(SteamPacketPolicy.JsonKind));
            Assert.That(SteamPacketPolicy.DecodeJson(payload), Is.EqualTo(json));
            Assert.That(SteamPacketPolicy.DecodeJson(new byte[] { 0xc3, 0x28 }), Is.Null);
            Assert.That(SteamPacketPolicy.EncodeJson("\ud800"), Is.Null);
        }

        [Test]
        public void InvalidHeadersKindsAndOversizedPacketsAreRejected()
        {
            var packet = SteamPacketPolicy.EncodeJson("{}");
            packet[3] = 99;
            Assert.That(SteamPacketPolicy.TryDecode(packet, out _, out _), Is.False);
            packet[3] = SteamPacketPolicy.WireVersion; packet[4] = 255;
            Assert.That(SteamPacketPolicy.TryDecode(packet, out _, out _), Is.False);
            Assert.That(SteamPacketPolicy.TryDecode(new byte[SteamPacketPolicy.MaxJsonBytes + 6], out _, out _), Is.False);
            Assert.That(SteamPacketPolicy.EncodeVoice(new byte[SteamPacketPolicy.MaxVoiceBytes + 1]), Is.Null);
            Assert.That(SteamPacketPolicy.EncodeJson(new string('é', SteamPacketPolicy.MaxJsonBytes)), Is.Null);
        }

        [Test]
        public void DeepJsonIsRejectedBeforeRecursiveParsing()
        {
            string bomb = new string('[', 25) + "0" + new string(']', 25);
            Assert.That(SteamPacketPolicy.DecodeJson(Encoding.UTF8.GetBytes(bomb)), Is.Null);
            Assert.That(SteamPacketPolicy.TryBindClientJson(bomb, 42, out _), Is.False);
            Assert.That(SteamPacketPolicy.TryBindClientJson("{\"op\":\"hello\",\"name\":\"[[[[{{{{\"}", 42, out _), Is.True);
        }

        [Test]
        public void VoiceIdentityIsAddedOnlyByHostEnvelope()
        {
            var voice = new byte[] { 11, 22, 33, 44 };
            Assert.That(SteamPacketPolicy.TryDecode(SteamPacketPolicy.EncodeVoice(voice), out var kind, out var payload), Is.True);
            Assert.That(kind, Is.EqualTo(SteamPacketPolicy.VoiceToHostKind));
            Assert.That(payload, Is.EqualTo(voice));
            const ulong authenticated = 76561198012345678;
            Assert.That(SteamPacketPolicy.TryDecode(SteamPacketPolicy.EncodeVoice(voice, authenticated), out kind, out payload), Is.True);
            Assert.That(kind, Is.EqualTo(SteamPacketPolicy.VoiceFromHostKind));
            Assert.That(SteamPacketPolicy.TryReadRelayedVoice(payload, out var sender, out var audio), Is.True);
            Assert.That(sender, Is.EqualTo(authenticated));
            Assert.That(audio, Is.EqualTo(voice));
            Assert.That(SteamPacketPolicy.TryReadRelayedVoice(new byte[12], out _, out _), Is.False);
        }

        [Test]
        public void RateBudgetCapsBurstsAndBytesAndRecoversNextWindow()
        {
            var rate = new SteamPacketPolicy.RateBudget(3, 10);
            Assert.That(rate.Accept(6, 0), Is.True);
            Assert.That(rate.Accept(5, .1), Is.False);
            Assert.That(rate.Accept(2, .2), Is.True);
            Assert.That(rate.Accept(2, .3), Is.True);
            Assert.That(rate.Accept(1, .4), Is.False);
            Assert.That(rate.Accept(10, 1), Is.True);
            Assert.That(rate.Accept(-1, 2), Is.False);
            Assert.That(rate.Accept(1, double.NaN), Is.False);
        }
    }
}
