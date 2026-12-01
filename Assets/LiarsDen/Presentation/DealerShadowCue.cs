using LiarsDen.Core;

namespace LiarsDen.Presentation
{
    /// <summary>Observes public effect serials; a first snapshot is a baseline, never a replay.</summary>
    public sealed class DealerShadowCue
    {
        bool observed;
        int lastEffect = -1;

        public bool Observe(GameView view)
        {
            if (view == null) { Reset(); return false; }
            if (!observed)
            {
                observed = true;
                lastEffect = view.Fx == null ? -1 : view.Fx.N;
                return false;
            }
            var fx = view.Fx;
            if (fx == null || fx.N <= lastEffect) return false;
            lastEffect = fx.N;
            if (view.Over || view.Phase == Phase.Over || view.Scene != null || fx.Kind != FxKind.Deal)
                return false;
            // Poker also emits Deal for the flop/turn/river. The House appears only for a new hand.
            return view.Mode == GameMode.Deck ? view.Deck != null
                : view.Poker != null && view.Poker.Stage == 0;
        }

        public void Reset() { observed = false; lastEffect = -1; }
    }
}
