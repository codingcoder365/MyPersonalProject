using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// The table camera: a slow idle drift from the scene's framing, a push-in on whoever holds the revolver,
    /// and a decaying shake on BANG. (Slow-mo and hit-stop are step-5 juice.)
    /// </summary>
    public sealed class CameraDirector : MonoBehaviour
    {
        Camera cam;
        Vector3 basePos;
        Quaternion baseRot;
        float baseFov;
        bool focusing;
        Vector3 focusPoint;
        float focus, shake;
        float orbit, orbitTarget;
        public bool Interactive { get; set; }
        // The rendered actors share a frontal table pose. Only deliberate orbit changes their art view;
        // seat position, breathing drift, shake and focus translation must never turn them outward.
        public float CharacterAzimuth => -orbit * (1f - Mathf.SmoothStep(0f, 1f, focus));
        public void SetOrbitDegrees(float degrees) => orbitTarget = Mathf.Clamp(degrees, -32f, 32f);

        void Awake()
        {
            cam = GetComponent<Camera>();
            basePos = transform.position;
            baseRot = transform.rotation;
            baseFov = cam ? cam.fieldOfView : 40f;
        }

        float focusPush = 0.5f, focusZoom = 0.82f;

        /// <summary>
        /// Push in on <paramref name="point"/>. <paramref name="push"/> is how far toward it the camera travels (0–1),
        /// <paramref name="zoom"/> the field-of-view multiplier. Defaults are the original close-up.
        /// </summary>
        public void Focus(Vector3 point, float push = 0.5f, float zoom = 0.82f)
        {
            focusPoint = point;
            focusPush = push;
            focusZoom = zoom;
            focusing = true;
        }

        public void Release() => focusing = false;

        public void Shake(float amount) => shake = Mathf.Max(shake, amount);

        void LateUpdate()
        {
            float dt = Time.deltaTime, t = Time.time;
            bool overUi = EventSystem.current && EventSystem.current.IsPointerOverGameObject();
            if (Interactive && !focusing && !overUi && Mouse.current != null && Mouse.current.rightButton.isPressed)
                SetOrbitDegrees(orbitTarget + Mouse.current.delta.ReadValue().x * .075f);
            if (!Interactive || (Keyboard.current != null && Keyboard.current.homeKey.wasPressedThisFrame)) orbitTarget = 0f;
            orbit = Mathf.Lerp(orbit, orbitTarget, 1f - Mathf.Exp(-dt * 8f));
            focus = Mathf.MoveTowards(focus, focusing ? 1f : 0f, dt * 1.6f);
            float f = Mathf.SmoothStep(0f, 1f, focus);
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.2f);

            var drift = new Vector3(Mathf.Sin(t * 0.21f) * 0.08f, Mathf.Sin(t * 0.17f) * 0.04f, 0f);
            var pos = basePos + baseRot * drift;
            var rot = baseRot;
            var pivot = new Vector3(0f, .9f, .3f);
            var turn = Quaternion.Euler(0f, orbit, 0f);
            pos = pivot + turn * (pos - pivot);
            rot = turn * rot;
            if (f > 0f)
            {
                var pushPos = Vector3.Lerp(basePos, focusPoint, focusPush) + Vector3.up * 0.1f;
                pos = Vector3.Lerp(pos, pushPos, f);
                rot = Quaternion.Slerp(baseRot, Quaternion.LookRotation(focusPoint - pushPos, Vector3.up), f);
            }
            if (shake > 0f)
            {
                float s = shake * shake;
                pos += new Vector3(Mathf.PerlinNoise(t * 40f, 3f) - 0.5f, Mathf.PerlinNoise(5f, t * 40f) - 0.5f, 0f) * 0.25f * s;
                rot *= Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t * 35f, 9f) - 0.5f) * 6f * s);
            }
            transform.SetPositionAndRotation(pos, rot);
            if (cam) cam.fieldOfView = ScreenFit.VerticalFieldOfView(Mathf.Lerp(baseFov, baseFov * focusZoom, f), cam.aspect);
        }
    }
}
