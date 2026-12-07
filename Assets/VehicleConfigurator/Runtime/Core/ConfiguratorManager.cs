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
    public enum NoticeKind { Info, Success, Warning }

    /// <summary>
    /// The heart of the configurator: holds the current configuration, enforces option rules
    /// (requires / excludes), computes the price, applies the look to the vehicle, and provides
    /// undo/redo, save/load, share codes and model switching. UI and web page talk only to this class.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ConfiguratorManager : MonoBehaviour
    {
        [Serializable]
        public class VehicleEntry
        {
            public VehicleDefinition definition;
            [Tooltip("Used when the definition has no prefab: a vehicle already placed in the scene.")]
            public VehicleRig sceneRig;
        }

        public static ConfiguratorManager Instance { get; private set; }

        [Header("Vehicles")]
        public List<VehicleEntry> vehicles = new List<VehicleEntry>();

        [Header("Shine limits (0 = matte, 1 = mirror)")]
        [Range(0.1f, 1f)] public float shineLimitBody = 0.5f;
        [Range(0.1f, 1f)] public float shineLimitChrome = 0.62f;
        [Range(0.05f, 1f)] public float shineLimitInterior = 0.3f;
        public int startVehicle;
        [Tooltip("Where prefab vehicles are spawned.")]
        public Transform vehicleSpawnPoint;

        [Header("Systems")]
        public OrbitCameraController cameraController;
        public EnvironmentManager environment;

        [Header("Behaviour")]
        [Range(0f, 2f)] public float materialTransition = 0.55f;
        public bool rememberLastConfiguration = true;
        [Tooltip("WebGL: read #cfg=... from the page URL on start, and keep it updated.")]
        public bool syncShareLinkWithUrl = true;
        public int maxUndo = 64;

        public VehicleDefinition Definition { get; private set; }
        public VehicleRig Rig { get; private set; }
        public int VehicleIndex { get; private set; } = -1;
        public bool LightsOn { get; private set; }
        public float TotalPrice { get; private set; }
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;
        public bool IsTransitioning => materials.IsAnimating;

        /// <summary>Raised after a vehicle has been loaded and fully configured.</summary>
        public event Action VehicleChanged;
        /// <summary>Raised whenever the configuration (and thus price) changes.</summary>
        public event Action ConfigurationChanged;
        /// <summary>Messages for the user, e.g. "Added Roof rack (required by Solar panel)".</summary>
        public event Action<string, NoticeKind> Notice;
        /// <summary>Raised when the user asks for a quote. Payload is the configuration JSON incl. prices.</summary>
        public event Action<string> QuoteRequested;

        private ConfigurationState state = new ConfigurationState();
        private readonly List<ConfigurationState> undo = new List<ConfigurationState>();
        private readonly List<ConfigurationState> redo = new List<ConfigurationState>();
        private readonly MaterialController materials = new MaterialController();
        private readonly Dictionary<GameObject, bool> defaultVisibility = new Dictionary<GameObject, bool>();
        private VehicleRig spawnedRig;

        private string PrefsKey => "shyenbox.config." + (Definition != null ? Definition.vehicleId : "none");

        private void Awake()
        {
            ShyenBoxAttribution.Ensure();
            GlossGuard.BodyLimit = shineLimitBody;
            GlossGuard.ChromeLimit = shineLimitChrome;
            GlossGuard.InteriorLimit = shineLimitInterior;
            if (GetComponent<InteriorLighting>() == null) gameObject.AddComponent<InteriorLighting>();
            if (GetComponent<ConfiguratorAudio>() == null) gameObject.AddComponent<ConfiguratorAudio>();
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Configurator] More than one ConfiguratorManager in the scene. Destroying the extra one.");
                Destroy(this);
                return;
            }
            Instance = this;
            if (cameraController == null) cameraController = FindObjectOfType<OrbitCameraController>();
            if (environment == null) environment = FindObjectOfType<EnvironmentManager>();
        }

        private void Start()
        {
            if (vehicles.Count == 0)
            {
                var rig = FindObjectOfType<VehicleRig>();
                Debug.LogWarning("[Configurator] No vehicles assigned to the ConfiguratorManager. Use Tools > Vehicle Configurator to build the scene.");
                if (rig == null) return;
            }

            ConfigurationState fromUrl = null;
            if (syncShareLinkWithUrl)
            {
                string hash = WebBridge.GetUrlHash();
                const string key = "cfg=";
                int i = hash.IndexOf(key, StringComparison.Ordinal);
                if (i >= 0) fromUrl = ConfigurationState.FromShareCode(hash.Substring(i + key.Length));
            }

            int index = Mathf.Clamp(startVehicle, 0, Mathf.Max(0, vehicles.Count - 1));
            if (fromUrl != null)
            {
                for (int v = 0; v < vehicles.Count; v++)
                    if (vehicles[v].definition != null && vehicles[v].definition.vehicleId == fromUrl.vehicle) index = v;
            }
            LoadVehicle(index, fromUrl);
        }

        private void OnDestroy()
        {
            materials.Dispose();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            materials.Tick(Time.deltaTime);
        }

        // ------------------------------------------------------------------ Vehicles

        public void LoadVehicle(int index, ConfigurationState initial = null)
        {
            if (index < 0 || index >= vehicles.Count) return;
            var entry = vehicles[index];
            if (entry.definition == null)
            {
                Debug.LogError($"[Configurator] Vehicle entry {index} has no definition.");
                return;
            }

            materials.Dispose();
            if (spawnedRig != null) { Destroy(spawnedRig.gameObject); spawnedRig = null; }
            foreach (var e in vehicles)
                if (e.sceneRig != null) e.sceneRig.gameObject.SetActive(false);

            VehicleRig rig;
            if (entry.definition.prefab != null)
            {
                var parent = vehicleSpawnPoint != null ? vehicleSpawnPoint : transform;
                rig = Instantiate(entry.definition.prefab, parent.position, parent.rotation, parent);
                spawnedRig = rig;
            }
            else
            {
                rig = entry.sceneRig;
                if (rig == null)
                {
                    Debug.LogError($"[Configurator] '{entry.definition.displayName}' has no prefab and no scene rig.");
                    return;
                }
                rig.gameObject.SetActive(true);
            }

            VehicleIndex = index;
            Definition = entry.definition;
            Rig = rig;
            rig.InvalidateBounds();
            rig.EnsureInteriorTour();
            GlossGuard.Apply(rig); // soft-gloss: no mirror glare on paint, chrome or interior surfaces
            materials.Initialise(rig);
            CaptureDefaultVisibility();
            undo.Clear();
            redo.Clear();

            var start = initial;
            if (start == null && rememberLastConfiguration && PlayerPrefs.HasKey(PrefsKey))
                start = ConfigurationState.FromJson(PlayerPrefs.GetString(PrefsKey));
            if (start == null || start.vehicle != Definition.vehicleId) start = CreateDefaultState();

            start = Sanitise(start);
            ResolveRules(start, null, null);
            state = start;
            ApplyToVehicle(0f);

            if (cameraController != null)
            {
                cameraController.SetVehicle(rig);
                var vp = rig.GetViewpoint(Definition.defaultViewpoint) ?? (rig.viewpoints.Count > 0 ? rig.viewpoints[0] : null);
                if (vp != null) cameraController.GoTo(vp, true);
            }
            if (environment != null) SetLights(environment.Current != null && environment.Current.vehicleLightsOn);

            Debug.Log($"[Configurator] Loaded '{Definition.displayName}' with {Definition.categories.Count} categories, {rig.materialSlots.Count} material slots, {rig.AnimatedParts.Length} openable parts. Price {Definition.FormatPrice(TotalPrice)}.");
            VehicleChanged?.Invoke();
            ConfigurationChanged?.Invoke();
        }

        private void CaptureDefaultVisibility()
        {
            defaultVisibility.Clear();
            if (Rig == null) return;
            foreach (var g in Rig.partGroups)
                foreach (var go in g.objects)
                    if (go != null && !defaultVisibility.ContainsKey(go)) defaultVisibility.Add(go, go.activeSelf);
        }

        // ------------------------------------------------------------------ Selection

        public bool IsSelected(string categoryId, string optionId) => state.IsSelected(categoryId, optionId);

        public IReadOnlyList<string> GetSelection(string categoryId) => state.Get(categoryId);

        /// <summary>Selects (or toggles, for multi-select) an option and applies all rules.</summary>
        public void Select(string categoryId, string optionId)
        {
            if (Definition == null) return;
            var category = Definition.GetCategory(categoryId);
            if (category == null) return;
            var option = category.options.Find(o => o.id == optionId);
            if (option == null) return;

            var next = state.Clone();
            var list = next.Get(categoryId);
            bool selecting;
            if (category.selection == SelectionMode.Single)
            {
                if (list.Contains(optionId))
                {
                    if (!category.allowNone) return;
                    list.Clear();
                    selecting = false;
                }
                else
                {
                    list.Clear();
                    list.Add(optionId);
                    selecting = true;
                }
            }
            else
            {
                selecting = !list.Remove(optionId);
                if (selecting) list.Add(optionId);
            }

            var messages = new List<string>();
            ResolveRules(next, selecting ? optionId : null, messages);
            Commit(next, true);
            foreach (var m in messages) Notice?.Invoke(m, NoticeKind.Info);
        }

        /// <summary>
        /// Makes a configuration valid: adds requirements of the option the user just picked, removes
        /// options that conflict with it, drops options whose requirements are gone, and fills
        /// mandatory single-choice categories.
        /// </summary>
        private void ResolveRules(ConfigurationState s, string changed, List<string> messages)
        {
            var protectedIds = new HashSet<string>();
            if (!string.IsNullOrEmpty(changed)) CollectRequirements(changed, protectedIds, 0);

            for (int pass = 0; pass < 12; pass++)
            {
                bool dirty = false;

                // 1. Requirements of the user's choice are added.
                foreach (var id in protectedIds)
                {
                    if (s.IsSelectedAnywhere(id)) continue;
                    if (!Definition.TryFindOption(id, out var cat, out var opt)) continue;
                    var list = s.Get(cat.id);
                    if (cat.selection == SelectionMode.Single) list.Clear();
                    list.Add(id);
                    dirty = true;
                    if (id != changed) messages?.Add($"Added {opt.displayName} (required).");
                }

                // 2. Conflicts and broken requirements remove the other option.
                foreach (var sel in s.selections)
                {
                    for (int i = sel.options.Count - 1; i >= 0; i--)
                    {
                        var id = sel.options[i];
                        if (protectedIds.Contains(id)) continue;
                        if (!Definition.TryFindOption(id, out _, out var opt)) { sel.options.RemoveAt(i); dirty = true; continue; }

                        string reason = null;
                        foreach (var ex in opt.excludes)
                            if (s.IsSelectedAnywhere(ex)) { reason = ex; break; }
                        if (reason == null)
                        {
                            foreach (var p in protectedIds)
                            {
                                if (Definition.TryFindOption(p, out _, out var po) && po.excludes.Contains(id)) { reason = p; break; }
                            }
                        }
                        bool missingRequirement = false;
                        if (reason == null)
                        {
                            foreach (var req in opt.requires)
                                if (!s.IsSelectedAnywhere(req)) { reason = req; missingRequirement = true; break; }
                        }
                        if (reason != null)
                        {
                            sel.options.RemoveAt(i);
                            dirty = true;
                            Definition.TryFindOption(reason, out _, out var ro);
                            string other = ro != null ? ro.displayName : reason;
                            messages?.Add(missingRequirement
                                ? $"Removed {opt.displayName} — it needs {other}."
                                : $"Removed {opt.displayName} — not compatible with {other}.");
                        }
                    }
                }

                // 3. Mandatory single-choice categories always have a value.
                foreach (var cat in Definition.categories)
                {
                    if (cat.selection != SelectionMode.Single || cat.allowNone || cat.options.Count == 0) continue;
                    var list = s.Get(cat.id);
                    if (list.Count > 0) continue;
                    string pick = cat.defaultOptions.Count > 0 ? cat.defaultOptions[0] : cat.options[0].id;
                    list.Add(pick);
                    dirty = true;
                }

                if (!dirty) break;
            }
        }

        private void CollectRequirements(string id, HashSet<string> into, int depth)
        {
            if (depth > 8 || !into.Add(id)) return;
            if (!Definition.TryFindOption(id, out _, out var opt)) return;
            foreach (var r in opt.requires) CollectRequirements(r, into, depth + 1);
        }

        private ConfigurationState CreateDefaultState()
        {
            var s = new ConfigurationState { vehicle = Definition.vehicleId };
            foreach (var cat in Definition.categories)
            {
                var list = s.Get(cat.id);
                foreach (var d in cat.defaultOptions)
                    if (cat.options.Exists(o => o.id == d)) list.Add(d);
                if (cat.selection == SelectionMode.Single && list.Count > 1) list.RemoveRange(1, list.Count - 1);
            }
            return s;
        }

        /// <summary>Drops unknown categories/options (e.g. from an old share link).</summary>
        private ConfigurationState Sanitise(ConfigurationState s)
        {
            var clean = new ConfigurationState { vehicle = Definition.vehicleId };
            foreach (var cat in Definition.categories)
            {
                var list = clean.Get(cat.id);
                foreach (var sel in s.selections)
                {
                    if (sel.category != cat.id) continue;
                    foreach (var o in sel.options)
                        if (cat.options.Exists(x => x.id == o) && !list.Contains(o)) list.Add(o);
                }
                if (cat.selection == SelectionMode.Single && list.Count > 1) list.RemoveRange(1, list.Count - 1);
            }
            return clean;
        }

        private void Commit(ConfigurationState next, bool recordUndo)
        {
            if (next.ContentEquals(state)) return;
            if (recordUndo)
            {
                undo.Add(state);
                if (undo.Count > maxUndo) undo.RemoveAt(0);
                redo.Clear();
            }
            state = next;
            ApplyToVehicle(materialTransition);
            Persist();
            ConfigurationChanged?.Invoke();
        }

        public void Undo()
        {
            if (!CanUndo) return;
            redo.Add(state);
            var prev = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            state = prev;
            ApplyToVehicle(materialTransition);
            Persist();
            ConfigurationChanged?.Invoke();
        }

        public void Redo()
        {
            if (!CanRedo) return;
            undo.Add(state);
            var next = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            state = next;
            ApplyToVehicle(materialTransition);
            Persist();
            ConfigurationChanged?.Invoke();
        }

        public void ResetToDefaults()
        {
            if (Definition == null) return;
            var s = CreateDefaultState();
            ResolveRules(s, null, null);
            Commit(s, true);
            Notice?.Invoke("Configuration reset to the standard specification.", NoticeKind.Info);
        }

        /// <summary>Applies a whole configuration, e.g. from a saved file or a share link.</summary>
        public bool ApplyConfiguration(ConfigurationState incoming, bool recordUndo = true)
        {
            if (incoming == null || Definition == null) return false;
            if (incoming.vehicle != Definition.vehicleId)
            {
                int idx = vehicles.FindIndex(v => v.definition != null && v.definition.vehicleId == incoming.vehicle);
                if (idx < 0) { Notice?.Invoke("That configuration is for a different vehicle.", NoticeKind.Warning); return false; }
                LoadVehicle(idx, incoming);
                return true;
            }
            var s = Sanitise(incoming);
            ResolveRules(s, null, null);
            Commit(s, recordUndo);
            return true;
        }

        public ConfigurationState GetConfiguration() => state.Clone();

        public string GetShareCode() => state.ToShareCode();

        public bool ApplyShareCode(string code)
        {
            var s = ConfigurationState.FromShareCode(code);
            if (s == null) { Notice?.Invoke("That configuration code is not valid.", NoticeKind.Warning); return false; }
            return ApplyConfiguration(s);
        }

        private void Persist()
        {
            if (Definition == null) return;
            if (rememberLastConfiguration)
            {
                PlayerPrefs.SetString(PrefsKey, state.ToJson());
                PlayerPrefs.Save();
            }
            if (syncShareLinkWithUrl) WebBridge.SetUrlHash("cfg=" + state.ToShareCode());
            WebBridge.PostEvent("configuration", BuildQuoteJson());
        }

        // ------------------------------------------------------------------ Applying

        private void ApplyToVehicle(float transition)
        {
            if (Definition == null || Rig == null) return;

            var requests = new Dictionary<string, SlotRequest>();
            var visibility = new Dictionary<GameObject, bool>(defaultVisibility);
            var emissionColors = new Dictionary<string, Color>();
            float price = Definition.basePrice;

            // Parts that some option *shows* are optional equipment: hidden unless an active option shows them.
            foreach (var cat in Definition.categories)
                foreach (var opt in cat.options)
                    foreach (var a in opt.actions)
                    {
                        if (a == null || a.type != OptionActionType.ShowParts) continue;
                        var g = Rig.GetGroup(a.target);
                        if (g == null) continue;
                        foreach (var go in g.objects) if (go != null) visibility[go] = false;
                    }

            foreach (var cat in Definition.categories)
            {
                var selected = state.Get(cat.id);
                foreach (var opt in cat.options)
                {
                    if (!selected.Contains(opt.id)) continue;
                    price += opt.price;
                    foreach (var a in opt.actions) ApplyAction(a, requests, visibility, emissionColors);
                }
            }

            // Vehicle lights: glow on light slots (option colour if one set it, else the rig default).
            var lightSlots = new HashSet<string>(Rig.lightSlots);
            foreach (var k in emissionColors.Keys) lightSlots.Add(k);
            foreach (var slotId in lightSlots)
            {
                if (!materials.HasSlot(slotId)) continue;
                var req = GetRequest(requests, slotId);
                Color glow = emissionColors.TryGetValue(slotId, out var c) ? c : Rig.lightEmission;
                req.colors["_EmissionColor"] = LightsOn ? glow : Color.black;
                req.emission = LightsOn;
            }

            foreach (var kv in visibility)
                if (kv.Key != null && kv.Key.activeSelf != kv.Value) kv.Key.SetActive(kv.Value);

            materials.Apply(requests, transition);
            TotalPrice = price;
        }

        private static SlotRequest GetRequest(Dictionary<string, SlotRequest> requests, string slot)
        {
            if (!requests.TryGetValue(slot, out var r)) { r = new SlotRequest(); requests.Add(slot, r); }
            return r;
        }

        private void ApplyAction(OptionAction a, Dictionary<string, SlotRequest> requests, Dictionary<GameObject, bool> visibility, Dictionary<string, Color> emission)
        {
            if (a == null || string.IsNullOrEmpty(a.target)) return;
            switch (a.type)
            {
                case OptionActionType.ShowParts:
                case OptionActionType.HideParts:
                {
                    var g = Rig.GetGroup(a.target);
                    if (g == null) { Debug.LogWarning($"[Configurator] Part group '{a.target}' not found on {Rig.name}."); return; }
                    bool show = a.type == OptionActionType.ShowParts;
                    foreach (var go in g.objects) if (go != null) visibility[go] = show;
                    return;
                }
            }

            if (!materials.HasSlot(a.target)) { Debug.LogWarning($"[Configurator] Material slot '{a.target}' not found on {Rig.name}."); return; }
            var req = GetRequest(requests, a.target);
            switch (a.type)
            {
                case OptionActionType.SetPaint:
                    a.paint.Resolve(out float met, out float smooth, out float coat, out float coatSmooth);
                    req.colors["_BaseColor"] = a.paint.color;
                    req.floats["_Metallic"] = met;
                    req.floats["_Smoothness"] = smooth;
                    req.floats["_ClearCoatMask"] = coat;
                    req.floats["_ClearCoatSmoothness"] = coatSmooth;
                    req.clearCoat = coat > 0.001f;
                    break;
                case OptionActionType.SetMaterial:
                    req.swap = a.material;
                    break;
                case OptionActionType.SetColor:
                    req.colors[string.IsNullOrEmpty(a.property) ? "_BaseColor" : a.property] = a.color;
                    break;
                case OptionActionType.SetFloat:
                    req.floats[string.IsNullOrEmpty(a.property) ? "_Smoothness" : a.property] = a.value;
                    break;
                case OptionActionType.SetTexture:
                    req.textures[string.IsNullOrEmpty(a.property) ? "_BaseMap" : a.property] = a.texture;
                    break;
                case OptionActionType.SetEmission:
                    emission[a.target] = a.color;
                    break;
            }
        }

        // ------------------------------------------------------------------ Vehicle features

        public void SetLights(bool on)
        {
            LightsOn = on;
            if (Rig != null)
                foreach (var l in Rig.lights) if (l != null) l.enabled = on;
            ApplyToVehicle(materialTransition * 0.6f);
            ConfigurationChanged?.Invoke();
        }

        public void ToggleLights() => SetLights(!LightsOn);

        public bool AnyPartOpen
        {
            get
            {
                if (Rig == null) return false;
                foreach (var p in Rig.AnimatedParts) if (p.includeInOpenAll && p.IsOpen) return true;
                return false;
            }
        }

        public void SetAllPartsOpen(bool open)
        {
            if (Rig == null) return;
            foreach (var p in Rig.AnimatedParts)
                if (p.includeInOpenAll) p.SetOpen(open);
        }

        public void ToggleAllParts() => SetAllPartsOpen(!AnyPartOpen);

        // ------------------------------------------------------------------ Summary & quote

        public List<SummaryLine> GetSummary()
        {
            var lines = new List<SummaryLine>();
            if (Definition == null) return lines;
            foreach (var cat in Definition.categories)
            {
                var selected = state.Get(cat.id);
                foreach (var opt in cat.options)
                {
                    if (!selected.Contains(opt.id) || opt.hidden) continue;
                    lines.Add(new SummaryLine { section = cat.section, category = cat.displayName, option = opt.displayName, price = opt.price });
                }
            }
            return lines;
        }

        [Serializable]
        private class QuoteLine { public string section; public string category; public string option; public float price; }

        [Serializable]
        private class QuotePayload
        {
            public string brand;
            public string poweredBy;
            public string vehicleId;
            public string vehicle;
            public float basePrice;
            public float totalPrice;
            public string currency;
            public string shareCode;
            public List<QuoteLine> lines = new List<QuoteLine>();
            public ConfigurationState configuration;
        }

        public string BuildQuoteJson()
        {
            if (Definition == null) return "{}";
            var p = new QuotePayload
            {
                brand = Definition.manufacturer,
                poweredBy = ShyenBoxAttribution.Credit,
                vehicleId = Definition.vehicleId,
                vehicle = Definition.displayName,
                basePrice = Definition.basePrice,
                totalPrice = TotalPrice,
                currency = Definition.currencySymbol,
                shareCode = state.ToShareCode(),
                configuration = state.Clone()
            };
            foreach (var l in GetSummary())
                p.lines.Add(new QuoteLine { section = l.section, category = l.category, option = l.option, price = l.price });
            return JsonUtility.ToJson(p);
        }

        public void RequestQuote()
        {
            string json = BuildQuoteJson();
            QuoteRequested?.Invoke(json);
            WebBridge.PostEvent("quote", json);
            Notice?.Invoke("Your configuration has been sent. A " + (Definition != null && !string.IsNullOrEmpty(Definition.manufacturer) ? Definition.manufacturer : "SHYEN BOX") + " specialist will be in touch.", NoticeKind.Success);
        }

        public void RaiseNotice(string message, NoticeKind kind = NoticeKind.Info) => Notice?.Invoke(message, kind);
    }
}
