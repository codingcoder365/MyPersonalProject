using System;
using LiarsDen.Core;

namespace LiarsDen.Presentation
{
    public enum MusicTheme { Menu, AfterHours, HeldBreath, LastCall, Resolution, CrookedSmile }
    public enum MusicContext { Menu, Table, RisingStakes, Accusation, Reveal, Showdown, Pull, Aftermath, Recovery, Finale, Resolution }

    /// <summary>
    /// Public-event musical pacing, independent of Unity/audio. It retains only decisions and clocks,
    /// never a hand or GameView. Pull.Dead/Jam/Line and revealed truth never select a musical theme.
    /// </summary>
    public sealed class MusicReactionState
    {
        public const float RiskEnter = .42f, RiskExit = .30f;
        public const double RiskConfirmation = .65, CalmRecovery = 3.0, MinimumTensePhrase = 4.5, EventTail = 2.4;
        bool riskLatched, eventActive, finaleLatched;
        double risingSince = double.NaN, calmSince = double.NaN, heldSince, holdUntil;
        MusicContext eventContext;

        public MusicTheme Theme { get; private set; } = MusicTheme.Menu;
        public MusicContext Context { get; private set; } = MusicContext.Menu;
        public int StartingPlayers { get; private set; }
        public bool FinaleReached => finaleLatched;

        public void Observe(GameView view, float publicDanger, double now)
        {
            if (!ValidClock(now)) return;
            if (view == null || view.Over)
            {
                Theme = view == null ? MusicTheme.Menu : MusicTheme.Resolution;
                Context = view == null ? MusicContext.Menu : MusicContext.Resolution;
                riskLatched = eventActive = finaleLatched = false;
                StartingPlayers = 0;
                risingSince = calmSince = double.NaN; holdUntil = heldSince = 0;
                return;
            }

            eventContext = PublicEvent(view);
            eventActive = eventContext != MusicContext.Table;
            int participants = 0, alive = 0; bool threeSurvived = false;
            if (view.Players != null) foreach (var player in view.Players)
            {
                if (player == null || !player.Participating) continue;
                participants++;
                if (!player.Alive) continue;
                alive++;
                if (view.Mode == GameMode.Deck && player.Shots >= 3) threeSurvived = true;
            }
            // Fixed public participating slots include eliminated seats, including for late joiners.
            // Empty friends-only slots never inflate the original field or count as deaths.
            if (StartingPlayers == 0 && participants >= 2) StartingPlayers = participants;
            if (StartingPlayers >= 2 && alive > 0 &&
                ((StartingPlayers - alive) * 2 >= StartingPlayers || (StartingPlayers == 2 && threeSurvived)))
                finaleLatched = true;
            bool visibleHighStakes = VisibleHighStakes(view);
            if (float.IsNaN(publicDanger) || float.IsInfinity(publicDanger)) publicDanger = 0;
            if (visibleHighStakes || publicDanger >= RiskEnter) riskLatched = true;
            else if (publicDanger <= RiskExit) riskLatched = false;

            if (Theme == MusicTheme.Menu || Theme == MusicTheme.Resolution) Theme = MusicTheme.AfterHours;
            if (eventActive)
            {
                EnterTense(now);
                holdUntil = now + EventTail;
                calmSince = risingSince = double.NaN;
            }
            else if (riskLatched)
            {
                calmSince = double.NaN;
                if (double.IsNaN(risingSince)) risingSince = now;
            }
            else
            {
                risingSince = double.NaN;
                if (double.IsNaN(calmSince)) calmSince = now;
            }
            Advance(now);
        }

        /// <summary>Called every frame so one stable snapshot can complete a rise/recovery hold.</summary>
        public void Advance(double now)
        {
            if (!ValidClock(now) || Theme == MusicTheme.Menu || Theme == MusicTheme.Resolution) return;
            if (!eventActive && finaleLatched)
            {
                // Public reveals/pulls retain their immediate held-breath cue, then the match's
                // final stretch returns to its groove without risk oscillations restarting it.
                if (now >= holdUntil) Theme = MusicTheme.LastCall;
                Context = Theme == MusicTheme.LastCall ? MusicContext.Finale : MusicContext.Recovery;
                return;
            }
            if (!eventActive && riskLatched && !double.IsNaN(risingSince) && now - risingSince >= RiskConfirmation)
                EnterTense(now);
            else if (!eventActive && !riskLatched && Theme == MusicTheme.HeldBreath && !double.IsNaN(calmSince)
                && now - calmSince >= CalmRecovery && now - heldSince >= MinimumTensePhrase && now >= holdUntil)
                Theme = MusicTheme.AfterHours;
            Context = eventActive ? eventContext : riskLatched ? MusicContext.RisingStakes
                : Theme == MusicTheme.HeldBreath ? MusicContext.Recovery : MusicContext.Table;
        }

        void EnterTense(double now)
        {
            if (Theme != MusicTheme.HeldBreath) { Theme = MusicTheme.HeldBreath; heldSince = now; }
        }

        static bool VisibleHighStakes(GameView view)
        {
            int alive = 0, participating = 0; bool wornChamber = false;
            if (view.Players != null) foreach (var player in view.Players)
            {
                if (player == null || !player.Participating) continue;
                participating++;
                if (!player.Alive) continue;
                ++alive;
                if (view.Mode == GameMode.Deck && player.Shots >= 3) wornChamber = true;
            }
            return wornChamber || (alive > 0 && alive <= 2 && alive < participating) || (view.Poker != null && view.Poker.AllIn >= 0);
        }

        static MusicContext PublicEvent(GameView view)
        {
            var scene = view.Scene;
            if (scene != null)
            {
                if (scene.Kind == SceneKind.DeckReveal) return MusicContext.Reveal;
                if (scene.Kind == SceneKind.Showdown) return MusicContext.Showdown;
                if (scene.Kind == SceneKind.Pull)
                    return scene.Stage == PullStage.Result ? MusicContext.Aftermath : MusicContext.Pull;
            }
            // This is the already-broadcast accusation before the cards are turned, not an inferred bluff.
            if (view.Mode == GameMode.Deck && view.Phase == Phase.Busy && view.Fx != null && view.Fx.Kind == FxKind.Call)
                return MusicContext.Accusation;
            return MusicContext.Table;
        }
        static bool ValidClock(double now) => !double.IsNaN(now) && !double.IsInfinity(now) && now >= 0;
    }
}
