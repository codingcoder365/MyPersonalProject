using System;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsDen.Presentation
{
    /// <summary>A diffuse House shadow following the same public cosmetic pose as its serving hand.</summary>
    public sealed class DealerShadow : MonoBehaviour
    {
        public const float Duration = 1.8f;
        const float ServiceFade = .28f;
        static readonly int BlurId = Shader.PropertyToID("_BlurRadiusUV");
        static readonly int HornFocusId = Shader.PropertyToID("_HornFocus");
        readonly DealerShadowCue cues = new DealerShadowCue();
        Transform visuals;
        SpriteRenderer wall, penumbra, felt;
        Material shadowMaterial;
        Sprite shadowSprite;
        MaterialPropertyBlock properties;
        DealerPresence lastService;
        float age = Duration, serviceWeight, lean;
        int dealSide = 1, dealVariation;
        bool armed, followingService;

        /// <summary>World-space source/hand pose from the public tray/spike animation; sampled in LateUpdate.</summary>
        public Func<DealerPresence> ServiceSource;
        public bool Playing => wall != null && (age < Duration || serviceWeight > .001f);
        public float Progress => Mathf.Clamp01(age / Duration);
        public bool FollowingService => followingService;
        public int ServiceSide => serviceWeight > .001f ? lastService.Side : 0;
        public float ServiceWeight => serviceWeight;
        public Vector3 WallPosition => wall ? wall.transform.position : Vector3.zero;
        public float LeanDegrees => lean;

        public static DealerShadow Create(Transform owner)
        {
            var go = new GameObject("Dealer shadow");
            go.transform.SetParent(owner, false);
            return go.AddComponent<DealerShadow>();
        }

        /// <summary>Initial snapshots prime deal deduplication. Null/menu/over disarm even a stale service provider.</summary>
        public void Apply(GameView view)
        {
            bool deal = cues.Observe(view);
            if (view == null || view.Over || view.Phase == Phase.Over)
            {
                ResetVisual();
                return;
            }
            armed = true;
            if (view.Scene != null)
            {
                // Pulls cancel the unrelated dealing flourish, but the House can still serve a public shot.
                age = Duration;
                if (serviceWeight <= .001f) HideSurfaces();
                return;
            }
            if (!deal || !isActiveAndEnabled || !EnsureVisuals()) return;
            age = 0;
            dealSide = 1;
            dealVariation = Variant(view.Fx.N);
            if (serviceWeight <= .001f) DrawDeal();
        }

        /// <summary>Hide immediately; only a fresh valid Apply can rearm the effect after menu/disable.</summary>
        public void Clear()
        {
            cues.Reset();
            ResetVisual();
        }

        void LateUpdate()
        {
            if (!armed) return;
            float dt = Time.unscaledDeltaTime;
            age = Mathf.Min(Duration, age + dt);
            var sample = ServiceSource != null ? ServiceSource() : default;
            followingService = sample.Active && Finite(sample.Position) && Finite(sample.Hand)
                && Finite(sample.Weight) && sample.Weight > .001f;
            if (followingService)
            {
                sample.Side = sample.Side < 0 ? -1 : 1;
                sample.Variation = Variant(sample.Variation);
                lastService = sample;
                // The hand already eases its visibility. Use that same envelope, without a second motion clock.
                serviceWeight = Mathf.Clamp01(sample.Weight);
                age = Duration; // A service pose supersedes a deal, which must not replay after the hand leaves.
            }
            else serviceWeight = Mathf.MoveTowards(serviceWeight, 0, dt / ServiceFade);

            if (serviceWeight > .001f)
            {
                if (EnsureVisuals()) DrawService();
            }
            else if (age < Duration)
            {
                if (EnsureVisuals()) DrawDeal();
            }
            else
            {
                lastService = default;
                HideSurfaces();
            }
        }

        bool EnsureVisuals()
        {
            if (wall) return true;
            var source = DirectionalCharacterArt.Frame("Devil", 0);
            if (!source) return false;
            var shader = Resources.Load<Shader>("Shaders/DevilShadow");
            if (shader && shader.isSupported)
                shadowMaterial = new Material(shader) { name = "Devil shadow / diffuse", hideFlags = HideFlags.HideAndDontSave };
            // A tight sprite mesh would clip the outward penumbra to the old cutout, even with a real blur.
            // Only this geometry wrapper is owned here; the original Devil texture and cached sprite are shared.
            var pivot = new Vector2(source.pivot.x / source.rect.width, source.pivot.y / source.rect.height);
            shadowSprite = Sprite.Create(source.texture, source.rect, pivot, source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            shadowSprite.name = "Devil shadow / full rectangle alpha";
            shadowSprite.hideFlags = HideFlags.HideAndDontSave;
            properties = new MaterialPropertyBlock();
            visuals = new GameObject("House shadow surfaces").transform;
            visuals.SetParent(transform, false);
            penumbra = MakeSurface("Wall penumbra", -22, .058f, .68f);
            wall = MakeSurface("Horned wall shadow", -21, .026f, .42f);
            felt = MakeSurface("Faint felt shadow", -20, .045f, 1);
            return true;
        }

        SpriteRenderer MakeSurface(string name, int order, float blur, float hornFocus)
        {
            var go = new GameObject(name);
            go.transform.SetParent(visuals, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = shadowSprite;
            if (shadowMaterial) renderer.sharedMaterial = shadowMaterial;
            renderer.color = Color.clear;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            properties.Clear();
            properties.SetFloat(BlurId, blur);
            properties.SetFloat(HornFocusId, hornFocus);
            renderer.SetPropertyBlock(properties);
            return renderer;
        }

        void DrawDeal()
        {
            float t = Progress;
            float reach = Mathf.Sin(t * Mathf.PI);
            float envelope = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / .18f))
                * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .53f) / .47f)));
            float variant = dealVariation - 1;
            // Small lean-and-return variants near one source, never an arbitrary left-to-right traverse.
            var position = new Vector3(dealSide * (.32f + reach * .025f) + variant * .025f, .07f + reach * .018f, 4.255f);
            var scale = new Vector3(1.30f + reach * .035f, 1.05f + reach * .075f + variant * .006f, 1);
            lean = Mathf.Clamp(-dealSide * (1 + reach * 2.5f) + variant * .8f, -9, 9);
            DrawSurfaces(position, scale, lean, envelope, new Vector3(dealSide * .17f, .817f, -.48f), dealSide * -7);
        }

        void DrawService()
        {
            var pose = lastService;
            var reach = pose.Hand - pose.Position;
            float side = pose.Side;
            float variant = pose.Variation - 1;
            // The body looms as the same hand reaches in. No independent oscillation or
            // camera-derived origin is introduced; withdrawal naturally reverses this pose.
            float reachAmount = Mathf.SmoothStep(0, 1, Mathf.Clamp01(reach.magnitude / 3.8f));
            // All actual gestures enter from the right. Follow their latched anchor and reach;
            // neither a destination on the left nor a moving camera can switch the shadow's origin.
            float origin = side * (1.65f + Mathf.Clamp(Mathf.Abs(pose.Position.x) - 2.5f, 0, 1.2f) * .25f);
            float x = Mathf.Clamp(origin + Mathf.Clamp(reach.x * .05f, -.16f, .16f), -2.1f, 2.1f);
            float y = .07f + reachAmount * .018f + Mathf.Clamp((pose.Position.y - 1.35f) * .025f + reach.y * .015f, -.020f, .020f);
            var position = new Vector3(x, y, 4.255f);
            // Horn tips must fit BELOW the sign, not grow into it or above the camera frame.
            // At the original camera's 19-degree pitch, world y3.1 is already offscreen;
            // this projected height puts the tips near y2.0 while the broad body stays diffuse.
            var scale = new Vector3(1.30f + reachAmount * .055f + Mathf.Clamp(reach.z * .025f, -.025f, .035f),
                1.05f + reachAmount * .10f + variant * .006f + Mathf.Clamp(-reach.y * .012f, -.012f, .012f), 1);
            lean = Mathf.Clamp(-reach.x * 2.2f + variant * side * 1.2f, -9, 9);
            var feltPosition = new Vector3(Mathf.Clamp(pose.Hand.x * .43f + side * .16f, -1.25f, 1.25f),
                .817f, Mathf.Clamp(pose.Hand.z * .35f - .45f, -.8f, .62f));
            DrawSurfaces(position, scale, lean, serviceWeight, feltPosition, -side * 9 + Mathf.Clamp(reach.x * 4, -12, 12));
        }

        void DrawSurfaces(Vector3 position, Vector3 scale, float roll, float weight, Vector3 feltPosition, float feltYaw)
        {
            var rotation = Quaternion.Euler(0, 0, roll);
            // Both layers are black soft darkening, with a broad aligned penumbra and no outline or glow.
            SetSurface(wall, position, rotation, scale, weight * .43f);
            SetSurface(penumbra, position + new Vector3(0, -.008f, .006f), rotation,
                Vector3.Scale(scale, new Vector3(1.055f, 1.025f, 1)), weight * .08f);
            SetSurface(felt, feltPosition, Quaternion.Euler(90, feltYaw, 0), new Vector3(.68f, .75f, 1), weight * .070f);
        }

        static void SetSurface(SpriteRenderer renderer, Vector3 position, Quaternion rotation, Vector3 scale, float opacity)
        {
            renderer.transform.SetPositionAndRotation(position, rotation);
            renderer.transform.localScale = scale;
            renderer.color = new Color(0, 0, 0, opacity);
            renderer.enabled = opacity > .001f;
        }

        void ResetVisual()
        {
            armed = followingService = false;
            age = Duration;
            serviceWeight = lean = 0;
            lastService = default;
            HideSurfaces();
        }

        void HideSurfaces()
        {
            if (wall) wall.enabled = false;
            if (penumbra) penumbra.enabled = false;
            if (felt) felt.enabled = false;
        }

        static int Variant(int value) => (value % 3 + 3) % 3;
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        void OnDisable() => Clear();
        void OnDestroy()
        {
            if (visuals) Destroy(visuals.gameObject);
            if (shadowMaterial) Destroy(shadowMaterial);
            if (shadowSprite) Destroy(shadowSprite);
        }
    }
}
