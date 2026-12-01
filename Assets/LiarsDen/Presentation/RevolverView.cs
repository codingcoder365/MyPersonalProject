using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Moves the scene's "Revolver" prop: it rests on the felt, floats up to the victim's head during a pull,
    /// shakes through the spin, kicks on BANG, then slides home. The model's barrel points along local +X.
    /// </summary>
    public sealed class RevolverView : MonoBehaviour
    {
        Vector3 homePos;
        Quaternion homeRot;
        Vector3 targetPos, curPos;
        Quaternion targetRot, curRot;
        float shake, kick;
        Camera cam;

        public bool Shaking { get; set; }

        /// <summary>Where the BANG! flag pops out.</summary>
        public Vector3 Muzzle => transform.position + transform.right * 0.32f;

        void Awake()
        {
            homePos = targetPos = curPos = transform.position;
            homeRot = targetRot = curRot = transform.rotation;
        }

        public void Present(Vector3 head)
        {
            if (!cam) cam = Camera.main;
            var right = cam ? cam.transform.right : Vector3.right;
            var toCam = cam ? (cam.transform.position - head).normalized : Vector3.back;
            targetPos = head + right * 0.62f + toCam * 0.25f + Vector3.up * 0.02f;
            var dir = (head - targetPos).normalized;
            // Align local +X (the barrel) with dir, grip pointing down.
            targetRot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
        }

        public void GoHome()
        {
            targetPos = homePos;
            targetRot = homeRot;
            Shaking = false;
        }

        public void Kick() => kick = 1f;

        void Update()
        {
            float dt = Time.deltaTime;
            shake = Mathf.MoveTowards(shake, Shaking ? 1f : 0f, dt * 5f);
            kick = Mathf.MoveTowards(kick, 0f, dt * 3f);
            float k = 1f - Mathf.Exp(-dt * 7f);
            curPos = Vector3.Lerp(curPos, targetPos, k);
            curRot = Quaternion.Slerp(curRot, targetRot, k);
            float t = Time.time * 30f;
            var jitter = new Vector3(Mathf.PerlinNoise(t, 1f) - 0.5f, Mathf.PerlinNoise(2f, t) - 0.5f, 0f) * 0.035f * shake;
            var rot = curRot * Quaternion.Euler(0f, 0f, 35f * kick);
            transform.SetPositionAndRotation(curPos + jitter - (curRot * Vector3.right) * 0.12f * kick, rot);
        }
    }
}
