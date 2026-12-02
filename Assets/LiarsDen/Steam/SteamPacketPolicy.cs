using System;
using System.Text;
using LiarsDen.Net;

namespace LiarsDen.Steam
{
    /// <summary>Transport limits and identity binding, independent of Steam and Unity.</summary>
    public static class SteamPacketPolicy
    {
        public const string ProjectId = "the-racket-c87d3e6f";
        // v3 includes strict public deck-composition views; older PC readers cannot safely consume them.
        public const string ProtocolVersion = "3";
        public const byte WireVersion = 3;
        public const int HeaderSize = 5, MaxJsonBytes = 32768, MaxVoiceBytes = 16384;
        public const byte JsonKind = 1, VoiceToHostKind = 2, VoiceFromHostKind = 3;
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        public static string Scope(uint appId) => appId == 480 ? "development-480" : "app-" + appId;

        public static bool MatchesLobby(string project, string protocol, string scope, uint appId,
            int capacity, int members, string code)
        {
            return project == ProjectId && protocol == ProtocolVersion && scope == Scope(appId)
                && capacity == 4 && members >= 1 && members <= 4
                && code != null && code.Length == 4 && code == Protocol.CleanCode(code);
        }

        public static byte[] EncodeJson(string text)
        {
            if (text == null || text.Length > MaxJsonBytes) return null;
            try
            {
                var bytes = Utf8.GetBytes(text);
                return bytes.Length <= MaxJsonBytes ? Wrap(JsonKind, bytes) : null;
            }
            catch (EncoderFallbackException) { return null; }
        }

        public static byte[] EncodeVoice(byte[] compressed, ulong authenticatedSender = 0)
        {
            if (compressed == null || compressed.Length == 0 || compressed.Length > MaxVoiceBytes) return null;
            if (authenticatedSender == 0) return Wrap(VoiceToHostKind, compressed);
            var bytes = new byte[compressed.Length + 8];
            for (int i = 0; i < 8; ++i) bytes[i] = (byte)(authenticatedSender >> (i * 8));
            Buffer.BlockCopy(compressed, 0, bytes, 8, compressed.Length);
            return Wrap(VoiceFromHostKind, bytes);
        }

        static byte[] Wrap(byte kind, byte[] payload)
        {
            var packet = new byte[HeaderSize + payload.Length];
            packet[0] = (byte)'R'; packet[1] = (byte)'K'; packet[2] = (byte)'T'; packet[3] = WireVersion; packet[4] = kind;
            Buffer.BlockCopy(payload, 0, packet, HeaderSize, payload.Length);
            return packet;
        }

        public static bool TryDecode(byte[] packet, out byte kind, out byte[] payload)
        {
            kind = 0; payload = null;
            if (packet == null || packet.Length <= HeaderSize || packet.Length > HeaderSize + MaxJsonBytes
                || packet[0] != 'R' || packet[1] != 'K' || packet[2] != 'T' || packet[3] != WireVersion) return false;
            kind = packet[4];
            int count = packet.Length - HeaderSize;
            int limit = kind == JsonKind ? MaxJsonBytes : kind == VoiceToHostKind ? MaxVoiceBytes
                : kind == VoiceFromHostKind ? MaxVoiceBytes + 8 : 0;
            if (count > limit || (kind == VoiceFromHostKind && count <= 8)) return false;
            payload = new byte[count];
            Buffer.BlockCopy(packet, HeaderSize, payload, 0, count);
            return true;
        }

        public static string DecodeJson(byte[] payload)
        {
            if (payload == null || payload.Length > MaxJsonBytes) return null;
            try { var text = Utf8.GetString(payload); return SafeJsonDepth(text) ? text : null; }
            catch (DecoderFallbackException) { return null; }
        }

        // Reject pathological nesting before the small recursive protocol parser sees it.
        static bool SafeJsonDepth(string text)
        {
            int depth = 0; bool quoted = false, escaped = false;
            foreach (char c in text)
            {
                if (quoted)
                {
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') quoted = false;
                }
                else if (c == '"') quoted = true;
                else if (c == '{' || c == '[') { if (++depth > 24) return false; }
                else if (c == '}' || c == ']') { if (--depth < 0) return false; }
            }
            return !quoted && depth == 0;
        }

        /// <summary>The caller supplies an identity authenticated by Steam, never from packet data.</summary>
        public static bool TryBindClientJson(string text, ulong authenticatedSteamId, out string bound)
        {
            bound = null;
            if (authenticatedSteamId == 0 || text == null || text.Length > MaxJsonBytes || !SafeJsonDepth(text)) return false;
            var obj = JsonReader.TryParseObject(text);
            if (obj == null || !obj.TryGetValue("op", out var rawOp) || !(rawOp is string op)) return false;
            if (op == "hello")
            {
                obj.TryGetValue("code", out var code); obj.TryGetValue("name", out var name); obj.TryGetValue("emoji", out var emoji);
                bound = new JsonWriter().BeginObject().Prop("op", "hello")
                    .Prop("id", authenticatedSteamId.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    .Prop("code", Protocol.CleanCode(code)).Prop("name", Protocol.CleanName(name))
                    .Prop("emoji", Protocol.CleanEmoji(emoji)).EndObject().ToString();
                return true;
            }
            if (op != "act" && op != "choice" && op != "emote" && op != "chat") return false;
            bound = text;
            return true;
        }

        public static bool TryReadRelayedVoice(byte[] payload, out ulong sender, out byte[] compressed)
        {
            sender = 0; compressed = null;
            if (payload == null || payload.Length <= 8 || payload.Length > 8 + MaxVoiceBytes) return false;
            for (int i = 0; i < 8; ++i) sender |= (ulong)payload[i] << (i * 8);
            if (sender == 0) return false;
            compressed = new byte[payload.Length - 8];
            Buffer.BlockCopy(payload, 8, compressed, 0, compressed.Length);
            return true;
        }

        public sealed class RateBudget
        {
            readonly int maxPackets, maxBytes;
            double window = double.NegativeInfinity;
            int packets, bytes;
            public RateBudget(int maxPackets, int maxBytes) { this.maxPackets = maxPackets; this.maxBytes = maxBytes; }
            public bool Accept(int byteCount, double now)
            {
                if (byteCount <= 0 || double.IsNaN(now) || double.IsInfinity(now)) return false;
                if (now < window || now - window >= 1) { window = now; packets = bytes = 0; }
                if (packets >= maxPackets || byteCount > maxBytes - bytes) return false;
                ++packets; bytes += byteCount; return true;
            }
        }
    }
}
