using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Reusable liquid-surface effect. Play only from the public Devil drop callback, then Cancel
    /// before shuffling; this component neither knows nor marks the engine's hidden poisoned glass.
    /// </summary>
    public sealed class PoisonRipple : MonoBehaviour
    {
        public const float Duration = PoisonRippleEnvelope.Duration;
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        static readonly int ColourId = Shader.PropertyToID("_Color");
        static readonly Color Emerald = new Color(.18f, .88f, .42f, 1);
        Transform surface;
        MeshRenderer ripple;
        Mesh ownedMesh;
        Material ownedMaterial;
        MaterialPropertyBlock properties;
        Vector3 fullSize;
        float elapsed = Duration;
        bool shaderEffect;

        public bool Playing => ripple && ripple.enabled && elapsed < Duration;
        public float Progress => Mathf.Clamp01(elapsed / Duration);
        public bool UsesRippleShader => shaderEffect;

        public static PoisonRipple Create(Transform parent)
        {
            var go = new GameObject("Poison liquid ripple");
            go.transform.SetParent(parent, false);
            return go.AddComponent<PoisonRipple>();
        }

        /// <param name="worldPoint">Liquid surface centre, slightly above the glass sprite's meniscus.</param>
        /// <param name="diameter">Full world-space diameter; keep it inside the glass lip.</param>
        public void Play(Vector3 worldPoint, float diameter = .075f)
        {
            Cancel();
            if (!isActiveAndEnabled || !Finite(worldPoint.x) || !Finite(worldPoint.y) || !Finite(worldPoint.z)) return;
            if (!EnsureSurface()) return;
            diameter = Finite(diameter) ? Mathf.Clamp(diameter, .025f, .25f) : .075f;
            surface.SetPositionAndRotation(worldPoint, Quaternion.Euler(90, 0, 0));
            var parentScale = surface.parent.lossyScale;
            fullSize = new Vector3(diameter / SafeScale(parentScale.x), diameter / SafeScale(parentScale.y),
                diameter / SafeScale(parentScale.z));
            elapsed = 0;
            ripple.enabled = true;
            Draw();
        }

        public void Cancel()
        {
            elapsed = Duration;
            if (ripple) ripple.enabled = false;
        }

        void Update()
        {
            if (!Playing) return;
            elapsed = Mathf.Min(Duration, elapsed + Time.unscaledDeltaTime);
            if (elapsed >= Duration) Cancel();
            else Draw();
        }

        void Draw()
        {
            float opacity = PoisonRippleEnvelope.Opacity(elapsed);
            properties.Clear();
            if (shaderEffect)
            {
                surface.localScale = fullSize;
                properties.SetFloat(ProgressId, Progress);
                properties.SetFloat(OpacityId, opacity);
            }
            else
            {
                surface.localScale = fullSize * Mathf.Lerp(.25f, 1, Mathf.Sqrt(Progress));
                properties.SetColor(ColourId, new Color(Emerald.r, Emerald.g, Emerald.b, opacity));
            }
            ripple.SetPropertyBlock(properties);
        }

        bool EnsureSurface()
        {
            if (ripple) return true;
            // A shader inside Resources is retained in standalone builds without Always Included settings.
            var shader = Resources.Load<Shader>("Effects/PoisonRipple");
            shaderEffect = shader && shader.isSupported;
            if (!shaderEffect) shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported) return false;
            ownedMaterial = new Material(shader) { name = "Poison ripple / owned", hideFlags = HideFlags.DontSave };
            if (!shaderEffect) ownedMaterial.color = Emerald;
            ownedMesh = shaderEffect ? Quad() : Ring();
            var go = new GameObject("Liquid surface", typeof(MeshFilter), typeof(MeshRenderer));
            surface = go.transform; surface.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = ownedMesh;
            ripple = go.GetComponent<MeshRenderer>(); ripple.sharedMaterial = ownedMaterial;
            ripple.shadowCastingMode = ShadowCastingMode.Off;
            ripple.receiveShadows = false;
            ripple.lightProbeUsage = LightProbeUsage.Off;
            ripple.reflectionProbeUsage = ReflectionProbeUsage.Off;
            ripple.sortingOrder = 2;
            ripple.enabled = false;
            properties = new MaterialPropertyBlock();
            return true;
        }

        static Mesh Quad()
        {
            var mesh = new Mesh { name = "Poison ripple / quad", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[] { new Vector3(-.5f,-.5f,0), new Vector3(.5f,-.5f,0), new Vector3(.5f,.5f,0), new Vector3(-.5f,.5f,0) };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        // Minimal missing-shader fallback: one expanding annulus, never an opaque square or persistent marker.
        static Mesh Ring()
        {
            const int segments = 40;
            var vertices = new Vector3[segments * 2];
            var colours = new Color[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                var direction = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                vertices[i * 2] = direction * .5f; vertices[i * 2 + 1] = direction * .39f;
                colours[i * 2] = colours[i * 2 + 1] = Color.white;
                uv[i * 2] = uv[i * 2 + 1] = Vector2.one * .5f;
                int next = (i + 1) % segments * 2, k = i * 6;
                triangles[k] = i * 2; triangles[k + 1] = next; triangles[k + 2] = i * 2 + 1;
                triangles[k + 3] = next; triangles[k + 4] = next + 1; triangles[k + 5] = i * 2 + 1;
            }
            var mesh = new Mesh { name = "Poison ripple / fallback ring", hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices; mesh.colors = colours; mesh.uv = uv; mesh.triangles = triangles;
            mesh.RecalculateBounds(); return mesh;
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static float SafeScale(float value) => Mathf.Max(.0001f, Mathf.Abs(value));
        void OnDisable() => Cancel();
        void OnDestroy()
        {
            Cancel();
            if (surface) Destroy(surface.gameObject);
            if (ownedMaterial) Destroy(ownedMaterial);
            if (ownedMesh) Destroy(ownedMesh);
        }
    }
}
