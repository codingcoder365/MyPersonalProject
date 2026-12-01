using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>Shared presentation tension from public information only, never a bluff detector.</summary>
    public static class PublicStakes
    {
        public static bool HoldingBreath(GameView view) => view != null && !view.Over &&
            view.Scene != null && view.Scene.Kind == SceneKind.Pull && view.Scene.Stage == PullStage.Spin;

        public static float Danger(GameView view)
        {
            if (view == null || view.Over || view.Players == null) return 0f;
            int alive = 0, participating = 0;
            float risk = 0f;
            foreach (var player in view.Players)
            {
                if (player == null || !player.Participating) continue;
                participating++;
                if (!player.Alive) continue;
                alive++;
                float publicRisk = view.Mode == GameMode.Deck
                    ? (1f / Mathf.Max(1, 6 - player.Shots) - 1f / 6f) * 1.2f
                    : Mathf.Clamp01(player.Bet / 8f);
                risk = Mathf.Max(risk, publicRisk);
            }
            float danger = .10f + Mathf.Clamp01(risk) * .58f + Mathf.Clamp(participating - alive, 0, 2) * .10f;
            if (view.Poker != null && view.Poker.AllIn >= 0) danger = Mathf.Max(danger, .76f);
            if (view.Scene != null)
            {
                if (view.Scene.Kind == SceneKind.DeckReveal || view.Scene.Kind == SceneKind.Showdown)
                    danger = Mathf.Max(danger, .64f);
                else if (HoldingBreath(view)) danger = Mathf.Max(danger, .87f);
                else danger *= .45f; // Let the room exhale after the public result.
            }
            return Mathf.Clamp01(danger);
        }
    }
}
