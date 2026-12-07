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

using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>Creates the SHYEN BOX UI font (Quicksand Bold SDF) once, falling back to TMP's default font.</summary>
    public static class BrandFont
    {
        private const string FontPath = RenderingSetup.SettingsFolder + "/SHYENBOX_Font SDF.asset";

        public static TMP_FontAsset GetOrCreate()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (existing != null) return existing;

            var source = AssetDatabase.FindAssets("Quicksand_Bold t:Font")
                .Select(g => AssetDatabase.GUIDToAssetPath(g))
                .Where(p => !p.Contains("Oblique"))
                .Select(p => AssetDatabase.LoadAssetAtPath<Font>(p))
                .FirstOrDefault(f => f != null);
            if (source == null) return TMP_Settings.defaultFontAsset;

            // Dynamic atlas: only glyphs actually shown get rasterised, which keeps the download tiny.
            var asset = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (asset == null) return TMP_Settings.defaultFontAsset;
            asset.name = "SHYENBOX_Font SDF";
            AssetDatabase.CreateAsset(asset, FontPath);
            foreach (var tex in asset.atlasTextures) { tex.name = asset.name + " Atlas"; AssetDatabase.AddObjectToAsset(tex, asset); }
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            // Keep the default font as a fallback for symbols Quicksand lacks.
            if (TMP_Settings.defaultFontAsset != null)
                asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }
    }
}
