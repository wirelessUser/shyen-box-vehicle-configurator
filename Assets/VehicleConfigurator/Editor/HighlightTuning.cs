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

using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>
    /// Tames over-bright, glaring reflections on materials that were already converted: caps gloss on chrome,
    /// glass, clear coat and plastics, so shiny parts show their shape and colour instead of white hot-spots.
    /// </summary>
    public static class HighlightTuning
    {
        public const string Marker = "Library/ShyenBox.highlights.v2"; // v2: soft-gloss everywhere
        public static bool IsDone => File.Exists(Marker);

        [MenuItem("SHYEN BOX/Fix Over-bright Reflections", priority = 31)]
        public static void Menu()
        {
            int n = Apply();
            EditorUtility.DisplayDialog("SHYEN BOX", $"Re-tuned {n} materials. Shiny parts no longer glare.", "OK");
        }

        public static int Apply()
        {
            int changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat") || path.Contains("TextMesh Pro")) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null || !m.shader.name.StartsWith("Universal Render Pipeline/")) continue;
                bool dirty = false;
                bool transparent = m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f;
                string n = m.name.ToLowerInvariant();
                bool glass = transparent || n.Contains("glass") || n.Contains("window");
                bool chrome = n.Contains("chrome") || n.Contains("mirror") || n.Contains("rim") || n.Contains("alumin");
                // Soft-gloss: shiny parts keep their sheen but stop throwing white glare that hides their shape.
                dirty |= Cap(m, "_Smoothness", glass ? 0.85f : chrome ? 0.7f : 0.6f);
                dirty |= Cap(m, "_ClearCoatSmoothness", 0.76f);
                dirty |= Cap(m, "_ClearCoatMask", 0.5f);
                bool coated = m.IsKeywordEnabled("_CLEARCOAT") || (m.HasProperty("_ClearCoat") && m.GetFloat("_ClearCoat") > 0.5f);
                if (coated) dirty |= Cap(m, "_Metallic", 0.4f);
                else if (!chrome) dirty |= Cap(m, "_Metallic", 0.85f);
                // Emissive showroom props / lenses that were set far too hot.
                if (m.HasProperty("_EmissionColor"))
                {
                    var e = m.GetColor("_EmissionColor");
                    if (e.maxColorComponent > 3f) { m.SetColor("_EmissionColor", e * (3f / e.maxColorComponent)); dirty = true; }
                }
                if (dirty) { EditorUtility.SetDirty(m); changed++; }
            }

            // Ambient-light options and vehicle light glow in existing definitions.
            foreach (var guid in AssetDatabase.FindAssets("t:VehicleDefinition"))
            {
                var d = AssetDatabase.LoadAssetAtPath<VehicleDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (d == null) continue;
                bool dirty = false;
                foreach (var a in d.categories.SelectMany(c => c.options).SelectMany(o => o.actions))
                    if (a.type == OptionActionType.SetEmission && a.color.maxColorComponent > 2.5f) { a.color *= 0.5f; dirty = true; }
                if (dirty) EditorUtility.SetDirty(d);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { RenderingSetup.Root }))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var rig = go != null ? go.GetComponent<VehicleRig>() : null;
                if (rig != null && rig.lightEmission.maxColorComponent > 2.5f) { rig.lightEmission *= 0.55f; EditorUtility.SetDirty(go); }
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText(Marker, "1");
            return changed;
        }

        /// <summary>Scene-side part: vehicle light glow on rigs that live in the scene.</summary>
        public static void ApplyToOpenScene()
        {
            foreach (var rig in Object.FindObjectsOfType<VehicleRig>(true))
                if (rig.lightEmission.maxColorComponent > 2.5f) { rig.lightEmission *= 0.55f; EditorUtility.SetDirty(rig); }
        }

        private static bool Cap(Material m, string prop, float max)
        {
            if (!m.HasProperty(prop) || m.GetFloat(prop) <= max) return false;
            m.SetFloat(prop, max);
            return true;
        }
    }
}
