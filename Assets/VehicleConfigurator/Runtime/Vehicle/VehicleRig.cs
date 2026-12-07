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
using System.Collections.Generic;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>One renderer material index that belongs to a material slot.</summary>
    [Serializable]
    public class MaterialTarget
    {
        public Renderer renderer;
        public int materialIndex;
    }

    /// <summary>Semantic tag of a material slot, used by tools to generate sensible default options.</summary>
    public enum SlotKind
    {
        Generic,
        Paint,
        Glass,
        Chrome,
        Rim,
        Tire,
        Light,
        Interior,
        Trim,
        Wood,
        Fabric
    }

    /// <summary>A named group of material targets that options can recolour or swap ("paint", "rims", "seats").</summary>
    [Serializable]
    public class MaterialSlot
    {
        public string id;
        public string displayName;
        public SlotKind kind;
        public List<MaterialTarget> targets = new List<MaterialTarget>();
    }

    /// <summary>A named set of objects that options can show or hide ("roof-rack", "awning", "wheels-sport").</summary>
    [Serializable]
    public class PartGroup
    {
        public string id;
        public string displayName;
        public List<GameObject> objects = new List<GameObject>();
    }

    /// <summary>A camera position described relative to the vehicle, so it works for any size of vehicle.</summary>
    [Serializable]
    public class Viewpoint
    {
        public string id;
        public string displayName;
        [Tooltip("Orbit pivot in the vehicle's local space.")]
        public Vector3 localPivot;
        [Tooltip("Horizontal angle in degrees around the vehicle. 0 = looking at the front.")]
        public float yaw;
        public float pitch = 12f;
        [Tooltip("Distance from the pivot in metres. Near zero = look around in place (interior).")]
        public float distance = 7f;
        public float fieldOfView = 35f;
        public bool interior;
    }

    /// <summary>
    /// Sits on the root of a vehicle prefab and maps the generic ids used by a <see cref="VehicleDefinition"/>
    /// to the actual renderers and objects of this model. Created automatically by the Vehicle Import Wizard.
    /// </summary>
    [DisallowMultipleComponent]
    public class VehicleRig : MonoBehaviour
    {
        public List<MaterialSlot> materialSlots = new List<MaterialSlot>();
        public List<PartGroup> partGroups = new List<PartGroup>();
        public List<Viewpoint> viewpoints = new List<Viewpoint>();

        [Header("Lights")]
        [Tooltip("Material slots that glow when vehicle lights are on (headlights, LED strips).")]
        public List<string> lightSlots = new List<string>();
        [Header("Interior (measured by the editor tools)")]
        [Tooltip("Free cabin space in vehicle space: floor to ceiling, wall to wall, cab to rear doors.")]
        public Bounds interiorBounds;
        [Tooltip("Collision-checked positions for interior lights (vehicle space).")]
        public List<Vector3> interiorLightPoints = new List<Vector3>();
        public bool HasInterior => interiorBounds.size.sqrMagnitude > 0.01f;

        [ColorUsage(false, true)] public Color lightEmission = new Color(2.2f, 2.1f, 1.9f);
        [Tooltip("Real-time lights (headlight spots, interior lights) toggled with the vehicle lights.")]
        public List<Light> lights = new List<Light>();

        [NonSerialized] private Bounds? cachedBounds;
        [NonSerialized] private AnimatedPart[] animatedParts;
        [NonSerialized] private Hotspot[] hotspots;

        public MaterialSlot GetSlot(string id)
        {
            for (int i = 0; i < materialSlots.Count; i++)
                if (materialSlots[i].id == id) return materialSlots[i];
            return null;
        }

        public PartGroup GetGroup(string id)
        {
            for (int i = 0; i < partGroups.Count; i++)
                if (partGroups[i].id == id) return partGroups[i];
            return null;
        }

        public Viewpoint GetViewpoint(string id)
        {
            for (int i = 0; i < viewpoints.Count; i++)
                if (viewpoints[i].id == id) return viewpoints[i];
            return null;
        }

        public AnimatedPart[] AnimatedParts
        {
            get
            {
                if (animatedParts == null) animatedParts = GetComponentsInChildren<AnimatedPart>(true);
                return animatedParts;
            }
        }

        public Hotspot[] Hotspots
        {
            get
            {
                if (hotspots == null) hotspots = GetComponentsInChildren<Hotspot>(true);
                return hotspots;
            }
        }

        /// <summary>World-space bounds of all visible renderers (cached; call <see cref="InvalidateBounds"/> after big changes).</summary>
        public Bounds WorldBounds
        {
            get
            {
                if (!cachedBounds.HasValue) cachedBounds = CalculateWorldBounds(transform);
                return cachedBounds.Value;
            }
        }

        public void InvalidateBounds() => cachedBounds = null;

        public static Bounds CalculateWorldBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            bool has = false;
            var b = new Bounds(root.position, Vector3.zero);
            foreach (var r in renderers)
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!has) b = new Bounds(root.position, new Vector3(2f, 1.5f, 4.5f));
            return b;
        }

        /// <summary>Bounds in the vehicle's local space (axis-aligned with the vehicle).</summary>
        public static Bounds CalculateLocalBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            bool has = false;
            var b = new Bounds(Vector3.zero, Vector3.zero);
            var corners = new Vector3[8];
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer) continue;
                var wb = r.bounds;
                GetCorners(wb, corners);
                foreach (var c in corners)
                {
                    var lp = root.InverseTransformPoint(c);
                    if (!has) { b = new Bounds(lp, Vector3.zero); has = true; }
                    else b.Encapsulate(lp);
                }
            }
            if (!has) b = new Bounds(Vector3.up * 0.75f, new Vector3(2f, 1.5f, 4.5f));
            return b;
        }

        public static void GetCorners(Bounds b, Vector3[] corners)
        {
            var mn = b.min; var mx = b.max;
            corners[0] = new Vector3(mn.x, mn.y, mn.z);
            corners[1] = new Vector3(mx.x, mn.y, mn.z);
            corners[2] = new Vector3(mn.x, mx.y, mn.z);
            corners[3] = new Vector3(mx.x, mx.y, mn.z);
            corners[4] = new Vector3(mn.x, mn.y, mx.z);
            corners[5] = new Vector3(mx.x, mn.y, mx.z);
            corners[6] = new Vector3(mn.x, mx.y, mx.z);
            corners[7] = new Vector3(mx.x, mx.y, mx.z);
        }

        /// <summary>Creates a sensible default set of viewpoints from the vehicle's size. Assumes +Z is the front.</summary>
        public void GenerateDefaultViewpoints(bool includeInterior)
        {
            var lb = CalculateLocalBounds(transform);
            float length = Mathf.Max(lb.size.z, 1f);
            float height = Mathf.Max(lb.size.y, 0.5f);
            float baseDist = Mathf.Max(length, lb.size.x * 2f) * 1.25f + 1.5f;
            var center = lb.center;
            var pivot = new Vector3(center.x, lb.min.y + height * 0.42f, center.z);

            viewpoints.Clear();
            viewpoints.Add(new Viewpoint { id = "front34", displayName = "Front", localPivot = pivot, yaw = -35f, pitch = 10f, distance = baseDist, fieldOfView = 35f });
            viewpoints.Add(new Viewpoint { id = "side", displayName = "Side", localPivot = pivot, yaw = -90f, pitch = 6f, distance = baseDist * 1.05f, fieldOfView = 35f });
            viewpoints.Add(new Viewpoint { id = "rear34", displayName = "Rear", localPivot = pivot, yaw = -150f, pitch = 10f, distance = baseDist, fieldOfView = 35f });
            viewpoints.Add(new Viewpoint { id = "front", displayName = "Face", localPivot = pivot, yaw = 0f, pitch = 4f, distance = baseDist * 0.9f, fieldOfView = 30f });
            viewpoints.Add(new Viewpoint { id = "top", displayName = "Top", localPivot = pivot, yaw = -30f, pitch = 62f, distance = baseDist * 1.1f, fieldOfView = 35f });
            viewpoints.Add(new Viewpoint { id = "wheel", displayName = "Wheel", localPivot = new Vector3(lb.min.x, lb.min.y + height * 0.2f, center.z + length * 0.3f), yaw = -70f, pitch = 4f, distance = Mathf.Max(1.6f, height * 1.1f), fieldOfView = 30f });
            if (includeInterior) AddInteriorViewpoints(lb);
        }

        /// <summary>
        /// Interior tour: the cab looking back, a mid-cabin view, the view from the rear doors looking forward,
        /// plus a view of each recognisable living area (bed, kitchen, lounge, shower) found in the part groups.
        /// </summary>
        public void AddInteriorViewpoints(Bounds lb)
        {
            float length = Mathf.Max(lb.size.z, 1f);
            float height = Mathf.Max(lb.size.y, 0.5f);
            float eyeY = lb.min.y + height * 0.62f;
            var c = lb.center;
            var cab = new Vector3(c.x, eyeY, c.z + length * 0.18f);
            var mid = new Vector3(c.x, eyeY, c.z - length * 0.02f);
            var rear = new Vector3(c.x, eyeY, c.z - length * 0.36f);
            if (HasInterior)
            {
                // Measured cabin: standing eye height (kept clear of the ceiling), seated height in the cab.
                var ib = interiorBounds;
                lb = ib;
                c = ib.center;
                length = Mathf.Max(ib.size.z, 1f);
                eyeY = Mathf.Min(ib.min.y + 1.55f, ib.max.y - 0.28f);
                cab = new Vector3(c.x, Mathf.Min(ib.min.y + 1.2f, eyeY), ib.max.z - 0.3f);
                mid = new Vector3(c.x, eyeY, c.z);
                rear = new Vector3(c.x, eyeY, ib.min.z + 0.35f);
            }

            // yaw 0 looks towards the rear (-Z), 180 towards the front.
            viewpoints.Add(new Viewpoint { id = "interior", displayName = "Cabin", localPivot = cab, yaw = 0f, pitch = 6f, distance = 0.05f, fieldOfView = 72f, interior = true });
            viewpoints.Add(new Viewpoint { id = "interior-living", displayName = "Living", localPivot = mid, yaw = -60f, pitch = 10f, distance = 0.05f, fieldOfView = 74f, interior = true });
            viewpoints.Add(new Viewpoint { id = "interior-rear", displayName = "Look forward", localPivot = rear, yaw = 180f, pitch = 4f, distance = 0.05f, fieldOfView = 72f, interior = true });

            var areas = new (string id, string name, string[] keys)[]
            {
                ("interior-bed", "Bed", new[] { "bed", "mattress" }),
                ("interior-kitchen", "Kitchen", new[] { "kitchen", "sink", "counter", "hob", "stove", "induction" }),
                ("interior-lounge", "Lounge", new[] { "bench", "lounge", "sofa", "dinette", "seat" }),
                ("interior-shower", "Shower", new[] { "shower", "wetroom", "toilet" }),
            };
            foreach (var a in areas)
            {
                Bounds? area = null;
                foreach (var g in partGroups)
                {
                    string id = (g.id ?? "").ToLowerInvariant();
                    if (id.Contains("driver") || id.Contains("cab-seat")) continue;
                    bool hit = false;
                    foreach (var k in a.keys) if (id.Contains(k)) { hit = true; break; }
                    if (!hit) continue;
                    foreach (var go in g.objects)
                    {
                        if (go == null) continue;
                        var gb = CalculateLocalBounds(go.transform, transform);
                        if (gb.size == Vector3.zero) continue;
                        if (area == null) area = gb; else { var b = area.Value; b.Encapsulate(gb); area = b; }
                    }
                }
                if (area == null) continue;
                var target = area.Value.center;
                // Stand on the opposite side of the cabin from the area, looking at it.
                var eye = new Vector3(c.x - Mathf.Sign(target.x - c.x) * lb.size.x * 0.12f, eyeY, Mathf.Clamp(target.z + (target.z < c.z ? length * 0.22f : -length * 0.22f), lb.min.z + length * 0.12f, lb.max.z - length * 0.2f));
                var d = target - eye;
                if (d.sqrMagnitude < 0.0001f) continue;
                float yaw = Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg;
                float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(-d.y / d.magnitude, -1f, 1f)) * Mathf.Rad2Deg, -35f, 35f);
                viewpoints.Add(new Viewpoint { id = a.id, displayName = a.name, localPivot = eye, yaw = yaw, pitch = pitch, distance = 0.05f, fieldOfView = 68f, interior = true });
            }
        }

        /// <summary>Upgrades rigs made before the interior tour existed (one "interior" view) to the full set.</summary>
        public void EnsureInteriorTour()
        {
            if (!viewpoints.Exists(v => v.interior) || viewpoints.Exists(v => v.id == "interior-living")) return;
            viewpoints.RemoveAll(v => v.interior);
            AddInteriorViewpoints(CalculateLocalBounds(transform));
        }

        /// <summary>Bounds of a part in the space of <paramref name="space"/>.</summary>
        public static Bounds CalculateLocalBounds(Transform part, Transform space)
        {
            bool has = false;
            var b = new Bounds();
            var corners = new Vector3[8];
            foreach (var r in part.GetComponentsInChildren<Renderer>(true))
            {
                GetCorners(r.bounds, corners);
                foreach (var w in corners)
                {
                    var p = space.InverseTransformPoint(w);
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.25f, 0.62f, 1f, 0.9f);
            foreach (var vp in viewpoints)
            {
                var p = transform.TransformPoint(vp.localPivot);
                var rot = transform.rotation * Quaternion.Euler(vp.pitch, vp.yaw + 180f, 0f);
                var cam = p - rot * Vector3.forward * vp.distance;
                Gizmos.DrawWireSphere(p, 0.05f);
                Gizmos.DrawLine(p, cam);
                Gizmos.DrawWireCube(cam, Vector3.one * 0.15f);
            }
        }
    }
}
