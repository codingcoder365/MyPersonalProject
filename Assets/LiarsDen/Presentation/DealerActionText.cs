using LiarsDen.Core;

namespace LiarsDen.Presentation
{
    public enum DealerActionBeat { Preparing, Spiking, Shuffling, Serving, Choosing, Lifting, Drinking, Spinning, Aiming }

    /// <summary>Labels accept only visible motion and the published scene stage. Spin ignores Dead/Jam/Line.</summary>
    public static class DealerActionText
    {
        public static string DuringPull(Scene scene, bool moonshine, DealerActionBeat beat)
        {
            if (scene == null || scene.Kind != SceneKind.Pull) return "";
            if (scene.Stage == PullStage.Result)
                return scene.Dead ? moonshine ? "Spiked · knocked out!" : "Bang · knocked out!"
                    : moonshine ? scene.Jam ? "Spat it out · survived!" : "Clean shot · survived!"
                    : scene.Jam ? "Jammed · survived!" : "Click · survived!";
            if (scene.Stage != PullStage.Spin) return "";
            switch (beat)
            {
                case DealerActionBeat.Spiking: return "The House spikes the shots…";
                case DealerActionBeat.Shuffling: return "Shuffling the shots…";
                case DealerActionBeat.Serving: return "Serving the tray…";
                case DealerActionBeat.Choosing: return "Choosing a shot…";
                case DealerActionBeat.Lifting: return moonshine ? "Lifting the drink…" : "Raising the gun…";
                case DealerActionBeat.Drinking: return "Drinking… hold your breath.";
                case DealerActionBeat.Spinning: return "Spinning the cylinder…";
                case DealerActionBeat.Aiming: return "Taking aim… hold your breath.";
                default: return moonshine ? "Preparing the drink…" : "Preparing the gun…";
            }
        }
    }
}
