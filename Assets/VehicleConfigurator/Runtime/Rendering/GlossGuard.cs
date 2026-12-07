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

using System.Collections.Generic;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// Runtime limit on shininess, applied to every vehicle when it loads and to every paint or material option.
    /// Over-glossy surfaces get a soft-gloss copy, so mirror-like glare never hides a part's shape or colour.
    /// The project's material assets are never changed. Tune the limits on <see cref="ConfiguratorManager"/>.
    /// </summary>
    public static class GlossGuard
    {
        public static float BodyLimit = 0.5f;      // paint, plastics, trim
        public static float ChromeLimit = 0.62f;   // chrome, rims, mirrors: satin, not mirror
        public static float GlassLimit = 0.85f;    // glass needs some gloss to read as glass
        public static float InteriorLimit = 0.3f;  // cabin surfaces: matte / satin
        public static float CoatMaskLimit = 0.35f;
        public static float CoatSmoothLimit = 0.68f;

        private static readonly int Smooth = Shader.PropertyToID("_Smoothness");
        private static readonly int Gloss = Shader.PropertyToID("_Glossiness");
        private static readonly int Metal = Shader.PropertyToID("_Metallic");
        private static readonly int CoatMask = Shader.PropertyToID("_ClearCoatMask");
        private static readonly int CoatSmooth = Shader.PropertyToID("_ClearCoatSmoothness");
        private static readonly int Surface = Shader.PropertyToID("_Surface");

        public static bool IsGlass(Material m)
        {
            if (m == null) return false;
            string n = m.name.ToLowerInvariant();
            return (m.HasProperty(Surface) && m.GetFloat(Surface) > 0.5f) || n.Contains("glass") || n.Contains("window") || n.Contains("lens");
        }

        public static bool IsChrome(Material m)
        {
            string n = m.name.ToLowerInvariant();
            return n.Contains("chrome") || n.Contains("mirror") || n.Contains("rim") || n.Contains("alumin") || n.Contains("steel");
        }

        public static float LimitFor(Material m, bool interior)
        {
            if (IsGlass(m)) return GlassLimit;
            if (interior) return InteriorLimit;
            return IsChrome(m) ? ChromeLimit : BodyLimit;
        }

        /// <summary>Clamps a float an option is about to set (used by the material controller).</summary>
        public static float ClampOption(Material m, int property, float value)
        {
            if (property == Smooth || property == Gloss) return Mathf.Min(value, LimitFor(m, false));
            if (property == CoatMask) return Mathf.Min(value, CoatMaskLimit);
            if (property == CoatSmooth) return Mathf.Min(value, CoatSmoothLimit);
            return value;
        }

        /// <summary>Gives every over-glossy material on the vehicle a soft-gloss runtime copy.</summary>
        public static int Apply(VehicleRig rig)
        {
            if (rig == null) return 0;
            var copies = new Dictionary<(Material, bool), Material>();
            int count = 0;
            var ib = rig.interiorBounds;
            ib.Expand(0.25f);
            foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                bool interior = rig.HasInterior && ib.Contains(rig.transform.InverseTransformPoint(r.bounds.center))
                                && r.bounds.size.magnitude < rig.interiorBounds.size.magnitude * 1.2f;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !NeedsClamp(m, interior)) continue;
                    if (!copies.TryGetValue((m, interior), out var soft))
                    {
                        soft = new Material(m) { name = m.name };
                        Clamp(soft, interior);
                        copies[(m, interior)] = soft;
                        count++;
                    }
                    mats[i] = soft;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
            return count;
        }

        private static bool NeedsClamp(Material m, bool interior)
        {
            float limit = LimitFor(m, interior);
            if (m.HasProperty(Smooth) && m.GetFloat(Smooth) > limit + 0.001f) return true;
            if (m.HasProperty(Gloss) && m.GetFloat(Gloss) > limit + 0.001f) return true;
            if (m.HasProperty(CoatMask) && m.GetFloat(CoatMask) > (interior ? 0f : CoatMaskLimit) + 0.001f) return true;
            if (m.HasProperty(CoatSmooth) && m.GetFloat(CoatSmooth) > CoatSmoothLimit + 0.001f) return true;
            if (interior && !IsGlass(m) && !IsChrome(m) && m.HasProperty(Metal) && m.GetFloat(Metal) > 0.05f) return true;
            return false;
        }

        private static void Clamp(Material m, bool interior)
        {
            float limit = LimitFor(m, interior);
            if (m.HasProperty(Smooth)) m.SetFloat(Smooth, Mathf.Min(m.GetFloat(Smooth), limit));
            if (m.HasProperty(Gloss)) m.SetFloat(Gloss, Mathf.Min(m.GetFloat(Gloss), limit));
            if (m.HasProperty(CoatMask)) m.SetFloat(CoatMask, Mathf.Min(m.GetFloat(CoatMask), interior ? 0f : CoatMaskLimit));
            if (m.HasProperty(CoatSmooth)) m.SetFloat(CoatSmooth, Mathf.Min(m.GetFloat(CoatSmooth), CoatSmoothLimit));
            if (interior && !IsGlass(m) && !IsChrome(m) && m.HasProperty(Metal)) m.SetFloat(Metal, 0f);
            else if (interior && IsChrome(m) && m.HasProperty(Metal)) m.SetFloat(Metal, Mathf.Min(m.GetFloat(Metal), 0.6f));
        }
    }
}
