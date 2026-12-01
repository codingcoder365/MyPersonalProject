using System;
using System.Collections.Generic;

namespace LiarsDen.Net
{
    public sealed partial class ClientSession
    {
        int lastSocial;
        public event Action<SocialMessage> SocialReceived;
        public bool SendEmote(string id) => Connected && !closed && Role == "player" && LatestView != null && LatestView.Me >= 0 && SocialMessage.IsEmote(id)
            && Send(new JsonWriter().BeginObject().Prop("op", "emote").Prop("id", id).EndObject().ToString());
        public bool SendChat(string text)
        {
            string value = SocialMessage.CleanText(text);
            return Connected && !closed && (LatestView != null ? Role == "player" && LatestView.Me >= 0 : Seated) && value.Length > 0
                && Send(new JsonWriter().BeginObject().Prop("op", "chat").Prop("text", value).EndObject().ToString());
        }
        void ResetSocial() { lastSocial = 0; }
        bool ReceiveSocial(Dictionary<string, object> data, string op)
        {
            // Reject unexpected private/action fields before any event reaches presentation.
            if (data.Count != 5) throw ViewReader.Bad("communication fields");
            int pid = ViewReader.Integer(ViewReader.Required(data, "pid"), "sender", 0, 3);
            int sequence = ViewReader.Integer(ViewReader.Required(data, "n"), "communication sequence", 1, int.MaxValue);
            string name = ViewReader.Text(ViewReader.Required(data, "name"), "sender name", 80);
            if (name != Protocol.CleanName(name)) throw ViewReader.Bad("sender name");
            string value = ViewReader.Text(ViewReader.Required(data, op == "emote" ? "id" : "text"), "message", SocialMessage.MaxTextLength);
            if (op == "emote" && !SocialMessage.IsEmote(value)) throw ViewReader.Bad("emote");
            if (op == "chat" && (value.Length == 0 || value != SocialMessage.CleanText(value))) throw ViewReader.Bad("chat text");
            if (sequence <= lastSocial) return true;
            lastSocial = sequence;
            SocialReceived?.Invoke(new SocialMessage { Pid = pid, N = sequence, Name = name, Kind = op, Text = value });
            return true;
        }
    }
}
