using System;
using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>Ensemble choreography from public counts, stakes and announced outcomes only.</summary>
    public sealed class CastReactions
    {
        readonly CharacterView[] cast;
        readonly int[] cards = new int[4], bets = new int[4], bubbles = new int[4];
        readonly bool[] folded = new bool[4];
        readonly bool[] participating = { true, true, true, true };
        bool initialized, over;
        int fx = -1, sceneId = -1;
        PullStage sceneStage;
        public Action<int, string> OnWinner;
        public Func<int, bool> DeckRevealReady;
        bool revealOwned, pendingReveal;
        int revealScene, revealLoser, revealWinner;

        public CastReactions(CharacterView[] cast) { this.cast = cast; }
        public void Reset()
        {
            initialized = over = false;
            fx = sceneId = -1;
            CancelReveal();
            foreach (var actor in cast) if (actor) { actor.SetTension(0, false); actor.ResetMannerisms(); actor.React(CharacterReaction.Idle, .15f, 0, 0); }
        }

        public void CancelReveal()
        {
            if (!revealOwned) return;
            revealOwned = pendingReveal = false;
            foreach (var actor in cast) if (actor) actor.React(CharacterReaction.Idle, .15f, 0, 0);
        }

        /// <summary>Run after UI flips update. A public scene cannot perform its verdict before its actual fan opens.</summary>
        public void Advance()
        {
            if (pendingReveal && DeckRevealReady != null && DeckRevealReady(revealScene)) PresentReveal(0);
        }

        void PresentReveal(float delay)
        {
            pendingReveal = false;
            React(revealLoser, CharacterReaction.Caught, 2.4f, delay);
            React(revealWinner, CharacterReaction.Gloat, 2.1f, delay, .85f);
            Audience(revealLoser, revealWinner, CharacterReaction.Shock, 1.0f, .35f, delay + .12f);
        }

        void React(int seat, CharacterReaction reaction, float duration = 1.5f, float delay = 0, float strength = 1)
        {
            if (seat >= 0 && seat < cast.Length && participating[seat] && cast[seat]) cast[seat].React(reaction, duration, delay, strength);
        }

        // Secondary actors respond a beat after the focal actor, with quieter poses.
        void Audience(int primary, int secondary, CharacterReaction reaction, float duration, float strength, float delay = .08f)
        {
            int order = 0;
            for (int i = 0; i < cast.Length; i++)
                if (i != primary && i != secondary && participating[i] && cast[i] && !cast[i].Ghost)
                    React(i, reaction, duration, delay + order++ * .055f, strength);
        }

        public void Apply(GameView view)
        {
            if (view == null || view.Players == null) { Reset(); return; }
            var scene = view.Scene;
            if (revealOwned && (view.Over || scene == null || scene.Kind != SceneKind.DeckReveal || scene.Id != revealScene)) CancelReveal();
            bool newFx = view.Fx != null && view.Fx.N != fx;
            bool freshRound = newFx && view.Fx.Kind == FxKind.Deal
                && (view.Mode == GameMode.Deck || view.Poker != null && view.Poker.Stage == 0);
            float danger = PublicStakes.Danger(view);
            bool hold = PublicStakes.HoldingBreath(view);
            int watching = view.Turn;
            if (scene != null && scene.Kind == SceneKind.Pull) watching = scene.Pid;
            else if (scene != null && scene.Kind == SceneKind.DeckReveal) watching = scene.Accused;
            else if (scene == null && view.Fx != null && view.Fx.Kind == FxKind.Call)
                watching = view.Mode == GameMode.Deck ? view.Deck?.Last?.Pid ?? view.Turn : view.Poker?.AllIn ?? view.Turn;

            for (int i = 0; i < cast.Length && i < view.Players.Length; i++)
            {
                var player = view.Players[i];
                var actor = cast[i];
                if (!actor || player == null) continue;
                participating[i] = player.Participating;
                if (!player.Participating)
                {
                    actor.Active = actor.Ghost = actor.Folded = actor.Shaking = false;
                    actor.SetPublicTurn(false); actor.SetTension(0, false); actor.Watch(null);
                    cards[i] = bets[i] = bubbles[i] = 0; folded[i] = false;
                    continue;
                }
                actor.Ghost = !player.Alive;
                actor.Active = view.Phase == Phase.Turn && view.Turn == i && player.Alive && !view.Over;
                actor.Folded = view.Mode == GameMode.Poker && player.Folded;
                actor.Shaking = scene != null && scene.Kind == SceneKind.Pull && scene.Pid == i && scene.Stage == PullStage.Spin;
                actor.SetPublicTurn(actor.Active && scene == null && !actor.Folded);
                actor.SetTension(player.Alive && !view.Over ? danger : 0, player.Alive && hold);
                actor.Watch(watching >= 0 && watching < cast.Length && watching < view.Players.Length
                    && view.Players[watching] != null && view.Players[watching].Participating
                    && watching != i && cast[watching] ? (Vector3?)cast[watching].Head : null);
                if (initialized && scene == null && !freshRound)
                {
                    if (view.Mode == GameMode.Deck && player.Cards < cards[i] && player.Alive) React(i, CharacterReaction.Play, 1.25f);
                    if (view.Mode == GameMode.Poker && player.Bet > bets[i]) React(i, CharacterReaction.Play, 1.25f);
                    if (player.Folded && !folded[i]) React(i, CharacterReaction.Fold, 1.4f, 0, .7f);
                }
                var bubble = view.Bubbles != null && i < view.Bubbles.Length ? view.Bubbles[i] : null;
                // The controller releases reveal dialogue and its speaking pose together at the verdict.
                if (initialized && bubble != null && bubble.N != bubbles[i] && (scene == null || scene.Kind != SceneKind.DeckReveal)) actor.Speak();
                bubbles[i] = bubble?.N ?? 0;
                cards[i] = player.Cards;
                bets[i] = player.Bet;
                folded[i] = player.Folded;
            }

            if (initialized && newFx && view.Fx.Kind == FxKind.Call)
            {
                int caller = view.Mode == GameMode.Deck ? view.Turn : view.Poker?.AllIn ?? -1;
                React(caller, CharacterReaction.Accuse, 1.5f);
                if (view.Mode == GameMode.Deck && view.Deck?.Last != null)
                {
                    int accused = view.Deck.Last.Pid;
                    React(accused, CharacterReaction.Nervous, 1.7f, 0, .8f);
                    Audience(caller, accused, CharacterReaction.Nervous, 1.2f, .3f);
                }
                else Audience(caller, -1, CharacterReaction.Shock, 1.2f, .4f);
            }
            if (view.Fx != null) fx = view.Fx.N;

            // Keep the last processed key through the gap: a repeated snapshot cannot restart a payoff.
            if (scene != null && (scene.Id != sceneId || scene.Stage != sceneStage))
            {
                sceneId = scene.Id;
                sceneStage = scene.Stage;
                if (scene.Kind == SceneKind.DeckReveal)
                {
                    revealOwned = pendingReveal = true; revealScene = scene.Id;
                    revealLoser = scene.Lied ? scene.Accused : scene.Caller;
                    revealWinner = scene.Lied ? scene.Caller : scene.Accused;
                    foreach (var actor in cast) if (actor) actor.React(CharacterReaction.Idle, .15f, 0, 0);
                    if (DeckRevealReady == null) PresentReveal(TableReveal.VerdictDelay(scene.Cards?.Count ?? 1));
                }
                else if (scene.Kind == SceneKind.Showdown && scene.Rows != null)
                {
                    foreach (var row in scene.Rows)
                        React(row.Pid, row.Win ? CharacterReaction.Gloat : CharacterReaction.Caught, 2.5f, 0, row.Win ? .85f : .75f);
                }
                else if (scene.Kind == SceneKind.Pull)
                {
                    if (scene.Stage == PullStage.Spin)
                    {
                        React(scene.Pid, CharacterReaction.Nervous, 4f);
                        Audience(scene.Pid, -1, CharacterReaction.Nervous, 2.7f, .35f);
                    }
                    else
                    {
                        React(scene.Pid, scene.Dead ? CharacterReaction.Shock : CharacterReaction.Relief, 2.6f);
                        Audience(scene.Pid, -1, scene.Dead ? CharacterReaction.Shock : CharacterReaction.Relief,
                            scene.Dead ? 1.1f : 1.5f, scene.Dead ? .5f : .4f, .12f);
                    }
                }
            }
            if (view.Over && !over && view.Result != null)
            {
                int winner = view.Result.Winner;
                React(winner, CharacterReaction.Win, 20f, 0, .8f);
                if (winner >= 0 && winner < cast.Length && participating[winner] && cast[winner])
                {
                    cast[winner].Speak();
                    OnWinner?.Invoke(winner, CharacterMannerisms.VictoryLine(view.Result.Emoji));
                }
            }
            over = view.Over;
            initialized = true;
            Advance();
        }
    }
}
