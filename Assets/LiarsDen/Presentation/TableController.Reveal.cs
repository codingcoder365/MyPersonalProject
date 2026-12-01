using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    public sealed partial class TableController
    {
        // Copy only public cue payloads, never retain a private GameView/hand while waiting.
        int revealCueScene = -1, revealCueSeat;
        bool revealCuesReleased, revealFxPending;
        FxKind revealCueKind;
        readonly string[] revealDialogue = new string[4];
        bool RevealCuesPending => revealCueScene >= 0 && !revealCuesReleased;

        void TrackRevealCues(GameView view)
        {
            var scene = view.Scene;
            if (view.Over || view.Mode != GameMode.Deck || scene == null || scene.Kind != SceneKind.DeckReveal)
            { CancelRevealCues(); return; }
            if (revealCueScene != scene.Id)
            {
                CancelRevealCues();
                revealCueScene = scene.Id;
            }
            if (RevealCuesPending && hud) hud.SetHouseLineVisible(false);
        }

        bool QueueRevealFx(GameView view)
        {
            if (revealCueScene < 0 || view.Scene == null || view.Scene.Id != revealCueScene ||
                view.Fx == null || (view.Fx.Kind != FxKind.Lie && view.Fx.Kind != FxKind.Truth)) return false;
            revealCueKind = view.Fx.Kind;
            revealCueSeat = Mathf.Clamp(view.Scene.Lied ? view.Scene.Accused : view.Scene.Caller, 0, 3);
            revealFxPending = true;
            if (revealCuesReleased) PlayRevealFx();
            return true;
        }

        bool QueueRevealBubble(int seat, string text)
        {
            if (!RevealCuesPending || seat < 0 || seat >= revealDialogue.Length) return false;
            revealDialogue[seat] = text;
            return true;
        }

        void PlayRevealFx()
        {
            if (!revealFxPending) return;
            revealFxPending = false;
            if (!sfx) return;
            sfx.Play(revealCueKind, moonshineGame);
            sfx.CharacterGag(revealCueKind, revealCueSeat);
        }

        void CancelRevealCues()
        {
            revealCueScene = -1; revealCuesReleased = revealFxPending = false;
            for (int i = 0; i < revealDialogue.Length; i++) revealDialogue[i] = null;
            castReactions?.CancelReveal();
        }

        void LateUpdate()
        {
            if (revealCueScene < 0) return;
            if (!tableReveal || !tableReveal.Showing || tableReveal.SceneId != revealCueScene)
            { CancelRevealCues(); return; }
            // Every CardWidget.Update has run before this gate, including on remote clients
            // whose ordinary Update exits early. No wall-clock guess can precede the last flip.
            castReactions?.Advance();
            if (revealCuesReleased || !tableReveal.IsReadyFor(revealCueScene)) return;
            revealCuesReleased = true;
            PlayRevealFx();
            for (int i = 0; i < revealDialogue.Length; i++)
            {
                string line = revealDialogue[i]; revealDialogue[i] = null;
                if (line == null) continue;
                if (hud) hud.ShowBubble(i, line);
                if (i < chars.Length && chars[i]) chars[i].Speak();
            }
            if (hud) hud.SetHouseLineVisible(!(tutorial && tutorial.Active));
        }
    }
}
