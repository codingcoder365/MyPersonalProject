using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// The Devil's hand with a poison vial (tools/art/build_devil_vial.py). It swoops over a list of glasses, tips the
    /// vial over each one and lets a single green drop fall in, then withdraws into the dark. Purely theatrical: which
    /// glass it visits means nothing, because the shuffle that follows hides it, exactly like the engine's hidden chamber.
    /// </summary>
    public sealed class DevilSpike : MonoBehaviour
    {
        const float StopTime = .52f, DropAt = .26f, DropFall = .2f, EnterTime = .3f, ExitTime = .35f;
        const float HoverHeight = .12f, ModelScale = 1.7f;

        Transform model, dropT;
        SpriteRenderer drop;
        Vector3 localVialDir = Vector3.down, localSleeveDir = Vector3.right;
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly List<Vector3> stops = new List<Vector3>();
        Action<int> dropped;
        float startedAt = -1f;
        int droppedCount;
        Camera cam;

        public bool Busy => startedAt >= 0f;
        public bool HasModel => model;
        /// <summary>How many drops have landed in the current tour.</summary>
        public int Dropped => droppedCount;

        public static DevilSpike Create()
        {
            var go = new GameObject("Devil Spike");
            var spike = go.AddComponent<DevilSpike>();
            spike.Load();
            go.SetActive(false);
            return spike;
        }

        /// <summary>Visit each glass top in order; <paramref name="onDrop"/> gets the stop index when its drop lands.</summary>
        public void Visit(IList<Vector3> glassTops, Action<int> onDrop)
        {
            stops.Clear();
            stops.AddRange(glassTops);
            dropped = onDrop;
            droppedCount = 0;
            startedAt = ShotTrays.Now;
            gameObject.SetActive(stops.Count > 0);
            if (stops.Count == 0) startedAt = -1f;
        }

        public void Cancel()
        {
            startedAt = -1f;
            stops.Clear();
            dropped = null;
            if (drop) drop.enabled = false;
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (startedAt < 0f) return;
            if (!cam) cam = Camera.main;
            float age = ShotTrays.Now - startedAt;
            float total = EnterTime + stops.Count * StopTime + ExitTime;
            if (age >= total) { Cancel(); return; }

            Vector3 away = cam ? cam.transform.forward : Vector3.forward;
            away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
            // The House deals from the camera's side of the table: the arm reaches in from below the frame, like a
            // dealer leaning across the felt, so it never covers the players sitting behind their trays.
            Vector3 camRight = cam ? cam.transform.right : Vector3.right;
            Vector3 lair = stops[0] + Vector3.up * .35f - away * .5f + camRight * ArmSide(stops[0]) * .8f;
            Vector3 exit = stops[stops.Count - 1] + Vector3.up * .35f - away * .5f + camRight * ArmSide(stops[stops.Count - 1]) * .8f;

            Vector3 mouth;
            float pour = 0f, grow = 1f;
            if (age < EnterTime)
            {
                float t = Mathf.SmoothStep(0f, 1f, age / EnterTime);
                mouth = Vector3.Lerp(lair, Above(0), t);
                grow = t;
            }
            else if (age < EnterTime + stops.Count * StopTime)
            {
                float local = age - EnterTime;
                int i = Mathf.Min(stops.Count - 1, (int)(local / StopTime));
                float t = local - i * StopTime;
                // Slide over from the previous glass, tip, drip, straighten.
                Vector3 from = i == 0 ? Above(0) : Above(i - 1);
                mouth = Vector3.Lerp(from, Above(i), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .16f)));
                pour = Mathf.Sin(Mathf.Clamp01((t - .08f) / (StopTime - .14f)) * Mathf.PI);
                float fall = (t - DropAt) / DropFall;
                bool falling = fall >= 0f && fall < 1f;
                drop.enabled = falling;
                if (falling)
                {
                    dropT.position = Vector3.Lerp(Above(i) - Vector3.up * .012f, stops[i] + Vector3.up * .01f, fall * fall);
                    dropT.rotation = cam ? cam.transform.rotation : Quaternion.identity;
                }
                if (droppedCount <= i && fall >= 1f)
                {
                    droppedCount = i + 1;
                    dropped?.Invoke(i);
                }
            }
            else
            {
                float t = Mathf.SmoothStep(0f, 1f, (age - EnterTime - stops.Count * StopTime) / ExitTime);
                mouth = Vector3.Lerp(Above(stops.Count - 1), exit, t);
                grow = 1f - t;
                drop.enabled = false;
            }
            transform.SetPositionAndRotation(mouth, Pose(away, ArmSide(mouth), pour));
            transform.localScale = Vector3.one * ModelScale * Mathf.Max(.001f, grow);
        }

        Vector3 Above(int i) => stops[i] + Vector3.up * HoverHeight;

        /// <summary>+1 when the arm should reach in from screen right (glass right of centre), -1 from the left.</summary>
        float ArmSide(Vector3 mouth)
        {
            if (!cam) return 1f;
            return Vector3.Dot(mouth - cam.transform.position, cam.transform.right) >= 0f ? 1f : -1f;
        }

        /// <summary>
        /// Mouth down over the glass; the sleeve runs out sideways toward the nearer screen edge, a little toward the
        /// camera (the House's side of the table) and up, so the hand and vial are seen in profile, never end-on.
        /// </summary>
        Quaternion Pose(Vector3 away, float side, float pour)
        {
            Vector3 right = cam ? cam.transform.right : Vector3.right;
            right.y = 0f;
            right = right.sqrMagnitude > 1e-4f ? right.normalized : Vector3.right;
            Vector3 armOut = (right * side - away * .35f).normalized;
            var mouthDown = Quaternion.FromToRotation(localVialDir, Vector3.up);
            var sleeve = mouthDown * localSleeveDir;
            sleeve.y = 0f;
            var turn = sleeve.sqrMagnitude > 1e-4f ? Quaternion.FromToRotation(sleeve.normalized, armOut) : Quaternion.identity;
            // AngleAxis(θ, up × d) turns d downward for θ > 0, so a negative angle lifts the sleeve up and away.
            var leanAxis = Vector3.Cross(Vector3.up, armOut);
            float lean = -Mathf.Lerp(38f, 12f, pour);
            return Quaternion.AngleAxis(lean, leanAxis) * turn * mouthDown;
        }

        // ---------- model ----------

        void Load()
        {
            var prefab = Resources.Load<GameObject>("Environment/DevilVial");
            var part = prefab ? FindDeep(prefab.transform, "DevilVial") : null;
            if (part)
            {
                var go = Instantiate(part.gameObject, transform, false);
                go.name = "Devil's hand with vial (Blender)";
                model = go.transform;
                model.localPosition = Vector3.zero;
                model.localRotation = Quaternion.identity;
                model.localScale = Vector3.one;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = Remap(mats[i]);
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
                // The exporter merges the part into one mesh. Directions come from the builder's geometry
                // (Blender: vial base→mouth = (sin 28.6°, 0, cos 28.6°), sleeve trailing along +X/down), mapped to
                // Unity as (x, z, y) with X possibly mirrored by the FBX conversion: the hand's mass sits on Blender +X.
                var mass = MassCenter(model);
                float sx = mass.x < 0f ? -1f : 1f;
                localVialDir = new Vector3(-.479f * sx, -.878f, 0f);   // from the mouth toward the vial's base
                localSleeveDir = new Vector3(.869f * sx, -.495f, 0f);  // from the vial toward the sleeve
            }
            else
            {
                // Missing asset: a plain green vial so the gag still reads.
                var vial = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(vial.GetComponent<Collider>());
                vial.transform.SetParent(transform, false);
                vial.transform.localScale = new Vector3(.05f, .06f, .05f);
                vial.transform.localPosition = Vector3.up * .06f;
                vial.GetComponent<Renderer>().sharedMaterial = Remap(null);
                model = vial.transform;
                localVialDir = Vector3.up;
            }
            // The drop is its own object so it falls straight down instead of riding the hand's scale and tilt.
            dropT = new GameObject("Poison drop").transform;
            drop = dropT.gameObject.AddComponent<SpriteRenderer>();
            drop.sprite = ShotGlassRow.SoftDot;
            drop.color = new Color(.56f, .9f, .27f, 1f);
            dropT.localScale = new Vector3(.032f, .045f, 1f) / .64f;
            drop.enabled = false;
        }

        static Vector3 MassCenter(Transform root)
        {
            var sum = Vector3.zero;
            int n = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                sum += root.InverseTransformPoint(mf.transform.TransformPoint(mf.sharedMesh.bounds.center));
                n++;
            }
            return n > 0 ? sum / n : Vector3.zero;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found) return found;
            }
            return null;
        }

        /// <summary>Rebuild URP materials from the DV_&lt;Name&gt;_&lt;hex&gt; names (same idea as the revolver).</summary>
        Material Remap(Material source)
        {
            string name = source ? source.name.Replace(" (Instance)", "") : "DV_VialGlass_2e6a45";
            if (materials.TryGetValue(name, out var cached)) return cached;
            ColorUtility.TryParseHtmlString("#2e6a45", out var color);
            int split = name.LastIndexOf('_');
            if (split >= 0 && name.Length >= split + 7 && ColorUtility.TryParseHtmlString("#" + name.Substring(split + 1, 6), out var parsed))
                color = parsed;
            // Flat colour with the model's ink hulls reads like the 2D cast and stays visible in the dim barn;
            // only the glass and brass keep real lighting for their shine.
            bool unlit = !(name.Contains("_VialGlass_") || name.Contains("_Brass_"));
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { name = "Devil vial / " + name, color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", name.Contains("Brass") ? .7f : 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", name.Contains("VialGlass") ? .85f : name.Contains("Brass") ? .55f : name.Contains("Devil") ? .35f : .2f);
            materials[name] = m;
            return m;
        }

        void OnDestroy()
        {
            foreach (var m in materials.Values) if (m) Destroy(m);
            if (dropT) Destroy(dropT.gameObject);
        }
    }
}
