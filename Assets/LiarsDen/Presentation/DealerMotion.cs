using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>Deterministic, presentation-only paths. An activity retains its source through its return.</summary>
    public static class DealerMotion
    {
        public readonly struct Plan
        {
            public readonly int Side, Variation;
            public readonly Vector3 Source;
            public Plan(int side, int variation, Vector3 source)
            { Side = side; Variation = variation; Source = source; }
        }

        public static Plan Begin(Vector3 tableCenter, Vector3 destination, int serial)
        {
            int variation = ((serial % 3) + 3) % 3;
            float x = destination.x - tableCenter.x;
            int side = x < -.02f ? -1 : x > .02f ? 1 : ((serial & 1) == 0 ? -1 : 1);
            return new Plan(side, variation, tableCenter + new Vector3(side * 3.15f, .58f, -.5f));
        }

        public static Vector3 Path(Vector3 from, Vector3 to, float progress, Plan plan)
        {
            float t = Mathf.Clamp01(progress);
            if (t <= 0) return from;
            if (t >= 1) return to;
            float ease = Mathf.SmoothStep(0, 1, t);
            float arc = Mathf.Sin(ease * Mathf.PI);
            var offset = plan.Variation == 1 ? new Vector3(plan.Side * .075f, .024f, .045f)
                : plan.Variation == 2 ? new Vector3(0, .065f, -.025f) : new Vector3(0, .012f, 0);
            return Vector3.Lerp(from, to, ease) + offset * arc;
        }

        // Reach the stationary plank, move it while in contact, then release and withdraw.
        public static float TrayProgress(float progress) => Mathf.Clamp01((progress - .22f) / .56f);
        public static float Contact(float progress) => progress < .22f
            ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(progress / .22f))
            : progress > .78f ? Mathf.SmoothStep(1, 0, Mathf.Clamp01((progress - .78f) / .22f)) : 1;
        public static float Weight(float progress) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(progress / .12f))
            * Mathf.SmoothStep(1, 0, Mathf.Clamp01((progress - .88f) / .12f));

        public static Vector3 Outward(Vector3 target, Plan plan)
        {
            var direction = plan.Source - target;
            direction.y = 0;
            return direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.right * plan.Side;
        }
    }
}
