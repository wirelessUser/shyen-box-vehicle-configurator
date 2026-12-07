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

using TMPro;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>Colours, font and sizes for the generated configurator UI. Create several to re-brand per client.</summary>
    [CreateAssetMenu(menuName = "Vehicle Configurator/UI Theme", fileName = "ConfiguratorTheme")]
    public class ConfiguratorTheme : ScriptableObject
    {
        [Header("Brand")]
        public string brandName = "SHYEN BOX";
        [Tooltip("Small line under the brand, e.g. a slogan.")]
        public string brandSubtitle = "VEHICLE STUDIO";
        [Tooltip("Optional logo image. When empty the brand name is drawn as a wordmark.")]
        public Sprite logo;
        public TMP_FontAsset font;

        [Header("Colours")]
        public Color panel = new Color(0.07f, 0.075f, 0.085f, 0.86f);
        public Color panelSolid = new Color(0.09f, 0.095f, 0.11f, 0.98f);
        public Color card = new Color(1f, 1f, 1f, 0.05f);
        public Color cardHover = new Color(1f, 1f, 1f, 0.10f);
        public Color accent = new Color(1f, 0.55f, 0.12f, 1f);   // SHYEN BOX signature amber
        public Color accentText = new Color(0.06f, 0.06f, 0.07f, 1f);
        public Color text = new Color(0.96f, 0.96f, 0.97f, 1f);
        public Color textMuted = new Color(0.66f, 0.68f, 0.72f, 1f);
        public Color divider = new Color(1f, 1f, 1f, 0.08f);
        public Color success = new Color(0.3f, 0.85f, 0.55f, 1f);
        public Color warning = new Color(1f, 0.75f, 0.3f, 1f);

        [Header("Shape")]
        [Range(0f, 32f)] public float cornerRadius = 14f;
        [Range(260f, 520f)] public float sidePanelWidth = 400f;

        public static ConfiguratorTheme CreateDefault()
        {
            var t = CreateInstance<ConfiguratorTheme>();
            t.name = "DefaultTheme";
            return t;
        }
    }
}
