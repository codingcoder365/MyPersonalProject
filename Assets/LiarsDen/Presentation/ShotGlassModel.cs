using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsDen.Presentation
{
    /// <summary>One original Blender glass. All six use the same art; only public states change liquid.</summary>
    public sealed class ShotGlassModel : MonoBehaviour
    {
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;
        Renderer[] liquids;
        public Renderer Shell { get; private set; }
        public Color Tint { get; private set; } = Color.white;
        public bool HasLiquid { get; private set; }
        public bool HasModel => Shell && liquids != null && liquids.Length == 2;

        public static ShotGlassModel Create(Transform parent, Material shell, Material edge, Material liquid, Material surface, int index)
        {
            var source = Resources.Load<GameObject>("Environment/HouseShotGlass");
            if (!source) throw new System.InvalidOperationException("HouseShotGlass Blender asset is missing.");
            var go = Instantiate(source, parent, false);
            go.name = "Shot " + index;
            var model = go.AddComponent<ShotGlassModel>();
            model.block = new MaterialPropertyBlock();
            var liquidParts = new System.Collections.Generic.List<Renderer>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                bool isGlass = r.name == "GlassShell";
                if (isGlass)
                {
                    var slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = slots[i] && slots[i].name.Contains("GlassEdge") ? edge : shell;
                    r.sharedMaterials = slots;
                }
                else r.sharedMaterial = r.name == "AmberSurface" ? surface : liquid;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
                if (isGlass) model.Shell = r;
                else if (r.name == "AmberVolume" || r.name == "AmberSurface") liquidParts.Add(r);
            }
            model.liquids = liquidParts.ToArray();
            if (!model.HasModel) throw new System.InvalidOperationException("HouseShotGlass needs shell, volume and surface meshes.");
            model.SetState(GlassState.Full);
            return model;
        }

        public void SetState(GlassState state)
        {
            HasLiquid = state == GlassState.Full;
            foreach (var r in liquids) r.enabled = HasLiquid;
        }

        public void SetTint(Color tint)
        {
            Tint = tint;
            block.Clear();
            block.SetColor(TintId, tint);
            Shell.SetPropertyBlock(block);
            block.Clear();
            foreach (var r in liquids)
            {
                block.SetColor(BaseColorId, r.sharedMaterial.GetColor(BaseColorId) * tint);
                r.SetPropertyBlock(block);
            }
        }
    }
}
