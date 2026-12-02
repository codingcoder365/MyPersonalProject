using System;
using System.Globalization;
using LiarsDen.Core;

namespace LiarsDen.Presentation
{
    /// <summary>What a seat's risk chip means, so the seat tag can color it without parsing text.</summary>
    public enum RiskChipKind { None, Risk, Safe, Out }

    /// <summary>Plain-language counts from public seat data only; never predicts a punishment result.</summary>
    public readonly struct PublicRiskText
    {
        public readonly string Summary, Risk, Detail;
        public readonly bool High;
        /// <summary>The one short line on a seat tag, e.g. "1 in 6", "FOLDED · 3 in 8", "SAFE", "OUT".</summary>
        public readonly string Chip;
        /// <summary>Public chance of being knocked out by the next punishment (0..1); the chip's color.</summary>
        public readonly float Danger;
        public readonly RiskChipKind Kind;

        PublicRiskText(string summary, string risk, string detail, bool high = false,
            string chip = "", float danger = 0, RiskChipKind kind = RiskChipKind.None)
        { Summary = summary; Risk = risk; Detail = detail; High = high; Chip = chip; Danger = danger; Kind = kind; }

        public static PublicRiskText For(GameMode mode, PlayerView player, bool moonshine)
        {
            if (player == null || !player.Participating) return new PublicRiskText("", "", "");
            if (!player.Alive) return new PublicRiskText("GHOST", "Watching the table", "Out of this match.\nYou can still watch and react.",
                false, "OUT", 0, RiskChipKind.Out);
            string cards = player.Cards + (player.Cards == 1 ? " card in hand" : " cards in hand");
            if (mode == GameMode.Deck)
            {
                int survived = Math.Max(0, Math.Min(5, player.Shots)), left = 6 - survived;
                string amount = left + (moonshine ? (left == 1 ? " shot left" : " shots left") : (left == 1 ? " chamber left" : " chambers left"));
                string risk = (moonshine ? "1 spiked" : "1 bullet") + " · 1 in " + left + " risk";
                return new PublicRiskText(amount, risk, amount + "\n" + risk
                    + "\n" + survived + " survived · " + cards, survived >= 3, "1 in " + left, 1f / left, RiskChipKind.Risk);
            }
            if (player.Coward) return new PublicRiskText("SAFE FOLD", "No punishment this hand", "Safe fold used.\nNo punishment this hand.\n" + cards,
                false, "SAFE", 0, RiskChipKind.Safe);
            int loaded = Math.Max(0, Math.Min(8, player.Bet));
            string amountPoker = loaded + " of 8 " + (moonshine ? "spiked" : "loaded");
            string chance = loaded == 8 ? "95% risk · 5% escape" : (loaded * 12.5).ToString("0.#", CultureInfo.InvariantCulture) + "% risk";
            string state = player.AllIn ? "ALL IN" : player.Folded ? "FOLDED" : "";
            string riskPoker = loaded == 8 ? chance : state.Length > 0 ? state + " · " + chance : chance;
            string odds = loaded == 8 ? "95%" : loaded + " in 8";
            return new PublicRiskText(amountPoker, riskPoker, loaded + " of 8 " + (moonshine ? "shots are spiked." : "chambers are loaded.")
                + "\n" + chance + (state.Length > 0 ? " · " + state : "") + "\n" + cards, loaded >= 5,
                state.Length > 0 ? state + " · " + odds : odds, loaded == 8 ? .95f : loaded / 8f, RiskChipKind.Risk);
        }
    }
}
