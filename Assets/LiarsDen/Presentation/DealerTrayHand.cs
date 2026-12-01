using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsDen.Presentation
{
    /// <summary>The existing original Devil hand serves the tray; it carries no weapon or poison vial.</summary>
    public sealed class DealerTrayHand : MonoBehaviour
    {
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        Transform hand;
        float sleeveSign = 1;
        DealerMotion.Plan plan;
        bool planned;
        DealerPresence presence;
        public bool Visible => hand && hand.gameObject.activeSelf;
        public DealerPresence Presence => Visible ? presence : default;

        public static DealerTrayHand Create(Transform owner)
        {
            var go = new GameObject("Devil serving hand");
            go.transform.SetParent(owner, false);
            var instance = go.AddComponent<DealerTrayHand>();
            instance.Load();
            instance.Hide();
            return instance;
        }

        public void Begin(DealerMotion.Plan activity)
        {
            plan = activity;
            planned = true;
            presence = default;
        }

        /// <summary>Full-scale reach, contact during the tray's slide, then withdrawal to the same source.</summary>
        public void SetPassPose(Vector3 trayCenter, Vector3 travelDirection, float progress)
        {
            if (!hand) return;
            if (!planned) Begin(DealerMotion.Begin(new Vector3(0, trayCenter.y, 0), trayCenter, 0));
            progress = Mathf.Clamp01(progress);
            float weight = DealerMotion.Weight(progress);
            if (weight < .015f) { Hide(); return; }
            var outward = DealerMotion.Outward(trayCenter, plan);
            var contact = trayCenter + outward * .29f + Vector3.up * .025f;
            // The lower-right entry was captured before any close-up or orbit. Its matching
            // shadow uses this same anchor throughout approach, contact and withdrawal.
            var outside = plan.Source;
            Vector3 position;
            if (progress < .22f)
                position = DealerMotion.Path(outside, contact, progress / .22f, plan);
            else if (progress > .78f)
                position = DealerMotion.Path(contact, outside, (progress - .78f) / .22f, plan);
            else position = contact;
            Pose(position, outward, weight);
        }

        // Retained for callers that supply a contact envelope rather than a complete pass.
        public void SetPose(Vector3 trayCenter, Vector3 travelDirection, float visibility)
        {
            if (!hand) return;
            if (!planned) Begin(DealerMotion.Begin(new Vector3(0, trayCenter.y, 0), trayCenter, 0));
            visibility = Mathf.Clamp01(visibility);
            if (visibility < .015f) { Hide(); return; }
            var reach = DealerMotion.Outward(trayCenter, plan);
            Pose(trayCenter + reach * (.29f + 1.05f * (1 - visibility))
                + Vector3.up * (.025f + .22f * (1 - visibility)), reach, visibility);
        }

        void Pose(Vector3 position, Vector3 reach, float weight)
        {
            transform.position = position;
            float yaw = Mathf.Atan2(reach.x, reach.z) * Mathf.Rad2Deg - 90;
            if (sleeveSign < 0) yaw += 180;
            // Lift the trailing sleeve away from the felt while the fingers meet the plank edge.
            transform.rotation = Quaternion.AngleAxis(35, Vector3.Cross(reach, Vector3.up))
                * Quaternion.Euler(0, yaw, 0);
            transform.localScale = Vector3.one * 1.05f;
            hand.gameObject.SetActive(true);
            presence = new DealerPresence { Active = true, Position = plan.Source, Hand = position,
                Weight = weight, Side = plan.Side, Variation = plan.Variation };
        }

        public void Hide() { presence = default; if (hand) hand.gameObject.SetActive(false); }

        void Load()
        {
            var prefab = Resources.Load<GameObject>("Environment/Revolver");
            var source = prefab ? Find(prefab.transform, "DevilHand") : null;
            if (!source) return;
            hand = Instantiate(source.gameObject, transform, false).transform;
            hand.name = "Original Devil hand / serving";
            hand.localPosition = Vector3.zero;
            hand.localRotation = Quaternion.identity;
            hand.localScale = Vector3.one;
            var mf = hand.GetComponentInChildren<MeshFilter>();
            if (mf && mf.sharedMesh) sleeveSign = mf.sharedMesh.bounds.center.x < 0 ? -1 : 1;
            foreach (var renderer in hand.GetComponentsInChildren<Renderer>(true))
            {
                var shared = renderer.sharedMaterials;
                for (int i=0;i<shared.Length;i++) shared[i]=Remap(shared[i]);
                renderer.sharedMaterials=shared;
                renderer.shadowCastingMode=ShadowCastingMode.On;
            }
            foreach (var collider in hand.GetComponentsInChildren<Collider>(true)) Destroy(collider);
        }

        Material Remap(Material source)
        {
            string name = source ? source.name.Replace(" (Instance)", "") : "RV_Devil_c0392b";
            if (materials.TryGetValue(name, out var material)) return material;
            Color color = new Color(.75f,.22f,.17f);
            int split=name.LastIndexOf('_');
            if(split>=0 && name.Length>=split+7 && ColorUtility.TryParseHtmlString("#"+name.Substring(split+1,6),out var parsed)) color=parsed;
            var shader=Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            material=new Material(shader){name="Dealer serving / "+name,color=color};
            if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",color);
            materials[name]=material;
            return material;
        }

        static Transform Find(Transform parent, string name)
        {
            if(parent.name==name)return parent;
            foreach(Transform child in parent){var result=Find(child,name);if(result)return result;}
            return null;
        }
        void OnDisable()=>Hide();
        void OnDestroy(){foreach(var material in materials.Values)if(material)Destroy(material);}
    }
}
