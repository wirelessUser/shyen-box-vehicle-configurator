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
using System.Linq;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>Recognises equipment / features from part names, with presentation copy and suggested prices.</summary>
    public static class FeatureCatalog
    {
        public class Feature
        {
            public string title;
            public string description;
            public bool interior;
            public bool equipment;   // can be added / removed
            public bool standard;    // selected by default
            public float price;
            public string[] keys;
            public string[] not = new string[0];
        }

        public static readonly List<Feature> All = new List<Feature>
        {
            new Feature { keys = new[] { "solar" }, title = "Solar roof", price = 2490, equipment = true,
                description = "High-yield 400 W panels keep the lithium house battery topped up — days off-grid without a hook-up." },
            new Feature { keys = new[] { "awning" }, title = "Panoramic awning", price = 1290, equipment = true,
                description = "Wind-rated roll-out awning that turns any pitch into an outdoor living room in under a minute." },
            new Feature { keys = new[] { "a-c", "aircon", "air-con", "climate", "airconditioning" }, title = "Roof air conditioning", price = 3190, equipment = true,
                description = "Low-profile, whisper-quiet A/C with heat-pump mode for year-round comfort." },
            new Feature { keys = new[] { "roof-rack", "roofrack", "rack", "ladder" }, title = "Roof rack & ladder", price = 890, equipment = true,
                description = "Aluminium platform rack with integrated ladder for boards, bikes and recovery gear." },
            new Feature { keys = new[] { "bike" }, title = "Bike carrier", price = 690, equipment = true,
                description = "Rear-mounted carrier for two e-bikes, swings away for full door access." },
            new Feature { keys = new[] { "fan" }, title = "Roof vent fan", price = 490, equipment = true, standard = true, interior = true,
                description = "Reversible 10-speed fan with rain sensor keeps air fresh and condensation away." },
            new Feature { keys = new[] { "microwave" }, not = new[] { "storage" }, title = "Microwave", price = 390, equipment = true, interior = true,
                description = "Inverter microwave integrated flush with the cabinetry." },
            new Feature { keys = new[] { "fridge", "refrigerator" }, title = "Compressor fridge", price = 990, equipment = true, standard = true, interior = true,
                description = "90 L compressor fridge with freezer compartment — runs silently on solar." },
            new Feature { keys = new[] { "shower", "wetroom", "wet-room" }, title = "Wet-room shower", price = 2490, equipment = true, standard = true, interior = true,
                description = "Hot shower with fold-away screen and hidden cassette storage." },
            new Feature { keys = new[] { "induction", "hob", "stove", "cooktop" }, title = "Induction hob", price = 690, equipment = true, standard = true, interior = true,
                description = "Dual-zone induction — no gas bottles, instant heat, easy to clean." },
            new Feature { keys = new[] { "bench", "lounge", "sofa", "dinette" }, not = new[] { "driver" }, title = "Rear lounge benches", price = 1490, equipment = true, standard = true, interior = true,
                description = "Upholstered benches with under-seat storage; seat four around the table." },
            new Feature { keys = new[] { "table" }, title = "Pop-up table", price = 390, equipment = true, interior = true,
                description = "Swivelling pop-up table that disappears when you need floor space." },
            new Feature { keys = new[] { "bed" }, title = "Elevated bed", price = 1890, equipment = true, standard = true, interior = true,
                description = "Full-width bed with a lift system — a garage for bikes and boards underneath." },
            new Feature { keys = new[] { "sink", "faucet", "kitchen", "counter", "backsplash" }, title = "Galley kitchen", interior = true,
                description = "Solid-surface worktops, deep sink and soft-close drawers built to handle real cooking." },
            new Feature { keys = new[] { "storage", "cabinet", "wardrobe" }, title = "Smart storage", interior = true,
                description = "Every void used: overhead lockers, drawers and a full-height wardrobe." },
            new Feature { keys = new[] { "wheel", "tyre", "tire", "rim" }, title = "All-terrain wheels",
                description = "Load-rated alloys on all-terrain tyres for confidence on gravel and forest tracks." },
            new Feature { keys = new[] { "headlight", "head-light" }, title = "Matrix LED lights",
                description = "Adaptive LED headlights with signature daytime running lights." },
            new Feature { keys = new[] { "sliding-door" }, title = "Sliding side door",
                description = "Wide-opening side door connects the living space with the outdoors." },
        };

        public static Feature Find(string groupId)
        {
            string id = groupId.ToLowerInvariant();
            foreach (var f in All)
            {
                if (f.not.Any(n => id.Contains(n))) continue;
                if (f.keys.Any(k => Matches(id, k))) return f;
            }
            return null;
        }

        /// <summary>Word-aware match on slug ids: "bench" matches "rear-benches-r", "a-c" matches "a-c" but not "extra-cabinet".</summary>
        private static bool Matches(string id, string key)
        {
            if (key.Contains("-"))
                return id == key || id.StartsWith(key + "-") || id.EndsWith("-" + key) || id.Contains("-" + key + "-");
            foreach (var seg in id.Split('-'))
                if (seg.StartsWith(key)) return true;
            return false;
        }

        public static bool IsInterior(string groupId)
        {
            var f = Find(groupId);
            return f != null && f.interior;
        }
    }

    /// <summary>Generates a complete, premium option catalogue for a vehicle from its rig.</summary>
    public static class OptionCatalog
    {
        private static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

        public static void Generate(VehicleDefinition def, VehicleRig rig, List<string> groupIds)
        {
            def.categories.Clear();
            bool Has(string slot) => rig.materialSlots.Any(s => s.id == slot);

            // ---------------------------------------------------------- Exterior paint
            if (Has("paint"))
            {
                var cat = Category("paint", "Paint", "Exterior", "front34");
                AddPaint(cat, "Obsidian Black", PaintFinish.Metallic, C(0.025f, 0.025f, 0.03f), 0, "Deep black with a fine metallic flake that comes alive in sunlight.");
                AddPaint(cat, "Glacier White", PaintFinish.Solid, C(0.92f, 0.93f, 0.94f), 0, "Clean, bright solid white — timeless and cool on hot days.");
                AddPaint(cat, "Lunar Silver", PaintFinish.Metallic, C(0.62f, 0.64f, 0.67f), 950, "Liquid-metal silver that traces every body line.");
                AddPaint(cat, "Graphite Grey", PaintFinish.Metallic, C(0.17f, 0.18f, 0.2f), 950, "Dark technical grey with a cool metallic sheen.");
                AddPaint(cat, "Nardo Grey", PaintFinish.Solid, C(0.36f, 0.37f, 0.38f), 1200, "The flat, architectural grey everyone stops to look at.", "Popular");
                AddPaint(cat, "Abyss Blue", PaintFinish.Pearl, C(0.03f, 0.09f, 0.24f), 1450, "Three-layer pearl that shifts from midnight to ocean blue.");
                AddPaint(cat, "Racing Red", PaintFinish.Pearl, C(0.6f, 0.03f, 0.04f), 1450, "Rich candy red with a pearlescent top coat.");
                AddPaint(cat, "Forest Green", PaintFinish.Metallic, C(0.06f, 0.19f, 0.13f), 1450, "Inspired by alpine forests — deep green with gold flake.");
                AddPaint(cat, "Desert Sand", PaintFinish.Matte, C(0.56f, 0.48f, 0.37f), 2200, "Hand-finished matte sand. Pairs perfectly with black wheels.", "Matte");
                AddPaint(cat, "SHYEN Amber", PaintFinish.Pearl, C(1f, 0.42f, 0.05f), 2900, "The SHYEN BOX signature colour: molten amber pearl.", "Signature");
                cat.defaultOptions.Add(cat.options[0].id);
                def.categories.Add(cat);
            }

            // ---------------------------------------------------------- Wheels
            if (Has("rims"))
            {
                var cat = Category("wheels", "Wheels", "Exterior", "wheel");
                AddFinish(cat, "rims", "Silver Alloy", PaintFinish.Metallic, C(0.72f, 0.73f, 0.75f), 0, "Bright machined silver.");
                AddFinish(cat, "rims", "Gloss Black", PaintFinish.Solid, C(0.02f, 0.02f, 0.02f), 650, "Piano-black finish for a stealthy stance.");
                AddFinish(cat, "rims", "Gunmetal", PaintFinish.Metallic, C(0.2f, 0.21f, 0.23f), 650, "Dark metallic grey — hides brake dust on long trips.");
                AddFinish(cat, "rims", "Satin Bronze", PaintFinish.Satin, C(0.45f, 0.3f, 0.14f), 890, "Rally-inspired bronze in a soft satin finish.", "New");
                AddFinish(cat, "rims", "Polished Chrome", PaintFinish.Chrome, C(0.9f, 0.9f, 0.92f), 1200, "Mirror-polished for maximum shine.");
                cat.defaultOptions.Add(cat.options[0].id);
                def.categories.Add(cat);
            }

            // ---------------------------------------------------------- Glass
            if (Has("glass"))
            {
                var cat = Category("glass", "Window tint", "Exterior", "side");
                AddColor(cat, "glass", "Clear", C(0.55f, 0.6f, 0.62f, 0.18f), 0, "Factory clear glass with UV protection.");
                AddColor(cat, "glass", "Light tint", C(0.25f, 0.27f, 0.28f, 0.42f), 290, "Cuts glare and heat while keeping the view.");
                AddColor(cat, "glass", "Privacy", C(0.03f, 0.035f, 0.04f, 0.72f), 490, "Dark rear privacy glass — see out, nobody sees in.", "Popular");
                cat.defaultOptions.Add(cat.options[0].id);
                def.categories.Add(cat);
            }

            // ---------------------------------------------------------- Interior: cabinetry
            var wood = rig.materialSlots.Where(s => s.kind == SlotKind.Wood).Select(s => s.id).ToList();
            if (wood.Count > 0)
            {
                var cat = Category("cabinetry", "Cabinetry", "Interior", "interior");
                cat.options.Add(Tint(cat, wood, "Natural Birch", C(1f, 1f, 1f), 0, "Light Scandinavian birch — bright and airy.", null));
                cat.options.Add(Tint(cat, wood, "Smoked Oak", C(0.62f, 0.5f, 0.4f), 850, "Warm smoked oak for a cosy cabin feel.", null));
                cat.options.Add(Tint(cat, wood, "American Walnut", C(0.42f, 0.27f, 0.18f), 1250, "Dark, luxurious walnut grain.", "Premium"));
                var painted = Tint(cat, wood, "Arctic Matte", C(0.9f, 0.9f, 0.88f), 990, "Smooth painted matte white, easy to clean.", null);
                foreach (var w in wood)
                {
                    painted.actions.Add(new OptionAction { type = OptionActionType.SetTexture, target = w, property = "_BaseMap", texture = null });
                    painted.actions.Add(new OptionAction { type = OptionActionType.SetFloat, target = w, property = "_Smoothness", value = 0.32f });
                }
                cat.options.Add(painted);
                cat.defaultOptions.Add(cat.options[0].id);
                def.categories.Add(cat);
            }

            // ---------------------------------------------------------- Interior: upholstery
            var fabric = rig.materialSlots.Where(s => s.kind == SlotKind.Fabric).Select(s => s.id).ToList();
            if (fabric.Count > 0)
            {
                var cat = Category("upholstery", "Upholstery", "Interior", "interior");
                cat.options.Add(Tint(cat, fabric, "Graphite Velvet", C(0.32f, 0.33f, 0.35f), 0, "Soft-touch velvet in a hard-wearing weave.", null));
                cat.options.Add(Tint(cat, fabric, "Sand Linen", C(0.78f, 0.7f, 0.58f), 600, "Natural linen look, breathable in summer.", null));
                var leather = Tint(cat, fabric, "Cognac Leather", C(0.48f, 0.24f, 0.11f), 1800, "Full-grain leather that ages beautifully.", "Premium");
                foreach (var f in fabric) leather.actions.Add(new OptionAction { type = OptionActionType.SetFloat, target = f, property = "_Smoothness", value = 0.48f });
                cat.options.Add(leather);
                cat.options.Add(Tint(cat, fabric, "Ocean Blue", C(0.16f, 0.25f, 0.4f), 600, "Deep blue weave with a subtle texture.", null));
                cat.defaultOptions.Add(cat.options[0].id);
                def.categories.Add(cat);
            }

            // ---------------------------------------------------------- Ambient lighting
            var lightSlots = rig.lightSlots.Where(id => !id.Contains("lens")).ToList();
            if (lightSlots.Count > 0)
            {
                var cat = Category("ambient", "Ambient lighting", "Interior", "interior");
                cat.options.Add(Glow(cat, lightSlots, "Warm white", C(2f, 1.55f, 1.05f), 0, "Cosy 2700 K evening light."));
                cat.options.Add(Glow(cat, lightSlots, "Daylight", C(1.6f, 1.7f, 2f), 0, "Crisp 5000 K for cooking and work."));
                cat.options.Add(Glow(cat, lightSlots, "SHYEN Amber", C(2.4f, 0.95f, 0.15f), 290, "Our signature amber glow.", "Signature"));
                cat.options.Add(Glow(cat, lightSlots, "Deep Ocean", C(0.2f, 0.75f, 2.2f), 290, "Calm blue mood lighting."));
                cat.defaultOptions.Add(cat.options[0].id);
                def.categories.Add(cat);
            }

            // ---------------------------------------------------------- Equipment
            var features = new Dictionary<FeatureCatalog.Feature, List<string>>();
            foreach (var g in groupIds)
            {
                var f = FeatureCatalog.Find(g);
                if (f == null || !f.equipment) continue;
                if (!features.TryGetValue(f, out var list)) features[f] = list = new List<string>();
                list.Add(g);
            }
            if (features.Count > 0)
            {
                var cat = Category("equipment", "Equipment", "Equipment", "front34");
                cat.selection = SelectionMode.Multiple;
                foreach (var kv in features.OrderBy(k => k.Key.interior).ThenBy(k => k.Key.price))
                {
                    var f = kv.Key;
                    var opt = new ConfigOption
                    {
                        id = "equip-" + Slug.Make(f.title),
                        displayName = f.title,
                        description = f.description,
                        price = f.price,
                        swatch = new Color(0, 0, 0, 0),
                        badge = f.standard ? "" : null
                    };
                    foreach (var g in kv.Value) opt.actions.Add(new OptionAction { type = OptionActionType.ShowParts, target = g });
                    cat.options.Add(opt);
                    if (f.standard) cat.defaultOptions.Add(opt.id);
                }
                // Rules: the table needs seating around it.
                var table = cat.options.Find(o => o.id == "equip-pop-up-table");
                var benches = cat.options.Find(o => o.id == "equip-rear-lounge-benches");
                if (table != null && benches != null) table.requires.Add(benches.id);
                def.categories.Add(cat);

                // ------------------------------------------------------ Packages
                var solar = cat.options.Find(o => o.id == "equip-solar-roof");
                var awning = cat.options.Find(o => o.id == "equip-panoramic-awning");
                var ac = cat.options.Find(o => o.id == "equip-roof-air-conditioning");
                if (solar != null && awning != null)
                {
                    var pack = Category("packages", "Packages", "Packages", "top");
                    pack.selection = SelectionMode.Multiple;
                    var offgrid = new ConfigOption
                    {
                        id = "pack-off-grid",
                        displayName = "Off-Grid Pack",
                        description = "Solar roof + panoramic awning. Save " + def.currencySymbol + "400 compared to ordering separately.",
                        price = -400,
                        badge = "Save",
                        swatch = new Color(0, 0, 0, 0)
                    };
                    offgrid.requires.Add(solar.id);
                    offgrid.requires.Add(awning.id);
                    pack.options.Add(offgrid);
                    if (ac != null)
                    {
                        var allSeason = new ConfigOption
                        {
                            id = "pack-all-season",
                            displayName = "All-Season Pack",
                            description = "Roof A/C with solar to power it. Save " + def.currencySymbol + "600.",
                            price = -600,
                            badge = "Save",
                            swatch = new Color(0, 0, 0, 0)
                        };
                        allSeason.requires.Add(ac.id);
                        allSeason.requires.Add(solar.id);
                        pack.options.Add(allSeason);
                    }
                    def.categories.Add(pack);
                }
            }
        }

        // ------------------------------------------------------------------ Builders

        private static OptionCategory Category(string id, string name, string section, string viewpoint) =>
            new OptionCategory { id = id, displayName = name, section = section, focusViewpoint = viewpoint, selection = SelectionMode.Single };

        private static void AddPaint(OptionCategory cat, string name, PaintFinish finish, Color color, float price, string description, string badge = null)
            => AddFinish(cat, "paint", name, finish, color, price, description, badge);

        private static void AddFinish(OptionCategory cat, string slot, string name, PaintFinish finish, Color color, float price, string description, string badge = null)
        {
            var opt = new ConfigOption
            {
                id = cat.id + "-" + Slug.Make(name),
                displayName = name,
                description = description,
                price = price,
                swatch = color,
                badge = badge
            };
            opt.actions.Add(new OptionAction { type = OptionActionType.SetPaint, target = slot, paint = new PaintSpec { color = color, finish = finish } });
            cat.options.Add(opt);
        }

        private static void AddColor(OptionCategory cat, string slot, string name, Color color, float price, string description, string badge = null)
        {
            var opt = new ConfigOption
            {
                id = cat.id + "-" + Slug.Make(name),
                displayName = name,
                description = description,
                price = price,
                swatch = new Color(color.r, color.g, color.b, 1f),
                badge = badge
            };
            opt.actions.Add(new OptionAction { type = OptionActionType.SetColor, target = slot, property = "_BaseColor", color = color });
            cat.options.Add(opt);
        }

        private static ConfigOption Tint(OptionCategory cat, List<string> slots, string name, Color tint, float price, string description, string badge)
        {
            var opt = new ConfigOption
            {
                id = cat.id + "-" + Slug.Make(name),
                displayName = name,
                description = description,
                price = price,
                swatch = tint,
                badge = badge
            };
            foreach (var s in slots) opt.actions.Add(new OptionAction { type = OptionActionType.SetColor, target = s, property = "_BaseColor", color = tint });
            return opt;
        }

        private static ConfigOption Glow(OptionCategory cat, List<string> slots, string name, Color hdr, float price, string description, string badge = null)
        {
            float m = Mathf.Max(hdr.maxColorComponent, 0.001f);
            var opt = new ConfigOption
            {
                id = cat.id + "-" + Slug.Make(name),
                displayName = name,
                description = description + " Switch on the lights to see it.",
                price = price,
                swatch = new Color(hdr.r / m, hdr.g / m, hdr.b / m, 1f),
                badge = badge
            };
            foreach (var s in slots) opt.actions.Add(new OptionAction { type = OptionActionType.SetEmission, target = s, color = hdr });
            return opt;
        }
    }
}
