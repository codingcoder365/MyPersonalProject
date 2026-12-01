using LiarsDen.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// A short House shadow on the barn boards and felt, driven exclusively by public deal cues.
    /// It owns no rules, actor seat, lights, audio or UI. The shared Devil sprite remains cache-owned.
    /// </summary>
    public sealed class DealerShadow : MonoBehaviour
    {
        public const float Duration = 1.8f;
        readonly DealerShadowCue cues = new DealerShadowCue();
        Transform visuals;
        SpriteRenderer wall, penumbra, felt;
        Material shadowMaterial;
        float age = Duration;

        public bool Playing => age < Duration && wall != null;
        public float Progress => Mathf.Clamp01(age / Duration);

        public static DealerShadow Create(Transform owner)
        {
            var go = new GameObject("Dealer shadow");
            go.transform.SetParent(owner, false);
            return go.AddComponent<DealerShadow>();
        }

        /// <summary>
        /// Call for every received public view, including the empty pre-deal view at game start.
        /// A late join's first snapshot is intentionally silent. Null clears the session baseline.
        /// </summary>
        public void Apply(GameView view)
        {
            bool deal = cues.Observe(view);
            if (view == null || view.Over || view.Phase == Phase.Over || view.Scene != null)
            {
                StopVisual();
                return;
            }
            if (!deal || !isActiveAndEnabled || !EnsureVisuals()) return;
            age = 0;
            Draw();
        }

        /// <summary>Hide immediately and reset for a new room/round; the next snapshot is baseline-only.</summary>
        public void Clear()
        {
            cues.Reset();
            StopVisual();
        }

        void Update()
        {
            if (!Playing) return;
            age = Mathf.Min(Duration, age + Time.unscaledDeltaTime);
            if (age >= Duration) StopVisual();
            else Draw();
        }

        bool EnsureVisuals()
        {
            if (wall) return true;
            var sprite = DirectionalCharacterArt.Frame("Devil", 0);
            if (!sprite) return false;
            // Resources keeps the original shader in player builds. Preserve the existing sprite material
            // if this device cannot use it; no placement, timing or public-cue behavior depends on the shader.
            var shader = Resources.Load<Shader>("Shaders/DevilShadow");
            if (shader && shader.isSupported)
                shadowMaterial = new Material(shader) { name = "Devil shadow / soft silhouette", hideFlags = HideFlags.HideAndDontSave };
            visuals = new GameObject("House shadow surfaces").transform;
            visuals.SetParent(transform, false);
            penumbra = MakeSurface("Wall penumbra", sprite, -22);
            wall = MakeSurface("Horned wall shadow", sprite, -21);
            felt = MakeSurface("Faint felt shadow", sprite, -20);
            return true;
        }

        SpriteRenderer MakeSurface(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(visuals, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (shadowMaterial) renderer.sharedMaterial = shadowMaterial;
            renderer.color = Color.clear;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        void Draw()
        {
            float t = Progress;
            float drift = Mathf.SmoothStep(0, 1, t);
            // Rise quickly as the cards leave the deck, linger, then slip away without a hard cut.
            float envelope = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / .18f))
                * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .53f) / .47f)));
            var position = new Vector3(Mathf.Lerp(-.32f, .28f, drift), .26f, 4.255f);
            var scale = new Vector3(Mathf.Lerp(1.16f, 1.22f, drift), Mathf.Lerp(.98f, 1.035f, drift), 1);
            var rotation = Quaternion.Euler(0, 0, Mathf.Lerp(5, -4, drift));

            // In front of the rear boards but behind the physical sign, beams, actors and table.
            SetSurface(wall, position, rotation, scale, envelope * .43f);
            SetSurface(penumbra, position + new Vector3(.012f, -.012f, .006f), rotation,
                Vector3.Scale(scale, new Vector3(1.045f, 1.025f, 1)), envelope * .085f);
            // A faint, flattened continuation lies under the cards; it never dims their faces.
            SetSurface(felt, new Vector3(Mathf.Lerp(-.22f, .18f, drift), .817f, -.48f),
                Quaternion.Euler(90, Mathf.Lerp(-8, 7, drift), 0), new Vector3(.68f, .75f, 1), envelope * .075f);
        }

        static void SetSurface(SpriteRenderer renderer, Vector3 position, Quaternion rotation, Vector3 scale, float opacity)
        {
            renderer.transform.SetPositionAndRotation(position, rotation);
            renderer.transform.localScale = scale;
            renderer.color = new Color(0, 0, 0, opacity);
            renderer.enabled = opacity > .001f;
        }

        void StopVisual()
        {
            age = Duration;
            if (wall) wall.enabled = false;
            if (penumbra) penumbra.enabled = false;
            if (felt) felt.enabled = false;
        }

        void OnDisable() => Clear();
        void OnDestroy()
        {
            if (visuals) Destroy(visuals.gameObject);
            if (shadowMaterial) Destroy(shadowMaterial);
        }
    }
}
