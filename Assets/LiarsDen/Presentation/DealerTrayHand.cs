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
        Camera cam;
        public bool Visible => hand && hand.gameObject.activeSelf;

        public static DealerTrayHand Create(Transform owner)
        {
            var go = new GameObject("Devil serving hand");
            go.transform.SetParent(owner, false);
            var instance = go.AddComponent<DealerTrayHand>();
            instance.Load();
            instance.Hide();
            return instance;
        }

        public void SetPose(Vector3 trayCenter, Vector3 travelDirection, float visibility)
        {
            if (!hand) return;
            visibility = Mathf.Clamp01(visibility);
            if (visibility < .015f) { Hide(); return; }
            if (!cam) cam = Camera.main;
            var right = cam ? cam.transform.right : Vector3.right;
            right.y = 0;
            right.Normalize();
            float side = Vector3.Dot(trayCenter, right) < -.15f ? -1 : 1;
            var reach = right * side;
            float entrance = Mathf.SmoothStep(0, 1, Mathf.Clamp01(visibility * 3));
            transform.position = trayCenter + reach * (.29f + .14f * (1-entrance))
                + new Vector3(0, .025f, -.025f);
            float yaw = Mathf.Atan2(reach.x, reach.z) * Mathf.Rad2Deg - 90;
            if (sleeveSign < 0) yaw += 180;
            // Lift the trailing sleeve away from the felt while the fingers meet the plank edge.
            transform.rotation = Quaternion.AngleAxis(35, Vector3.Cross(reach, Vector3.up))
                * Quaternion.Euler(0, yaw, 0);
            transform.localScale = Vector3.one * (1.05f * entrance);
            hand.gameObject.SetActive(true);
        }

        public void Hide() { if (hand) hand.gameObject.SetActive(false); }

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
