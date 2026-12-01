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
            return text.Replace("picks up the revolver…", "takes the house pour…")
                .Replace("Everyone antes one bullet. Call to load another, or fold and pull with what you’ve bet.",
                    "Everyone risks one tainted measure. Call to add another, or fold and drink what you’ve bet.")
                .Replace(" bullets riding.", " tainted measures riding.")
                .Replace("folded and will pull with", "folded and will drink with")
                .Replace(" bullets! Everyone else", " tainted measures! Everyone else")
                .Replace(" bullet.", " tainted measure.").Replace(" bullets.", " tainted measures.");
        }
    }
}
