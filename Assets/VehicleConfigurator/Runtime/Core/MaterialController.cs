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
    /// <summary>What a configuration wants a material slot to look like.</summary>
    public class SlotRequest
    {
        public Material swap;
        public readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();
        public readonly Dictionary<string, float> floats = new Dictionary<string, float>();
        public readonly Dictionary<string, Texture> textures = new Dictionary<string, Texture>();
        public bool clearCoat;
        public bool emission;
    }

    /// <summary>
    /// Owns the runtime material instances of a vehicle. Every slot gets one instance per source material
    /// (so renderers that shared a material keep sharing one and the SRP Batcher stays effective), and
    /// colour / float changes are animated for a smooth, premium feel.
    /// </summary>
    public class MaterialController
    {
        private class TargetRuntime
        {
            public Renderer renderer;
            public int index;
            public Material original;
        }

        private class SlotRuntime
        {
            public MaterialSlot slot;
            public readonly List<TargetRuntime> targets = new List<TargetRuntime>();
            public readonly Dictionary<Material, Material> instances = new Dictionary<Material, Material>();
            public readonly HashSet<string> touchedColors = new HashSet<string>();
            public readonly HashSet<string> touchedFloats = new HashSet<string>();
            public readonly HashSet<string> touchedTextures = new HashSet<string>();
        }

        private struct Tween
        {
            public Material material;
            public int property;
            public bool isColor;
            public Color fromColor, toColor;
            public float fromFloat, toFloat;
        }

        private static readonly int ClearCoatId = Shader.PropertyToID("_ClearCoat");
        private static readonly Color Black = new Color(0, 0, 0, 1);

        private readonly Dictionary<string, SlotRuntime> slots = new Dictionary<string, SlotRuntime>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Tween> tweens = new List<Tween>();
        private float tweenTime;
        private float tweenDuration;

        public bool IsAnimating => tweens.Count > 0;

        public void Initialise(VehicleRig rig)
        {
            Dispose();
            if (rig == null) return;
            foreach (var slot in rig.materialSlots)
            {
                if (slot == null || string.IsNullOrEmpty(slot.id)) continue;
                if (!slots.TryGetValue(slot.id, out var rt))
                {
                    rt = new SlotRuntime { slot = slot };
                    slots.Add(slot.id, rt);
                }
                foreach (var t in slot.targets)
                {
                    if (t == null || t.renderer == null) continue;
                    var mats = t.renderer.sharedMaterials;
                    if (t.materialIndex < 0 || t.materialIndex >= mats.Length || mats[t.materialIndex] == null) continue;
                    rt.targets.Add(new TargetRuntime { renderer = t.renderer, index = t.materialIndex, original = mats[t.materialIndex] });
                }
            }
        }

        public bool HasSlot(string id) => slots.ContainsKey(id);

        /// <summary>Applies the requested look to every slot. Slots without a request return to their original look.</summary>
        public void Apply(Dictionary<string, SlotRequest> requests, float duration)
        {
            tweens.Clear();
            tweenTime = 0f;
            tweenDuration = Mathf.Max(0f, duration);

            foreach (var kv in slots)
            {
                var rt = kv.Value;
                requests.TryGetValue(kv.Key, out var req);
                ApplySlot(rt, req);
            }

            if (tweenDuration <= 0f) FinishTweens();
        }

        private void ApplySlot(SlotRuntime rt, SlotRequest req)
        {
            var used = new HashSet<Material>();
            // Group renderer edits so each renderer's material array is assigned once.
            var edits = new Dictionary<Renderer, Material[]>();

            foreach (var t in rt.targets)
            {
                if (t.renderer == null) continue;
                var baseMat = req != null && req.swap != null ? req.swap : t.original;
                var inst = GetInstance(rt, baseMat);
                used.Add(inst);
                if (!edits.TryGetValue(t.renderer, out var arr))
                {
                    arr = t.renderer.sharedMaterials;
                    edits.Add(t.renderer, arr);
                }
                if (t.index < arr.Length) arr[t.index] = inst;
            }
            foreach (var e in edits) e.Key.sharedMaterials = e.Value;

            if (req != null)
            {
                foreach (var k in req.colors.Keys) rt.touchedColors.Add(k);
                foreach (var k in req.floats.Keys) rt.touchedFloats.Add(k);
                foreach (var k in req.textures.Keys) rt.touchedTextures.Add(k);
            }

            foreach (var kv in rt.instances)
            {
                var baseMat = kv.Key;
                var inst = kv.Value;
                if (!used.Contains(inst)) continue;

                foreach (var prop in rt.touchedTextures)
                {
                    var p = ResolveProperty(inst, prop);
                    if (p == null) continue;
                    Texture tex = req != null && req.textures.TryGetValue(prop, out var tx) ? tx : (baseMat.HasProperty(p) ? baseMat.GetTexture(p) : null);
                    inst.SetTexture(p, tex);
                }

                foreach (var prop in rt.touchedColors)
                {
                    var p = ResolveProperty(inst, prop);
                    if (p == null) continue;
                    Color target = req != null && req.colors.TryGetValue(prop, out var c) ? c : (baseMat.HasProperty(p) ? baseMat.GetColor(p) : Black);
                    AddColorTween(inst, Shader.PropertyToID(p), inst.GetColor(p), target);
                }

                foreach (var prop in rt.touchedFloats)
                {
                    var p = ResolveProperty(inst, prop);
                    if (p == null) continue;
                    float target = req != null && req.floats.TryGetValue(prop, out var f) ? f : (baseMat.HasProperty(p) ? baseMat.GetFloat(p) : 0f);
                    AddFloatTween(inst, Shader.PropertyToID(p), inst.GetFloat(p), target);
                }

                // Clear coat (URP Complex Lit). Falls back gracefully on shaders without it.
                if (inst.HasProperty(ClearCoatId))
                {
                    // Never switch the keyword off when the source material had it: a matte finish sets
                    // the coat mask to 0 instead, so no extra (possibly stripped) shader variant is needed.
                    bool baseCoat = baseMat.HasProperty(ClearCoatId) && baseMat.GetFloat(ClearCoatId) > 0.5f;
                    bool on = baseCoat || (req != null && req.clearCoat);
                    inst.SetFloat(ClearCoatId, on ? 1f : 0f);
                    SetKeyword(inst, "_CLEARCOAT", on && !inst.IsKeywordEnabled("_CLEARCOATMAP"));
                }

                if (rt.touchedColors.Contains("_EmissionColor"))
                {
                    bool emissive = (req != null && req.emission) || baseMat.IsKeywordEnabled("_EMISSION");
                    SetKeyword(inst, "_EMISSION", emissive);
                    inst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
            }
        }

        private Material GetInstance(SlotRuntime rt, Material baseMat)
        {
            if (rt.instances.TryGetValue(baseMat, out var inst) && inst != null) return inst;
            inst = new Material(baseMat) { name = baseMat.name + " (Config)" };
            rt.instances[baseMat] = inst;
            ownedMaterials.Add(inst);
            return inst;
        }

        /// <summary>Maps URP property names to their Built-in equivalents if the shader uses those.</summary>
        private static string ResolveProperty(Material m, string prop)
        {
            if (m.HasProperty(prop)) return prop;
            switch (prop)
            {
                case "_BaseColor": return m.HasProperty("_Color") ? "_Color" : null;
                case "_BaseMap": return m.HasProperty("_MainTex") ? "_MainTex" : null;
                case "_Smoothness": return m.HasProperty("_Glossiness") ? "_Glossiness" : null;
                default: return null;
            }
        }

        private static void SetKeyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
        }

        private void AddColorTween(Material m, int id, Color from, Color to)
        {
            if (from == to) return;
            tweens.Add(new Tween { material = m, property = id, isColor = true, fromColor = from, toColor = to });
        }

        private void AddFloatTween(Material m, int id, float from, float to)
        {
            to = GlossGuard.ClampOption(m, id, to);
            if (Mathf.Approximately(from, to)) return;
            tweens.Add(new Tween { material = m, property = id, isColor = false, fromFloat = from, toFloat = to });
        }

        public void Tick(float deltaTime)
        {
            if (tweens.Count == 0) return;
            tweenTime += deltaTime;
            float t = tweenDuration <= 0f ? 1f : Mathf.Clamp01(tweenTime / tweenDuration);
            float e = 1f - Mathf.Pow(1f - t, 3f); // ease-out cubic
            for (int i = 0; i < tweens.Count; i++)
            {
                var tw = tweens[i];
                if (tw.material == null) continue;
                if (tw.isColor) tw.material.SetColor(tw.property, Color.LerpUnclamped(tw.fromColor, tw.toColor, e));
                else tw.material.SetFloat(tw.property, Mathf.LerpUnclamped(tw.fromFloat, tw.toFloat, e));
            }
            if (t >= 1f) tweens.Clear();
        }

        private void FinishTweens()
        {
            tweenTime = tweenDuration = 0f;
            Tick(1f);
        }

        public void Dispose()
        {
            // Put the original materials back so the prefab / scene is untouched after play.
            foreach (var rt in slots.Values)
            {
                foreach (var t in rt.targets)
                {
                    if (t.renderer == null) continue;
                    var arr = t.renderer.sharedMaterials;
                    if (t.index < arr.Length) { arr[t.index] = t.original; t.renderer.sharedMaterials = arr; }
                }
            }
            foreach (var m in ownedMaterials)
                if (m != null) Object.Destroy(m);
            ownedMaterials.Clear();
            slots.Clear();
            tweens.Clear();
        }
    }
}
