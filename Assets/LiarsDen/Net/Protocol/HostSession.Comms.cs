using System;
using System.Collections.Generic;

namespace LiarsDen.Net
{
    public sealed partial class HostSession
    {
        readonly Dictionary<Peer, long> emoteSent = new Dictionary<Peer, long>(), chatSent = new Dictionary<Peer, long>();
        readonly Queue<SocialMessage> socialQueue = new Queue<SocialMessage>();
        long? hostEmoteSent, hostChatSent;
        int socialSequence;
        bool publishingSocial;
        public event Action<SocialMessage> SocialReceived;

        public bool SendHostEmote(string id, long now)
        {
            if (!InGame || HostSeat < 0 || HostSeat > 3 || !SocialMessage.IsEmote(id) ||
                !SocialReady(now, hostEmoteSent, SocialMessage.EmoteCooldownMs) || socialSequence == int.MaxValue) return false;
            hostEmoteSent = now;
            PublishSocial(HostSeat, Game.Players[HostSeat].Name, "emote", id);
            return true;
        }
        public bool SendHostChat(string text, long now)
        {
            string clean = SocialMessage.CleanText(text);
            int seat = InGame ? HostSeat : hostPlays ? 0 : -1;
            if (seat < 0 || seat > 3 || clean.Length == 0 ||
                !SocialReady(now, hostChatSent, SocialMessage.ChatCooldownMs) || socialSequence == int.MaxValue) return false;
            hostChatSent = now;
            PublishSocial(seat, InGame ? Game.Players[seat].Name : hostName, "chat", clean);
            return true;
        }
        void ClientSocial(int connection, Dictionary<string, object> message, string kind, long now)
        {
            // Clients never supply pid, name or sequence: only the authenticated peer owns its seat.
            if (message.Count != 2 || !byConnection.TryGetValue(connection, out var peer) ||
                !peer.Connected || peer.Connection != connection || socialSequence == int.MaxValue) return;
            int seat = peer.Seat;
            if (!InGame)
            {
                int index = SeatedInLobby().IndexOf(peer);
                if (index < 0) return;
                seat = index + (hostPlays ? 1 : 0);
            }
            if (seat < 0 || seat > 3) return;
            string key = kind == "emote" ? "id" : "text";
            if (!message.TryGetValue(key, out var raw) || !(raw is string value)) return;
            if (kind == "emote") { if (!InGame || !SocialMessage.IsEmote(value)) return; }
            else { value = SocialMessage.CleanText(value); if (value.Length == 0) return; }
            var sent = kind == "emote" ? emoteSent : chatSent;
            long? previous = sent.TryGetValue(peer, out long at) ? at : (long?)null;
            if (!SocialReady(now, previous, kind == "emote" ? SocialMessage.EmoteCooldownMs : SocialMessage.ChatCooldownMs)) return;
            sent[peer] = now;
            PublishSocial(seat, InGame ? Game.Players[seat].Name : peer.Name, kind, value);
        }

        static bool SocialReady(long now, long? previous, int cooldown)
            => now >= 0 && (!previous.HasValue || now >= previous.Value && now - previous.Value >= cooldown);

        void ForgetSocial(Peer peer) { emoteSent.Remove(peer); chatSent.Remove(peer); }
        void PruneSocialCooldowns()
        {
            foreach (var peer in new List<Peer>(emoteSent.Keys)) if (!peers.Contains(peer)) emoteSent.Remove(peer);
            foreach (var peer in new List<Peer>(chatSent.Keys)) if (!peers.Contains(peer)) chatSent.Remove(peer);
        }
        void PublishSocial(int seat, string name, string kind, string value)
        {
            // Re-entrant loopback sends retain the same increasing sequence order at every receiver.
            socialQueue.Enqueue(new SocialMessage { Pid = seat, Name = name, N = ++socialSequence, Kind = kind, Text = value });
            if (publishingSocial) return;
            publishingSocial = true;
            try
            {
                while (socialQueue.Count != 0)
                {
                    var message = socialQueue.Dequeue();
                    string json = new JsonWriter().BeginObject().Prop("op", message.Kind).Prop("pid", message.Pid)
                        .Prop("name", message.Name).Prop("n", message.N)
                        .Prop(message.Kind == "emote" ? "id" : "text", message.Text).EndObject().ToString();
                    var receivers = new List<Peer>(peers);
                    foreach (var peer in receivers) if (peer.Connected) transport.Send(peer.Connection, json);
                    SocialReceived?.Invoke(message);
                }
            }
            finally { publishingSocial = false; }
        }
    }
}
