using System;
using System.Text;

namespace LiarsDen.Net
{
    /// <summary>Public, out-of-band communication. Never part of GameView or a rules action.</summary>
    public sealed class SocialMessage
    {
        public const int MaxTextLength = 160, MaxTextInputLength = 640;
        public const int EmoteCooldownMs = 2500, ChatCooldownMs = 1500;
        public int Pid { get; internal set; }
        public int N { get; internal set; }
        public string Name { get; internal set; }
        public string Kind { get; internal set; }
        public string Text { get; internal set; }
        public static bool IsEmote(string id) => id == "laugh" || id == "suspect" || id == "panic" ||
            id == "gg" || id == "taunt" || id == "cheers";
        public static string CleanText(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > MaxTextInputLength) return "";
            var b = new StringBuilder(MaxTextLength);
            for (int i = 0; i < value.Length && b.Length < MaxTextLength; i++)
            {
                char c = value[i];
                if (char.IsControl(c)) { if (c == '\n' || c == '\r' || c == '\t') b.Append(' '); continue; }
                if (c == 0x2028 || c == 0x2029) { b.Append(' '); continue; }
                // Preserve emoji pairs; reject isolated surrogate halves and bidi override controls.
                if (c >= '\u202a' && c <= '\u202e' || c >= '\u2066' && c <= '\u2069' ||
                    c == 0x200b || c == 0x200e || c == 0x200f || c == 0x061c || c == 0xfeff) continue;
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]) && b.Length <= MaxTextLength - 2)
                    { b.Append(c); b.Append(value[++i]); }
                    continue;
                }
                if (!char.IsLowSurrogate(c)) b.Append(c);
            }
            return b.ToString().Trim();
        }
    }
}
