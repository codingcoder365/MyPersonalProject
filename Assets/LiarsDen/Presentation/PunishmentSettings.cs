using UnityEngine;

namespace LiarsDen.Presentation
{
    public enum PunishmentStyle { Moonshine = 0, Revolver = 1 }

    /// <summary>Cosmetic host preference. Rules, randomness and public odds stay in Core.</summary>
    public static class PunishmentSettings
    {
        const string Key = "racket.punishment";
        public static PunishmentStyle Style => PlayerPrefs.GetInt(Key, 0) == 1
            ? PunishmentStyle.Revolver : PunishmentStyle.Moonshine;
        public static string WireName => Style == PunishmentStyle.Moonshine ? "moonshine" : "revolver";
        public static string Label => Style == PunishmentStyle.Moonshine ? "Moonshine" : "Revolver";
        public static void SetStyle(PunishmentStyle value) => PlayerPrefs.SetInt(Key, value == PunishmentStyle.Revolver ? 1 : 0);
        public static void SetWireName(string value) => SetStyle(value == "revolver" ? PunishmentStyle.Revolver : PunishmentStyle.Moonshine);

        public static string PresentMessage(string text)
        {
            if (Style != PunishmentStyle.Moonshine || string.IsNullOrEmpty(text)) return text;
            // Shot-glass roulette: the Devil spikes shots and shuffles them; losers drink one.
            return text.Replace("picks up the revolver…", "reaches for a shot…")
                .Replace("Everyone antes one bullet. Call to load another, or fold and pull with what you’ve bet.",
                    "Every bet spikes one of 8 shots. Call to spike another, or fold and drink with what you’ve bet.")
                .Replace(" bullets riding.", " spiked shots riding.")
                .Replace("folded and will pull with", "folded and will drink with")
                .Replace(" bullets! Everyone else", " spiked shots! Everyone else")
                .Replace(" bullet.", " spiked shot.").Replace(" bullets.", " spiked shots.");
        }
    }
}
