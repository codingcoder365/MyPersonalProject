using LiarsDen.Core;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Local cosmetic hand count from public deals. Late joins start at the first observed hand;
    /// no host-only round number, hand, or concealed outcome is consulted or retained.
    /// </summary>
    public sealed class MusicTableRotation
    {
        bool active, completed;
        GameMode mode;
        int version, latestFx = -1;
        public int HandsObserved { get; private set; }
        public bool Alternate => HandsObserved > 0 && ((HandsObserved - 1) / 2) % 2 == 1;

        /// <returns>True once when a menu/new match boundary invalidates old phrase bookmarks.</returns>
        public bool Observe(GameView view)
        {
            if (view == null)
            {
                bool reset = active;
                active = completed = false;
                HandsObserved = 0; latestFx = -1; version = 0;
                return reset;
            }
            if (view.Over)
            {
                completed = true;
                return false;
            }
            if (!active || completed || mode != view.Mode || view.Version < version)
            {
                active = true; completed = false; mode = view.Mode;
                version = view.Version; latestFx = view.Fx?.N ?? -1;
                // Create publishes a short pre-deal view with neither round payload present.
                // Count that first real deal once, rather than treating the waiting room as hand one.
                HandsObserved = HasRound(view) ? 1 : 0;
                return true;
            }
            version = view.Version;
            if (HandsObserved == 0 && HasRound(view))
            {
                HandsObserved = 1;
                latestFx = System.Math.Max(latestFx, view.Fx?.N ?? -1);
                return false;
            }
            if (view.Fx == null || view.Fx.N <= latestFx) return false;
            latestFx = view.Fx.N;
            bool deal = view.Fx.Kind == FxKind.Deal &&
                (view.Mode == GameMode.Deck || view.Poker != null && view.Poker.Stage == 0);
            if (deal && HandsObserved < int.MaxValue) HandsObserved++;
            return false;
        }

        static bool HasRound(GameView view) => view.Mode == GameMode.Deck ? view.Deck != null : view.Poker != null;
    }
}
