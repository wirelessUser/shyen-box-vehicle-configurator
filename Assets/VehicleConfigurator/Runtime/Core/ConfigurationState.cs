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
using System.Text;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator
{
    [Serializable]
    public class CategorySelection
    {
        public string category;
        public List<string> options = new List<string>();
    }

    /// <summary>A complete, serialisable configuration. Used for undo/redo, saving, share links and quotes.</summary>
    [Serializable]
    public class ConfigurationState
    {
        public string vehicle;
        public List<CategorySelection> selections = new List<CategorySelection>();

        public ConfigurationState Clone()
        {
            var c = new ConfigurationState { vehicle = vehicle };
            foreach (var s in selections)
                c.selections.Add(new CategorySelection { category = s.category, options = new List<string>(s.options) });
            return c;
        }

        public List<string> Get(string category)
        {
            foreach (var s in selections)
                if (s.category == category) return s.options;
            var n = new CategorySelection { category = category };
            selections.Add(n);
            return n.options;
        }

        public bool IsSelected(string category, string option)
        {
            foreach (var s in selections)
                if (s.category == category) return s.options.Contains(option);
            return false;
        }

        public bool IsSelectedAnywhere(string option)
        {
            foreach (var s in selections)
                if (s.options.Contains(option)) return true;
            return false;
        }

        public bool ContentEquals(ConfigurationState other)
        {
            if (other == null || other.vehicle != vehicle) return false;
            return ToCanonicalString() == other.ToCanonicalString();
        }

        private string ToCanonicalString()
        {
            var parts = new List<string>();
            foreach (var s in selections)
            {
                if (s.options.Count == 0) continue;
                var opts = new List<string>(s.options);
                opts.Sort(StringComparer.Ordinal);
                parts.Add(s.category + "=" + string.Join(",", opts));
            }
            parts.Sort(StringComparer.Ordinal);
            return string.Join(";", parts);
        }

        public string ToJson(bool pretty = false) => JsonUtility.ToJson(this, pretty);

        public static ConfigurationState FromJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<ConfigurationState>(json); }
            catch (Exception e) { Debug.LogWarning("[Configurator] Could not read configuration: " + e.Message); return null; }
        }

        /// <summary>Compact URL-safe code, e.g. for "#cfg=..." share links.</summary>
        public string ToShareCode()
        {
            var bytes = Encoding.UTF8.GetBytes(vehicle + "|" + ToCanonicalString());
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static ConfigurationState FromShareCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            try
            {
                string b64 = code.Trim().Replace('-', '+').Replace('_', '/');
                switch (b64.Length % 4) { case 2: b64 += "=="; break; case 3: b64 += "="; break; }
                string text = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
                int bar = text.IndexOf('|');
                if (bar < 0) return null;
                var state = new ConfigurationState { vehicle = text.Substring(0, bar) };
                foreach (var part in text.Substring(bar + 1).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = part.IndexOf('=');
                    if (eq <= 0) continue;
                    var sel = new CategorySelection { category = part.Substring(0, eq) };
                    sel.options.AddRange(part.Substring(eq + 1).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                    state.selections.Add(sel);
                }
                return state;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Configurator] Invalid share code: " + e.Message);
                return null;
            }
        }
    }

    /// <summary>A line of the price summary.</summary>
    public struct SummaryLine
    {
        public string section;
        public string category;
        public string option;
        public float price;
    }
}
