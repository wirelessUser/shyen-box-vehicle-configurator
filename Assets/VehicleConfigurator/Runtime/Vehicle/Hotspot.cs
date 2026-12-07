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

using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// A feature callout placed on the vehicle ("Solar roof", "Kitchen", "Adaptive LED lights").
    /// The UI draws a pulsing marker here; clicking it shows the description and moves the camera.
    /// </summary>
    public class Hotspot : MonoBehaviour
    {
        public string title = "Feature";
        [TextArea(2, 5)] public string description;
        [Tooltip("Optional: viewpoint to move to. Empty = orbit around this hotspot.")]
        public string viewpointId;
        [Tooltip("Distance used when orbiting around this hotspot.")]
        public float focusDistance = 2.2f;
        [Tooltip("Hide the marker when the camera looks at it from behind this surface direction (local +Z). 0 = always visible.")]
        [Range(0f, 1f)] public float facingCutoff = 0f;
        [Tooltip("Only show while this part group is visible (empty = always).")]
        public string requiresPartGroup;
        [Tooltip("Only show inside the vehicle (interior viewpoints) / outside.")]
        public HotspotSpace space = HotspotSpace.Exterior;

        public bool IsVisibleFrom(Vector3 cameraPosition, bool cameraInside)
        {
            if (!isActiveAndEnabled) return false;
            if (space == HotspotSpace.Interior && !cameraInside) return false;
            if (space == HotspotSpace.Exterior && cameraInside) return false;
            if (facingCutoff > 0f)
            {
                var toCam = (cameraPosition - transform.position).normalized;
                if (Vector3.Dot(toCam, transform.forward) < facingCutoff - 1f) return false;
            }
            return true;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.25f, 0.62f, 1f, 0.9f);
            Gizmos.DrawSphere(transform.position, 0.06f);
        }
    }

    public enum HotspotSpace
    {
        Any,
        Exterior,
        Interior
    }
}
