// ════════════════════════════════════════════════════════════════════════════════════════════
//  SHYEN BOX Vehicle Configurator — by AppFan Media
//  Copyright (C) 2026 AppFan Media
//
//  This program is free software: you can redistribute it and/or modify it under the terms of the
//  GNU General Public License version 3, with the additional terms and the Unity exception in
//  NOTICE.md (GPLv3 section 7). It is distributed WITHOUT ANY WARRANTY. See the GNU General Public
//  License (LICENSE) for details, or <https://www.gnu.org/licenses/>.
//
//  Additional terms: keep this notice and the in-app "Powered by SHYEN BOX · AppFan Media" credit,
//  mark modified versions, and do not use the SHYEN BOX or AppFan Media names for your own product.
//  Closed-source or attribution-free use needs a commercial licence from AppFan Media.
// ════════════════════════════════════════════════════════════════════════════════════════════

using System;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator
{
    public enum PartMotion
    {
        /// <summary>Swing around a hinge (doors, bonnet, tailgate).</summary>
        Hinge,
        /// <summary>Pop out, then slide (van sliding doors, sunroofs, drawers).</summary>
        Slide
    }

    /// <summary>
    /// An openable part: click it (or use the toolbar) to open/close. The hinge pivot is stored separately
    /// from the transform pivot, so parts from any model can be animated without re-exporting it.
    /// </summary>
    public class AnimatedPart : MonoBehaviour
    {
        public string id;
        public string displayName = "Door";
        public PartMotion motion = PartMotion.Hinge;

        [Header("Hinge")]
        [Tooltip("Hinge point in this object's local space.")]
        public Vector3 hingePivot;
        [Tooltip("Hinge axis in this object's local space.")]
        public Vector3 hingeAxis = Vector3.up;
        public float openAngle = 70f;

        [Header("Slide")]
        [Tooltip("Small outward movement before sliding (local space).")]
        public Vector3 popOffset;
        [Tooltip("Main slide movement (local space).")]
        public Vector3 slideOffset = new Vector3(0f, 0f, -0.8f);

        [Header("Timing")]
        [Range(0.2f, 4f)] public float duration = 1.1f;
        public bool startOpen;
        [Tooltip("Open when the user clicks this part.")]
        public bool clickable = true;
        [Tooltip("Include in the toolbar's Open all / Close all.")]
        public bool includeInOpenAll = true;

        public bool IsOpen => target > 0.5f;
        public float Progress => progress;
        public bool IsMoving => !Mathf.Approximately(progress, target);
        public event Action<AnimatedPart> Changed;

        private Vector3 closedLocalPos;
        private Quaternion closedLocalRot;
        private float progress;
        private float target;
        private bool initialised;

        private void Awake()
        {
            Initialise();
            EnsureCollider();
        }

        private void Initialise()
        {
            if (initialised) return;
            closedLocalPos = transform.localPosition;
            closedLocalRot = transform.localRotation;
            progress = target = startOpen ? 1f : 0f;
            initialised = true;
            ApplyPose(progress);
        }

        /// <summary>Adds a box collider around the part so it can be clicked (no physics cost when nothing moves into it).</summary>
        private void EnsureCollider()
        {
            if (!clickable || GetComponent<Collider>() != null) return;
            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            bool has = false;
            var b = new Bounds();
            var corners = new Vector3[8];
            foreach (var r in renderers)
            {
                VehicleRig.GetCorners(r.bounds, corners);
                foreach (var c in corners)
                {
                    var lp = transform.InverseTransformPoint(c);
                    if (!has) { b = new Bounds(lp, Vector3.zero); has = true; }
                    else b.Encapsulate(lp);
                }
            }
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = Vector3.Max(b.size, Vector3.one * 0.02f);
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            Initialise();
            float t = open ? 1f : 0f;
            if (Mathf.Approximately(t, target)) return;
            target = t;
            Changed?.Invoke(this);
        }

        public void SetOpenImmediate(bool open)
        {
            Initialise();
            target = progress = open ? 1f : 0f;
            ApplyPose(progress);
            Changed?.Invoke(this);
        }

        private void Update()
        {
            if (Mathf.Approximately(progress, target)) return;
            progress = Mathf.MoveTowards(progress, target, Time.deltaTime / Mathf.Max(0.05f, duration));
            ApplyPose(progress);
        }

        private void ApplyPose(float t)
        {
            float e = Ease(t);
            if (motion == PartMotion.Hinge)
            {
                var r = Quaternion.AngleAxis(openAngle * e, hingeAxis.sqrMagnitude > 0 ? hingeAxis.normalized : Vector3.up);
                var s = transform.localScale;
                var pivotScaled = Vector3.Scale(s, hingePivot);
                transform.localRotation = closedLocalRot * r;
                transform.localPosition = closedLocalPos + closedLocalRot * pivotScaled - closedLocalRot * (r * pivotScaled);
            }
            else
            {
                // First 25% of the motion pops the part out, the rest slides it.
                float pop = Mathf.Clamp01(e / 0.25f);
                float slide = Mathf.Clamp01((e - 0.2f) / 0.8f);
                var s = transform.localScale;
                var offset = Vector3.Scale(s, popOffset * pop + slideOffset * slide);
                transform.localRotation = closedLocalRot;
                transform.localPosition = closedLocalPos + closedLocalRot * offset;
            }
        }

        private static float Ease(float t) => t * t * (3f - 2f * t); // smoothstep: soft start and stop like a damped hinge

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 1f);
            var p = transform.TransformPoint(hingePivot);
            if (motion == PartMotion.Hinge)
            {
                var axis = transform.TransformDirection(hingeAxis.normalized);
                Gizmos.DrawLine(p - axis * 0.6f, p + axis * 0.6f);
                Gizmos.DrawSphere(p, 0.04f);
            }
            else
            {
                var start = transform.position;
                var mid = start + transform.TransformVector(popOffset);
                var end = mid + transform.TransformVector(slideOffset);
                Gizmos.DrawLine(start, mid);
                Gizmos.DrawLine(mid, end);
                Gizmos.DrawSphere(end, 0.04f);
            }
        }
#endif
    }
}
