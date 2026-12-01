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

        public static Plan Begin(Vector3 tableCenter, Vector3 destination, int serial) =>
            Begin(tableCenter, destination, serial, Camera.main);

        /// <summary>Capture the lower-right entry once. Camera motion cannot move an activity already underway.</summary>
        public static Plan Begin(Vector3 tableCenter, Vector3 destination, int serial, Camera camera)
        {
            int variation = ((serial % 3) + 3) % 3;
            if (!Finite(tableCenter)) tableCenter = new Vector3(0, .82f, .2f);
            var source = tableCenter + new Vector3(3.15f, .22f, -2.65f);
            if (camera)
            {
                // Intersect a low-right screen ray with a plane above the felt. A fixed camera-depth
                // projection would put the hand under the table; this keeps its whole reach above it.
                var ray = camera.ViewportPointToRay(new Vector3(1.12f, -.14f, 0));
                if (Finite(ray.origin) && Finite(ray.direction) && ray.direction.y < -.025f)
                {
                    float distance = (tableCenter.y + .22f - ray.origin.y) / ray.direction.y;
                    if (Finite(distance) && distance > .05f && distance < 24f)
                    {
                        var candidate = ray.GetPoint(distance);
                        var viewport = camera.WorldToViewportPoint(candidate);
                        if (Finite(candidate) && Finite(viewport) && Vector3.Distance(candidate, tableCenter) <= 9f
                            && viewport.z > camera.nearClipPlane && viewport.x >= 1.02f && viewport.y <= -.02f)
                            source = candidate;
                    }
                }
            }
            return new Plan(1, variation, source);
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);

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
