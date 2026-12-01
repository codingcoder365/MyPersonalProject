using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>Small authored acting loops. Inputs deliberately contain no game state or cards.</summary>
    public static class CharacterMannerisms
    {
        public const float Duration = 1.45f;
        public static float StartDelay(int turnCount) => .28f + (turnCount % 3) * .06f;
        public struct Pose
        {
            public Vector3 Offset;
            public float Roll, Width, Height;
            public string Expression;
        }

        public static Pose Sample(string id, float progress, int variation)
        {
            float t = Mathf.Clamp01(progress);
            if (t <= 0 || t >= 1) return default;
            float envelope = Mathf.Sin(t * Mathf.PI);
            float doubleBeat = Mathf.Sin(t * Mathf.PI * 4) * envelope;
            float side = (variation & 1) == 0 ? 1 : -1;
            var pose = new Pose();
            switch (id)
            {
                case "Rook": // A quick cap dip, then a correction.
                    pose.Offset.y = -Mathf.Abs(doubleBeat) * .022f;
                    pose.Roll = doubleBeat * 2.1f;
                    pose.Expression = t < .35f || t > .64f && t < .8f ? "blink" : "angle";
                    break;
                case "LuckyLou": // Toothpick grin and two jaunty nods.
                    pose.Offset.y = Mathf.Abs(doubleBeat) * .018f;
                    pose.Roll = doubleBeat * 1.7f;
                    pose.Expression = "smug";
                    break;
                case "MadameVex": // A measured, disapproving side-eye.
                    pose.Offset.x = envelope * side * .024f;
                    pose.Roll = envelope * side * 3.1f;
                    pose.Expression = t < .3f ? "blink" : "smug";
                    break;
                case "BigTony": // Pull the suit straight and puff the chest.
                    pose.Width = envelope * .024f; pose.Height = envelope * .016f;
                    pose.Offset.y = envelope * .014f;
                    pose.Expression = t < .3f ? "blink" : "smug";
                    break;
                case "Fox":
                    pose.Roll = -envelope * side * 2.4f;
                    pose.Offset.x = envelope * side * .018f;
                    pose.Expression = "smug";
                    break;
                case "Frog": // One contained croak.
                    pose.Width = envelope * .022f; pose.Height = -envelope * .012f;
                    pose.Offset.y = -envelope * .009f;
                    pose.Expression = t > .3f && t < .65f ? "blink" : "angle";
                    break;
                case "Owl":
                    pose.Roll = envelope * side * 3.6f;
                    pose.Expression = t > .22f && t < .38f || t > .62f && t < .76f ? "blink" : "angle";
                    break;
                case "Octopus":
                    pose.Offset.x = doubleBeat * .018f;
                    pose.Roll = -doubleBeat * 2.6f;
                    pose.Expression = "smug";
                    break;
                case "Rooster":
                    pose.Height = envelope * .026f;
                    pose.Width = envelope * .012f;
                    pose.Offset.y = Mathf.Abs(doubleBeat) * .024f;
                    pose.Expression = "smug";
                    break;
                case "Ruby": // An unhurried chin lift and a singer's small sway.
                    pose.Offset.x = envelope * side * .019f;
                    pose.Offset.y = envelope * .012f;
                    pose.Roll = -envelope * side * 2.2f;
                    pose.Expression = t > .22f && t < .36f ? "blink" : "smug";
                    break;
                case "Dorian": // Straighten a lapel, settle the shoulders, hold the look.
                    pose.Width = envelope * .013f;
                    pose.Height = envelope * .008f;
                    pose.Offset.y = Mathf.Abs(doubleBeat) * .011f;
                    pose.Roll = doubleBeat * side * 1.2f;
                    pose.Expression = t < .28f ? "blink" : "smug";
                    break;
                default:
                    pose.Roll = envelope * side * 1.8f;
                    pose.Expression = "blink";
                    break;
            }
            return pose;
        }

        public static string VictoryLine(string emoji)
        {
            switch (DirectionalCharacterArt.ForEmoji(emoji).Id)
            {
                case "LuckyLou": return "Easy money!";
                case "MadameVex": return "As foretold!";
                case "BigTony": return "Nobody beats Tony!";
                case "Rook": return "Finders keepers!";
                case "Fox": return "How terribly predictable!";
                case "Frog": return "Paid in full!";
                case "Owl": return "Precisely as calculated!";
                case "Octopus": return "Eight hands. One winner!";
                case "Rooster": return "Hold your applause!";
                case "Ruby": return "That's my encore, darling!";
                case "Dorian": return "Pleasure doing business with you.";
                default: return "The House always collects!";
            }
        }
    }
}
