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
    /// <summary>
    /// Any 3D or UI text that shows the brand (showroom titles, number plates, body decals). Re-branding the
    /// template for a new client = change the theme once; every BrandText follows.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public class BrandText : MonoBehaviour
    {
        public enum Role { BrandName, Subtitle, Monogram, ModelName, Custom }

        public ConfiguratorTheme theme;
        public Role role = Role.BrandName;
        [Tooltip("Draw the last word of the brand in the accent colour, e.g. SHYEN <amber>BOX</amber>.")]
        public bool accentLastWord = true;
        [Tooltip("Used for Role = ModelName / Custom.")]
        public string customText;
        public bool upperCase = true;

        private void OnEnable() => Refresh();
#if UNITY_EDITOR
        private void OnValidate() => Refresh();
#endif

        public void Refresh()
        {
            var t = GetComponent<TMP_Text>();
            if (t == null) return;
            string brand = theme != null && !string.IsNullOrEmpty(theme.brandName) ? theme.brandName : "SHYEN BOX";
            string s;
            switch (role)
            {
                case Role.Subtitle: s = theme != null ? theme.brandSubtitle : "VEHICLE STUDIO"; break;
                case Role.Monogram: s = Monogram(brand); break;
                case Role.ModelName:
                case Role.Custom: s = customText ?? ""; break;
                default: s = brand; break;
            }
            if (upperCase) s = s.ToUpperInvariant();
            if (accentLastWord && role == Role.BrandName && theme != null)
            {
                int i = s.LastIndexOf(' ');
                if (i > 0) s = s.Substring(0, i + 1) + "<color=#" + ColorUtility.ToHtmlStringRGB(theme.accent) + ">" + s.Substring(i + 1) + "</color>";
            }
            if (t.text != s) t.text = s;
        }

        public static string Monogram(string brand)
        {
            var parts = brand.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) return parts[0].Substring(0, 1) + parts[1].Substring(0, 1);
            return brand.Length >= 2 ? brand.Substring(0, 2) : brand;
        }
    }
}
