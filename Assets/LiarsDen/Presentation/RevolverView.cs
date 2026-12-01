using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Moves the scene's "Revolver" prop: it rests on the felt, floats up to the victim's head during a pull,
    /// shakes through the spin, kicks on BANG, then slides home. The model's barrel points along local +X.
    ///
    /// When Resources/Environment/Revolver.fbx exists (built by tools/art/build_revolver.py) it replaces the
    /// primitive placeholder at runtime: the cylinder spins during the spin, the hammer cocks and drops on the
    /// result, and the Devil's hand holds the gun while it's up (so it never just floats).
    /// Purely presentation: it only reacts to Present / GoHome / Shaking / Kick, never to hidden results.
    /// </summary>
    public sealed class RevolverView : MonoBehaviour
    {
        // Part pivots and muzzle from build_revolver.py, in Blender space (x = along the barrel, z = up, all y = 0).
        static readonly Vector2 CylinderPivot = new Vector2(0.0325f, 0.012f);
        static readonly Vector2 HammerPivot = new Vector2(-0.052f, 0.05f);
        static readonly Vector2 HandPivot = new Vector2(-0.09f, -0.075f);
        static readonly Vector2 ModelMuzzle = new Vector2(0.3395f, 0.032f);
        const float HammerCockDegrees = 38f;

        Vector3 homePos;
        Quaternion homeRot;
        Vector3 targetPos, curPos;
        Quaternion targetRot, curRot;
        float shake, kick;
        Camera cam;

        // Blender model (optional).
        Transform model, cylinder, hammer, hand;
        float axisSign = 1f; // +1 if the import kept the barrel on +X, -1 if it mirrored it
        float cylinderAngle, spinStart, prepareAge, hammerAngle, handAmount;
        bool presented, shaking, resolved, newPresentation, returning;
        int servingSide;
        Vector3 shoulder;
        DealerMotion.Plan plan;
        Vector3 preparePos, returnFrom;
        Quaternion prepareRot, returnRotation;
        float returnAge;
        int presentationSerial;
        // The public result arrives no sooner than 1.7 seconds. Finish the mechanism early,
        // leaving a visible, motionless beat without predicting when/how the result will arrive.
        public const float CylinderSpinSeconds = .95f;
        const float EnterSeconds = .28f, AimSeconds = .16f, ReturnSeconds = .24f;
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        public bool Shaking
        {
            get => shaking;
            set
            {
                if (value == shaking) return;
                shaking = value;
                if (value)
                {
                    prepareAge = 0;
                    spinStart = Mathf.Round(cylinderAngle / 60f) * 60f;
                    resolved = false;
                    newPresentation = true;
                }
                else FinishPull();
            }
        }
        public bool CylinderSpinning => shaking && !resolved && prepareAge < CylinderSpinSeconds;
        public bool Aiming => presented && (resolved || prepareAge >= CylinderSpinSeconds);
        public bool HammerCocked => !resolved && Mathf.Abs(hammerAngle) > HammerCockDegrees - 1;
        public float CylinderAngle => cylinderAngle;
        public bool Presented => presented;
        public DealerPresence Presence => new DealerPresence
        {
            Active = HandVisible && handAmount > .001f, Position = shoulder, Hand = hand ? hand.position : transform.position,
            Side = servingSide, Weight = handAmount, Variation = plan.Variation
        };

        /// <summary>True when the Blender model replaced the primitive placeholder.</summary>
        public bool HasModel => model;

        /// <summary>True while the Devil's hand is (at least partly) on screen.</summary>
        public bool HandVisible => hand && hand.gameObject.activeSelf;

        /// <summary>Where the BANG! flag pops out.</summary>
        public Vector3 Muzzle => model
            ? model.TransformPoint(new Vector3(axisSign * ModelMuzzle.x, ModelMuzzle.y, 0f))
            : transform.position + transform.right * 0.32f;

        void Awake()
        {
            LoadModel();
            homePos = targetPos = curPos = transform.position + (model ? Vector3.up * 0.025f : Vector3.zero);
            homeRot = targetRot = curRot = transform.rotation;
        }

        /// <summary>Camera push-in and zoom for the revolver close-up (looser than the default so neighbours aren't sliced).</summary>
        public const float FocusPush = 0.38f, FocusZoom = 0.9f;

        public void Present(Vector3 head)
        {
            // Repeated public snapshots must not recapture a moving close-up camera or restart entry.
            if (presented && !newPresentation) return;
            if (!cam) cam = Camera.main;
            var right = cam ? cam.transform.right : Vector3.right;
            var toCam = cam ? (cam.transform.position - head).normalized : Vector3.back;
            plan = DealerMotion.Begin(new Vector3(0, .82f, .2f), head, presentationSerial++, cam);
            servingSide = plan.Side;
            shoulder = plan.Source;
            // Enter from the same low-right House position as the vial and tray. The barrel is
            // prepared low, then aimed only after the cylinder has settled, before the public result.
            targetPos = head + right * .50f + toCam * .22f + Vector3.up * .27f;
            var dir = (head - targetPos).normalized;
            // Align local +X (the barrel) with dir, grip pointing down.
            targetRot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
            preparePos = targetPos + right * .22f + toCam * .16f - Vector3.up * .38f;
            prepareRot = targetRot * Quaternion.Euler(0, 0, 24);
            curPos = shoulder;
            curRot = prepareRot;
            transform.SetPositionAndRotation(curPos, curRot);
            handAmount = 0;
            if (hand) hand.gameObject.SetActive(false);
            returning = newPresentation = false;
            presented = true;
        }

        /// <summary>Where the close-up should look: between the victim's head and the raised gun.</summary>
        public Vector3 FramingPoint(Vector3 head) => Vector3.Lerp(head, targetPos, presented ? 0.35f : 0f);

        public void GoHome()
        {
            if (presented)
            {
                returning = true;
                returnAge = 0;
                returnFrom = curPos;
                returnRotation = curRot;
            }
            presented = false;
            newPresentation = false;
            Shaking = false;
            targetPos = homePos;
            targetRot = homeRot;
        }

        public void Kick()
        {
            FinishPull();
            kick = 1f;
        }

        /// <summary>Public click/bang (including a late result snapshot): lock before the hammer drops.</summary>
        public void FinishPull()
        {
            shaking = false;
            resolved = true;
            shake = 0;
            cylinderAngle = Mathf.Round(cylinderAngle / 60f) * 60f;
            hammerAngle = 0;
            // An early/late public result cannot fire while the prop is still entering or preparing.
            if (presented)
            {
                curPos = targetPos;
                curRot = targetRot;
                transform.SetPositionAndRotation(curPos, curRot);
            }
            if (cylinder) cylinder.localRotation = Quaternion.Euler(cylinderAngle, 0, 0);
            if (hammer) hammer.localRotation = Quaternion.identity;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (shaking && !resolved) prepareAge += dt;
            shake = Mathf.MoveTowards(shake, CylinderSpinning ? .3f : 0f, dt * 5f);
            kick = Mathf.MoveTowards(kick, 0f, dt * 3f);
            if (presented && shaking && !resolved)
            {
                if (prepareAge < EnterSeconds)
                {
                    curPos = DealerMotion.Path(plan.Source, preparePos, prepareAge / EnterSeconds, plan);
                    curRot = prepareRot;
                }
                else
                {
                    float aiming = Mathf.Clamp01((prepareAge - CylinderSpinSeconds) / AimSeconds);
                    curPos = DealerMotion.Path(preparePos, targetPos, aiming, plan);
                    curRot = Quaternion.Slerp(prepareRot, targetRot, Mathf.SmoothStep(0, 1, aiming));
                }
            }
            else if (presented)
            {
                curPos = targetPos;
                curRot = targetRot;
            }
            else if (returning)
            {
                returnAge += dt;
                curPos = DealerMotion.Path(returnFrom, plan.Source, returnAge / ReturnSeconds, plan);
                curRot = returnRotation;
                if (returnAge >= ReturnSeconds)
                {
                    returning = false;
                    curPos = homePos;
                    curRot = homeRot;
                }
            }
            else
            {
                float k = 1f - Mathf.Exp(-dt * 7f);
                curPos = Vector3.Lerp(curPos, targetPos, k);
                curRot = Quaternion.Slerp(curRot, targetRot, k);
            }
            float t = Time.time * 30f;
            var jitter = new Vector3(Mathf.PerlinNoise(t, 1f) - 0.5f, Mathf.PerlinNoise(2f, t) - 0.5f, 0f) * 0.035f * shake;
            var rot = curRot * Quaternion.Euler(0f, 0f, 35f * kick);
            transform.SetPositionAndRotation(curPos + jitter - (curRot * Vector3.right) * 0.12f * kick, rot);
            AnimateParts(dt);
        }

        void AnimateParts(float dt)
        {
            if (!model) return;
            if (cylinder)
            {
                if (shaking && !resolved)
                {
                    float t = Mathf.Clamp01(prepareAge / CylinderSpinSeconds);
                    float remaining = 1 - t;
                    cylinderAngle = spinStart + 1140f * (1 - remaining * remaining * remaining);
                }
                cylinder.localRotation = Quaternion.Euler(cylinderAngle, 0f, 0f);
            }

            if (hammer)
            {
                // Keep it cocked throughout the quiet beat; only a public result releases it.
                float target = shaking && !resolved ? HammerCockDegrees * axisSign : 0f;
                hammerAngle = Mathf.MoveTowards(hammerAngle, target, dt * (resolved ? 1200f : 120f));
                hammer.localRotation = Quaternion.Euler(0f, 0f, hammerAngle);
            }

            if (hand)
            {
                handAmount = Mathf.MoveTowards(handAmount, presented ? 1f : 0f, dt * (presented ? 3.2f : 4.5f));
                bool on = handAmount > 0.001f;
                if (hand.gameObject.activeSelf != on) hand.gameObject.SetActive(on);
                if (on) hand.localScale = Vector3.one;
            }
        }

        // ---------- model ----------

        void LoadModel()
        {
            var prefab = Resources.Load<GameObject>("Environment/Revolver");
            if (!prefab) return; // keep the primitive placeholder
            var frameSource = FindDeep(prefab.transform, "RevolverFrame");
            if (!frameSource) return;

            var container = new GameObject("Revolver model (Blender)").transform;
            container.SetParent(transform, false);

            var frame = Spawn(frameSource, container);
            var mesh = frame.GetComponent<MeshFilter>() ? frame.GetComponent<MeshFilter>().sharedMesh : null;
            // The barrel is the long end of the frame; FBX handedness conversion can mirror X, so detect it.
            if (mesh && mesh.bounds.center.x < 0f) axisSign = -1f;
            container.localRotation = axisSign > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);

            cylinder = Spawn(FindDeep(prefab.transform, "RevolverCylinder"), container, CylinderPivot);
            hammer = Spawn(FindDeep(prefab.transform, "RevolverHammer"), container, HammerPivot);
            hand = Spawn(FindDeep(prefab.transform, "DevilHand"), container, HandPivot);
            if (hand) hand.gameObject.SetActive(false);

            // Hide (don't delete) the primitive placeholder the scene was built with.
            foreach (Transform child in transform)
                if (child != container) child.gameObject.SetActive(false);
            model = container;
        }

        Transform Spawn(Transform source, Transform parent, Vector2 pivot = default)
        {
            if (!source) return null;
            var go = Instantiate(source.gameObject, parent, false);
            go.name = source.name;
            var t = go.transform;
            t.localPosition = new Vector3(axisSign * pivot.x, pivot.y, 0f);
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Remap(mats[i]);
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            return t;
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

        /// <summary>Rebuild URP materials from the RV_&lt;Name&gt;_&lt;hex&gt; names (same idea as CasinoProps).</summary>
        Material Remap(Material source)
        {
            string name = source ? source.name.Replace(" (Instance)", "") : "RV_Gunmetal_434c5c";
            if (materials.TryGetValue(name, out var cached)) return cached;
            ColorUtility.TryParseHtmlString("#434c5c", out var color);
            int split = name.LastIndexOf('_');
            if (split >= 0 && name.Length >= split + 7 && ColorUtility.TryParseHtmlString("#" + name.Substring(split + 1, 6), out var parsed))
                color = parsed;
            bool ink = name.Contains("_Ink_") || name.Contains("_Bore_");
            bool metal = name.Contains("Gunmetal") || name.Contains("Brass");
            var shader = Shader.Find(ink ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { name = "Revolver / " + name, color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal ? (name.Contains("Brass") ? .7f : .55f) : 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", metal ? .55f : name.Contains("Devil") ? .35f : .2f);
            materials[name] = m;
            return m;
        }

        void OnDestroy()
        {
            foreach (var m in materials.Values) if (m) Destroy(m);
        }

        void OnDisable()
        {
            presented = returning = shaking = newPresentation = false;
            handAmount = shake = kick = 0;
            if (hand) hand.gameObject.SetActive(false);
        }
    }
}
