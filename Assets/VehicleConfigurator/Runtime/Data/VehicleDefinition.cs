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
    /// <summary>How many options of a category can be active at once.</summary>
    public enum SelectionMode
    {
        /// <summary>Exactly one option (or none if <see cref="OptionCategory.allowNone"/>).</summary>
        Single,
        /// <summary>Any number of options (packs, accessories, equipment).</summary>
        Multiple
    }

    /// <summary>What an option does to the vehicle when it is selected.</summary>
    public enum OptionActionType
    {
        /// <summary>Car-paint style colour + finish on a material slot.</summary>
        SetPaint,
        /// <summary>Replace a material slot with another material asset.</summary>
        SetMaterial,
        /// <summary>Set a colour property (default _BaseColor) on a material slot.</summary>
        SetColor,
        /// <summary>Set a float property (e.g. _Smoothness) on a material slot.</summary>
        SetFloat,
        /// <summary>Set a texture property (default _BaseMap) on a material slot.</summary>
        SetTexture,
        /// <summary>Set the emission colour of a material slot (lights, LED strips).</summary>
        SetEmission,
        /// <summary>Show the objects of a part group.</summary>
        ShowParts,
        /// <summary>Hide the objects of a part group.</summary>
        HideParts
    }

    /// <summary>Paint finish presets. Custom uses the explicit values in <see cref="PaintSpec"/>.</summary>
    public enum PaintFinish
    {
        Solid,
        Metallic,
        Pearl,
        Matte,
        Satin,
        Chrome,
        Custom
    }

    [Serializable]
    public class PaintSpec
    {
        public Color color = Color.white;
        public PaintFinish finish = PaintFinish.Metallic;

        [Header("Custom finish (used when finish = Custom)")]
        [Range(0f, 1f)] public float metallic = 0.6f;
        [Range(0f, 1f)] public float smoothness = 0.6f;
        [Range(0f, 1f)] public float clearCoat = 1f;
        [Range(0f, 1f)] public float clearCoatSmoothness = 0.95f;

        /// <summary>Resolves the finish to physical material values.</summary>
        public void Resolve(out float outMetallic, out float outSmoothness, out float outCoat, out float outCoatSmoothness)
        {
            switch (finish)
            {
                // Soft-gloss values: paint reads as glossy but never mirror-like (no white glare patches).
                case PaintFinish.Solid: outMetallic = 0.0f; outSmoothness = 0.48f; outCoat = 0.45f; outCoatSmoothness = 0.74f; return;
                case PaintFinish.Metallic: outMetallic = 0.4f; outSmoothness = 0.5f; outCoat = 0.45f; outCoatSmoothness = 0.74f; return;
                case PaintFinish.Pearl: outMetallic = 0.35f; outSmoothness = 0.54f; outCoat = 0.5f; outCoatSmoothness = 0.76f; return;
                case PaintFinish.Matte: outMetallic = 0.2f; outSmoothness = 0.2f; outCoat = 0f; outCoatSmoothness = 0f; return;
                case PaintFinish.Satin: outMetallic = 0.3f; outSmoothness = 0.36f; outCoat = 0.2f; outCoatSmoothness = 0.5f; return;
                case PaintFinish.Chrome: outMetallic = 0.95f; outSmoothness = 0.7f; outCoat = 0f; outCoatSmoothness = 0f; return;
                default:
                    outMetallic = metallic;
                    outSmoothness = Mathf.Min(smoothness, 0.62f);
                    outCoat = Mathf.Min(clearCoat, 0.5f);
                    outCoatSmoothness = Mathf.Min(clearCoatSmoothness, 0.78f);
                    return;
            }
        }
    }

    [Serializable]
    public class OptionAction
    {
        public OptionActionType type = OptionActionType.SetPaint;

        [Tooltip("Material slot id (for material actions) or part group id (for Show/Hide) defined on the VehicleRig.")]
        public string target;

        [Tooltip("Shader property for SetColor / SetFloat / SetTexture. Leave empty for the default (_BaseColor, _Smoothness, _BaseMap).")]
        public string property;

        public PaintSpec paint = new PaintSpec();
        public Material material;
        [ColorUsage(true, true)] public Color color = Color.white;
        public float value;
        public Texture texture;
    }

    [Serializable]
    public class ConfigOption
    {
        [Tooltip("Stable id used in saved configurations and share links. Do not change after publishing.")]
        public string id;
        public string displayName;
        [TextArea(2, 4)] public string description;
        public float price;

        [Header("Presentation")]
        public Color swatch = Color.gray;
        [Tooltip("Optional second colour for two-tone swatches.")]
        public Color swatchSecondary = new Color(0, 0, 0, 0);
        public Sprite thumbnail;
        [Tooltip("Optional badge shown on the card, e.g. NEW or POPULAR.")]
        public string badge;

        [Header("Behaviour")]
        public List<OptionAction> actions = new List<OptionAction>();

        [Tooltip("Option ids that are automatically selected together with this one.")]
        public List<string> requires = new List<string>();

        [Tooltip("Option ids that are automatically removed when this one is selected.")]
        public List<string> excludes = new List<string>();

        [Tooltip("Hidden options are applied by rules but not shown in the UI.")]
        public bool hidden;
    }

    [Serializable]
    public class OptionCategory
    {
        public string id;
        public string displayName;
        [Tooltip("Group shown as a heading in the UI, e.g. Exterior, Interior, Equipment.")]
        public string section = "Exterior";
        public Sprite icon;
        public SelectionMode selection = SelectionMode.Single;
        [Tooltip("Single-select categories only: allow the user to clear the selection.")]
        public bool allowNone;
        [Tooltip("Camera viewpoint id to move to when the user opens this category. Empty = stay.")]
        public string focusViewpoint;
        [Tooltip("Option ids selected when the configurator starts or is reset.")]
        public List<string> defaultOptions = new List<string>();
        public List<ConfigOption> options = new List<ConfigOption>();
    }

    /// <summary>
    /// Data asset that describes one configurable vehicle: its option categories, prices and rules.
    /// It references material slots and part groups by id, so the same definition style works for any
    /// van, car or truck whose prefab carries a <see cref="VehicleRig"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Vehicle Configurator/Vehicle Definition", fileName = "VehicleDefinition")]
    public class VehicleDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string vehicleId = "vehicle";
        public string displayName = "My Vehicle";
        public string manufacturer = "SHYEN BOX";
        public string tagline = "Built around the way you live";

        [Header("Model")]
        [Tooltip("Prefab with a VehicleRig. If empty the configurator uses a VehicleRig already in the scene.")]
        public VehicleRig prefab;
        public string defaultViewpoint = "front34";

        [Header("Pricing")]
        public float basePrice = 50000f;
        public string currencySymbol = "$";
        [Tooltip("Text shown for options that cost nothing.")]
        public string includedLabel = "Included";

        [Header("Finance (monthly estimate shown next to the price; 0 months = hidden)")]
        public int financeMonths = 60;
        [Range(0f, 30f)] public float financeApr = 4.9f;
        [Range(0f, 90f)] public float financeDepositPercent = 10f;

        /// <summary>Monthly payment for the given total (standard annuity formula, deposit paid up front).</summary>
        public float MonthlyPayment(float total)
        {
            if (financeMonths <= 0 || total <= 0f) return 0f;
            float principal = total * (1f - financeDepositPercent / 100f);
            float r = financeApr / 100f / 12f;
            if (r <= 0f) return principal / financeMonths;
            return principal * r / (1f - Mathf.Pow(1f + r, -financeMonths));
        }

        [Header("Options")]
        public List<OptionCategory> categories = new List<OptionCategory>();

        public OptionCategory GetCategory(string categoryId)
        {
            for (int i = 0; i < categories.Count; i++)
                if (categories[i].id == categoryId) return categories[i];
            return null;
        }

        public bool TryFindOption(string optionId, out OptionCategory category, out ConfigOption option)
        {
            for (int c = 0; c < categories.Count; c++)
            {
                var cat = categories[c];
                for (int o = 0; o < cat.options.Count; o++)
                {
                    if (cat.options[o].id == optionId)
                    {
                        category = cat;
                        option = cat.options[o];
                        return true;
                    }
                }
            }
            category = null;
            option = null;
            return false;
        }

        public string FormatPrice(float amount, bool signed = false)
        {
            if (signed && Mathf.Approximately(amount, 0f)) return includedLabel;
            string sign = signed && amount > 0 ? "+" : (amount < 0 ? "-" : "");
            return sign + currencySymbol + Mathf.Abs(amount).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            // Give options without an id a stable one so share links never break silently.
            var seen = new HashSet<string>();
            foreach (var cat in categories)
            {
                if (string.IsNullOrEmpty(cat.id)) cat.id = Slug.Make(cat.displayName);
                foreach (var opt in cat.options)
                {
                    if (string.IsNullOrEmpty(opt.id)) opt.id = Slug.Make(cat.id + "-" + opt.displayName);
                    if (!seen.Add(opt.id))
                        Debug.LogWarning($"[Configurator] Duplicate option id '{opt.id}' in {name}. Option ids must be unique.", this);
                }
            }
        }
#endif
    }

    /// <summary>Turns display names into stable lowercase ids.</summary>
    public static class Slug
    {
        public static string Make(string text)
        {
            if (string.IsNullOrEmpty(text)) return "item";
            var sb = new System.Text.StringBuilder(text.Length);
            bool dash = false;
            foreach (char ch in text.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch)) { sb.Append(ch); dash = false; }
                else if (!dash && sb.Length > 0) { sb.Append('-'); dash = true; }
            }
            string s = sb.ToString().Trim('-');
            return s.Length == 0 ? "item" : s;
        }

        /// <summary>Removes Blender/glTF duplicate suffixes like ".001" or " (2)".</summary>
        public static string BaseName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            string n = System.Text.RegularExpressions.Regex.Replace(name, @"(\.\d+|\s*\(\d+\)|_\d{3,})$", "");
            return n.Trim();
        }

        public static string Pretty(string name)
        {
            string n = BaseName(name).Replace('_', ' ').Replace('-', ' ').Trim();
            if (n.Length == 0) return name;
            var words = n.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
                words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words);
        }
    }
}
