using System;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Pins a screen-space UI element to a point in the 3D room (name plates, bubbles, the table read-out,
    /// the BANG! flag). The element's parent must be a full-screen rect with a centred pivot.
    /// </summary>
    public sealed class WorldAnchor : MonoBehaviour
    {
        public Func<Vector3> Target;
        public Vector2 ScreenOffset;

        RectTransform rt, parentRt;
        CanvasGroup group;

        public static WorldAnchor Attach(RectTransform rt, Func<Vector3> target, Vector2 offset = default)
        {
            var a = rt.gameObject.AddComponent<WorldAnchor>();
            a.Target = target;
            a.ScreenOffset = offset;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            return a;
        }

        void Awake()
        {
            rt = (RectTransform)transform;
            parentRt = (RectTransform)transform.parent;
            group = GetComponent<CanvasGroup>();
            if (!group) group = gameObject.AddComponent<CanvasGroup>();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (!cam || Target == null) return;
            var sp = cam.WorldToScreenPoint(Target());
            bool visible = sp.z > 0f;
            group.alpha = visible ? 1f : 0f;
            if (!visible) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, sp, null, out var local))
                rt.anchoredPosition = local + ScreenOffset;
        }
    }
}
