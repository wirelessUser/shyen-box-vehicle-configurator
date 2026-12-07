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
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;
using UnityEngine.Rendering;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>
    /// SHYEN BOX makeover for any vehicle rig:
    ///  • removes the model vendor's number plates (HUM3D) and stock-photo textures,
    ///  • adds SHYEN BOX plates, body decals and badges (placed by ray-casting onto the real body),
    ///  • adds new exterior accessories (LED light bar, running boards, ladder, mud flaps, cargo box, bull bar)
    ///    and interior comforts (ambient LED strips, smart TV, rug, cushions, plant) as configurable options,
    ///  • adds a soft contact shadow so the vehicle sits on every floor.
    /// Everything it creates is named "SB …" so it can be re-run safely.
    /// </summary>
    public static class VehicleMakeover
    {
        private const string Folder = RenderingSetup.SettingsFolder + "/Makeover";
        public const string Marker = "SB Accessories";

        private class Mats { public Material invisible, plateWhite, plateBand, black, matteBlack, aluminium, rubber, led, ledAmbient, tvGlass, tvBezel, rug, cushionA, cushionB, leaf, pot, contact, chromeDark; }

        private static VehicleRig rig;
        private static Bounds lb;
        private static HashSet<Collider> probes;
        private static ConfiguratorTheme theme;

        [MenuItem("SHYEN BOX/Vehicle Makeover (brand + new parts) on selected vehicle", priority = 30)]
        public static void MenuApply()
        {
            var r = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<VehicleRig>() : Object.FindObjectOfType<VehicleRig>();
            if (r == null) { EditorUtility.DisplayDialog("SHYEN BOX", "Select a vehicle (VehicleRig) in the scene.", "OK"); return; }
            var mgr = Object.FindObjectOfType<ConfiguratorManager>();
            var def = mgr != null ? mgr.vehicles.FirstOrDefault(v => v.sceneRig == r)?.definition : null;
            Apply(r, def);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(r.gameObject.scene);
        }

        public static void Apply(VehicleRig target, VehicleDefinition def)
        {
            rig = target;
            theme = ShowroomBuilder.CreateTheme();
            RenderingSetup.EnsureFolder(Folder);
            var m = Materials();

            // Re-runnable: remove what an earlier makeover created.
            foreach (var t in rig.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name.StartsWith("SB ")).ToList())
                if (t != null) Object.DestroyImmediate(t.gameObject);
            rig.partGroups.RemoveAll(g => g.id.StartsWith("sb-"));
            rig.materialSlots.RemoveAll(s => s.id.StartsWith("sb-"));
            rig.lightSlots.RemoveAll(s => s.StartsWith("sb-"));

            lb = VehicleRig.CalculateLocalBounds(rig.transform);
            var container = new GameObject(Marker).transform;
            container.SetParent(rig.transform, false);

            CleanGlass();
            BeginProbes();
            try
            {
                FixStockTextures(m);
                RepairModelMaterials();
                MeasureInterior();
                TameInteriorMetal();
                ReplacePlates(m);
                AddDecals();
                var groups = new List<(string id, string name, string desc, float price, bool standard, bool interior, List<GameObject> objs)>();
                AddExterior(container, m, groups);
                AddInterior(container, m, groups);
                AddContactShadow(container, m);
                foreach (var g in groups)
                    rig.partGroups.Add(new PartGroup { id = g.id, displayName = g.name, objects = g.objs });
                if (def != null) AddOptions(def, groups);
            }
            finally { EndProbes(); }
            EditorUtility.SetDirty(rig);
        }

        // ================================================================== Ray-casting onto the real body

        private static void BeginProbes()
        {
            probes = new HashSet<Collider>();
            foreach (var c in rig.GetComponentsInChildren<Collider>(true)) if (c.enabled) { c.enabled = false; c.gameObject.AddComponent<SBReenable>(); }
            foreach (var mf in rig.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.name.StartsWith("SB ")) continue;
                var r = mf.GetComponent<Renderer>();
                if (r == null || !r.enabled || !mf.gameObject.activeInHierarchy) continue;
                if (r.sharedMaterials.Any(x => x != null && (x.name.ToLower().Contains("glass") || x.name.ToLower().Contains("licplate")))) { }
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                probes.Add(mc);
            }
            Physics.SyncTransforms();
        }

        private static void EndProbes()
        {
            foreach (var c in probes) if (c != null) Object.DestroyImmediate(c);
            foreach (var re in rig.GetComponentsInChildren<SBReenable>(true))
            {
                foreach (var c in re.GetComponents<Collider>()) c.enabled = true;
                Object.DestroyImmediate(re);
            }
            probes = null;
        }

        /// <summary>Casts in vehicle space; returns the first hit on the vehicle body.</summary>
        private static bool Cast(Vector3 localOrigin, Vector3 localDir, out RaycastHit hit, float maxDist = 20f)
        {
            var o = rig.transform.TransformPoint(localOrigin);
            var d = rig.transform.TransformDirection(localDir).normalized;
            foreach (var h in Physics.RaycastAll(o, d, maxDist, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (probes.Contains(h.collider)) { hit = h; return true; }
            hit = default;
            return false;
        }

        private static float RoofY(float x, float z)
        {
            return Cast(new Vector3(x, lb.max.y + 2f, z), Vector3.down, out var h) ? rig.transform.InverseTransformPoint(h.point).y : lb.max.y;
        }

        // ================================================================== Glass

        private const string CleanMeshFolder = RenderingSetup.Root + "/Generated/Clean Meshes";

        private static bool IsGlass(Material m)
        {
            if (m == null) return false;
            string n = m.name.ToLowerInvariant();
            bool transparent = m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f;
            return transparent || n.Contains("glass") || n.Contains("window");
        }

        /// <summary>
        /// Window glass in many downloaded models contains the same triangle twice. On transparent glass the doubled
        /// triangles blend twice (darker and more reflective), so the windshield shows streaks that look like
        /// scratches. Removes duplicate triangles from glass sub-meshes (saved as a cleaned copy of the mesh) and
        /// stops glass receiving shadows, which adds shadow-acne lines on top.
        /// </summary>
        private static void CleanGlass()
        {
            RenderingSetup.EnsureFolder(CleanMeshFolder);
            var done = new Dictionary<Mesh, Mesh>();
            int removed = 0;
            foreach (var mf in rig.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                var src = mf.sharedMesh;
                if (r == null || src == null || mf.name.StartsWith("SB ")) continue;
                var mats = r.sharedMaterials;
                if (!mats.Any(IsGlass)) continue;

                foreach (var m in mats.Where(IsGlass))
                {
                    if (AssetDatabase.GetAssetPath(m).EndsWith(".mat") && m.HasProperty("_ReceiveShadows") && m.GetFloat("_ReceiveShadows") > 0.5f)
                    {
                        m.SetFloat("_ReceiveShadows", 0f);
                        m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                        EditorUtility.SetDirty(m);
                    }
                }
                if (AssetDatabase.GetAssetPath(src).StartsWith(CleanMeshFolder)) continue; // already cleaned
                if (done.TryGetValue(src, out var cleaned)) { mf.sharedMesh = cleaned; continue; }

                var mesh = Object.Instantiate(src);
                mesh.name = src.name;
                bool changed = false;
                for (int sm = 0; sm < mesh.subMeshCount && sm < mats.Length; sm++)
                {
                    if (!IsGlass(mats[sm]) || mesh.GetTopology(sm) != MeshTopology.Triangles) continue;
                    var idx = mesh.GetTriangles(sm);
                    var verts = mesh.vertices;
                    var seen = new HashSet<(Vector3Int, Vector3Int, Vector3Int)>();
                    var keep = new List<int>(idx.Length);
                    Vector3Int Q(int i) => Vector3Int.RoundToInt(verts[i] * 10000f);
                    for (int t = 0; t < idx.Length; t += 3)
                    {
                        // Order-independent key (same corners = same triangle, whatever the winding start).
                        var k = new[] { Q(idx[t]), Q(idx[t + 1]), Q(idx[t + 2]) }.OrderBy(v => v.x).ThenBy(v => v.y).ThenBy(v => v.z).ToArray();
                        if (!seen.Add((k[0], k[1], k[2]))) { removed++; changed = true; continue; }
                        keep.Add(idx[t]); keep.Add(idx[t + 1]); keep.Add(idx[t + 2]);
                    }
                    if (keep.Count != idx.Length) mesh.SetTriangles(keep, sm, false);
                }
                if (!changed) { Object.DestroyImmediate(mesh); done[src] = src; continue; }
                string safe = System.Text.RegularExpressions.Regex.Replace(src.name, "[^A-Za-z0-9_.-]+", "_");
                // One cleaned copy per source mesh: reuse it on later refreshes instead of piling up duplicates.
                string path = $"{CleanMeshFolder}/{safe}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(mesh, existing);
                    Object.DestroyImmediate(mesh);
                    mesh = existing;
                    EditorUtility.SetDirty(existing);
                }
                else AssetDatabase.CreateAsset(mesh, path);
                done[src] = mesh;
                mf.sharedMesh = mesh;
                var mc = mf.GetComponent<MeshCollider>();
                if (mc != null && mc.sharedMesh == src) mc.sharedMesh = mesh;
            }
            if (removed > 0) Debug.Log($"[SHYEN BOX] Glass cleaned: removed {removed} duplicated window triangles (streaks on the windshield).");
        }

        // ================================================================== Interior: materials + measured cabin

        /// <summary>
        /// The imported model exports wood, stainless steel, counter tops, microwave and backsplash as 100% metal and
        /// some solid parts as transparent: metal has no diffuse colour, so those surfaces stay almost black under any
        /// light. Repairs every editable material on the vehicle (paint, glass, chrome and rims keep their look).
        /// </summary>
        private static void RepairModelMaterials()
        {
            var kinds = new Dictionary<Material, SlotKind>();
            foreach (var slot in rig.materialSlots)
                foreach (var t in slot.targets)
                {
                    if (t.renderer == null) continue;
                    var mats = t.renderer.sharedMaterials;
                    if (t.materialIndex >= 0 && t.materialIndex < mats.Length && mats[t.materialIndex] != null && !kinds.ContainsKey(mats[t.materialIndex]))
                        kinds[mats[t.materialIndex]] = slot.kind;
                }
            int fixedCount = 0;
            var seen = new HashSet<Material>();
            foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat == null || !seen.Add(mat) || mat.name.StartsWith("SB_")) continue;
                    var path = AssetDatabase.GetAssetPath(mat);
                    if (string.IsNullOrEmpty(path) || !path.EndsWith(".mat")) continue; // read-only importer sub-asset
                    if (!mat.shader.name.StartsWith("Universal Render Pipeline")) continue;
                    var kind = kinds.TryGetValue(mat, out var k) ? k : SlotKind.Generic;
                    string n = mat.name.ToLowerInvariant();
                    if (kind == SlotKind.Generic && (n.Contains("carpaint") || n.Contains("paint"))) kind = SlotKind.Paint;
                    if (kind == SlotKind.Generic && (n.Contains("led") || n.Contains("strip light") || n.Contains("lamp"))) kind = SlotKind.Light;
                    if (MaterialConverter.SanitizePbr(mat, mat.name, kind))
                    {
                        BaseShaderGUI.SetMaterialKeywords(mat, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);
                        EditorUtility.SetDirty(mat);
                        fixedCount++;
                    }
                }
            if (fixedCount > 0) Debug.Log($"[SHYEN BOX] Repaired {fixedCount} interior/trim materials exported as metal or false-transparent.");
        }

        private static readonly System.Text.RegularExpressions.Regex LacquerWords = new System.Text.RegularExpressions.Regex(@"polish|lacquer|gloss|laminate|cabinet|white");
        private static readonly System.Text.RegularExpressions.Regex RealMetalWords = new System.Text.RegularExpressions.Regex(@"steel|stainless|metal|sink|faucet|tap|chrome|alumin|rod|handle|iron");

        /// <summary>
        /// Interior surfaces exported as mirror metal (cabinet fronts called "white polish", fridge, sink) catch every
        /// ceiling light and the bright exposure inside, so they flare white and hide their shape. Cabinet/lacquer
        /// surfaces become satin white lacquer; real appliances become brushed stainless (soft, readable reflections).
        /// Interior materials are also taken out of the exterior chrome option so a chrome choice can't re-mirror them.
        /// </summary>
        private static void TameInteriorMetal()
        {
            // Interior = inside the measured cabin, or (fallback) well inside the body's outer shell.
            var ib = rig.HasInterior ? rig.interiorBounds : lb;
            ib.Expand(0.3f);
            var shell = lb;
            shell.Expand(new Vector3(-lb.size.x * 0.2f, -lb.size.y * 0.25f, -lb.size.z * 0.1f));
            var inside = new HashSet<Material>(); var outside = new HashSet<Material>();
            foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("SB ") && r.GetComponentInParent<Transform>() != null && !IsInteriorProp(r)) continue;
                var b = r.bounds;
                var c = rig.transform.InverseTransformPoint(b.center);
                var ext = rig.transform.InverseTransformVector(b.size);
                bool small = Mathf.Abs(ext.z) < lb.size.z * 0.75f && Mathf.Abs(ext.x) < lb.size.x * 0.9f;
                bool inner = small && (rig.HasInterior ? ib.Contains(c) : shell.Contains(c));
                foreach (var m in r.sharedMaterials) if (m != null) (inner ? inside : outside).Add(m);
            }
            int n = 0;
            foreach (var mat in inside.Concat(outside).Distinct())
            {
                if (!AssetDatabase.GetAssetPath(mat).EndsWith(".mat") || !mat.HasProperty("_Smoothness")) continue;
                string name = mat.name.ToLowerInvariant();
                if (name.Contains("glass") || name.Contains("window") || name.Contains("led") || name.Contains("glow") || name.Contains("screen") || name.Contains("light") || name.Contains("invisible")) continue;
                if (mat.HasProperty("_Surface") && mat.GetFloat("_Surface") > 0.5f) continue;
                bool interiorOnly = inside.Contains(mat) && !outside.Contains(mat);
                bool lacquer = LacquerWords.IsMatch(name) && !RealMetalWords.IsMatch(name);
                if (!interiorOnly && !lacquer) continue;
                bool realMetal = RealMetalWords.IsMatch(name);
                float metal = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f, smooth = mat.GetFloat("_Smoothness");
                // Interior is matte/satin: soft broad highlights instead of mirror flares from the ceiling lights.
                float maxSmooth = realMetal ? 0.36f : lacquer ? 0.34f : 0.28f;
                float maxMetal = realMetal ? 0.6f : 0f;
                bool coat = mat.HasProperty("_ClearCoatMask") && mat.GetFloat("_ClearCoatMask") > 0f;
                bool hasGlossMap = mat.HasProperty("_MetallicGlossMap") && mat.GetTexture("_MetallicGlossMap") != null;
                if (smooth <= maxSmooth + 0.001f && metal <= maxMetal + 0.001f && !coat && !hasGlossMap) continue;
                mat.SetFloat("_Smoothness", Mathf.Min(smooth, maxSmooth));
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Min(metal, maxMetal));
                if (lacquer && name.Contains("white"))
                {
                    var col = mat.GetColor("_BaseColor");
                    if (col.maxColorComponent < 0.85f) mat.SetColor("_BaseColor", new Color(0.86f, 0.85f, 0.82f, col.a));
                }
                if (realMetal && metal > 0.4f && mat.GetTexture("_BaseMap") == null)
                {
                    var col = mat.GetColor("_BaseColor");
                    if (col.maxColorComponent < 0.5f) mat.SetColor("_BaseColor", new Color(0.62f, 0.63f, 0.64f, col.a));
                }
                if (mat.HasProperty("_ClearCoatMask")) mat.SetFloat("_ClearCoatMask", 0f);
                mat.DisableKeyword("_CLEARCOAT");
                if (hasGlossMap) mat.SetTexture("_MetallicGlossMap", null);
                BaseShaderGUI.SetMaterialKeywords(mat, LitGUI.SetMaterialKeywords, null);
                EditorUtility.SetDirty(mat);
                n++;

                // Keep exterior chrome/rim/paint options from re-applying gloss to these.
                foreach (var slot in rig.materialSlots.Where(sl => sl.kind == SlotKind.Chrome || sl.kind == SlotKind.Rim || sl.kind == SlotKind.Paint))
                    slot.targets.RemoveAll(t => t.renderer != null && t.materialIndex < t.renderer.sharedMaterials.Length && t.renderer.sharedMaterials[t.materialIndex] == mat && inside.Contains(mat) && !outside.Contains(mat));
            }
            Debug.Log($"[SHYEN BOX] Interior made matte/satin: {n} materials (no more mirror-shiny panels).");
        }

        private static bool IsInteriorProp(Renderer r)
        {
            // Makeover props inside the cabin (cushions, rug, TV frame…) — not exterior accessories.
            for (var t = r.transform; t != null && t != rig.transform; t = t.parent)
                if (t.name.ToLowerInvariant().Contains("interior") || t.name.ToLowerInvariant().Contains("cushion") || t.name.ToLowerInvariant().Contains("rug")) return true;
            return false;
        }

        /// <summary>Measures the free cabin space with ray casts so interior lights and cameras sit inside it.</summary>
        private static void MeasureInterior()
        {
            rig.interiorBounds = new Bounds();
            rig.interiorLightPoints.Clear();
            Vector3 L(Vector3 world) => rig.transform.InverseTransformPoint(world);
            float h = lb.size.y, len = lb.size.z, w = lb.size.x;
            var floors = new List<float>(); var ceils = new List<float>(); var cells = new List<Vector3>();
            for (int ix = 0; ix < 7; ix++)
                for (int iz = 0; iz < 24; iz++)
                {
                    var o = new Vector3(Mathf.Lerp(lb.min.x + w * 0.15f, lb.max.x - w * 0.15f, ix / 6f), lb.min.y + h * 0.6f,
                                        Mathf.Lerp(lb.min.z + len * 0.04f, lb.max.z - len * 0.04f, iz / 23f));
                    if (!Cast(o, Vector3.down, out var dn, h) || !Cast(o, Vector3.up, out var up, h)) continue;
                    float fy = L(dn.point).y, cy = L(up.point).y;
                    if (cy - fy < 1.15f || cy - fy > 3.2f || fy > lb.min.y + h * 0.5f) continue;
                    floors.Add(fy); ceils.Add(cy); cells.Add(o);
                }
            if (cells.Count < 6) { Debug.Log("[SHYEN BOX] No walk-in interior found; using generic interior lighting."); return; }
            float Median(List<float> v) { var s = v.OrderBy(x => x).ToList(); return s[s.Count / 2]; }
            float floor = Median(floors), ceil = Median(ceils);
            // Only cells with a real floor/ceiling (not the cab windscreen or an open step).
            var good = cells.Where((c, i) => Mathf.Abs(floors[i] - floor) < 0.35f && Mathf.Abs(ceils[i] - ceil) < 0.4f).ToList();
            if (good.Count < 4) return;
            float minX = good.Min(c => c.x), maxX = good.Max(c => c.x), minZ = good.Min(c => c.z), maxZ = good.Max(c => c.z);
            float midZ = (minZ + maxZ) * 0.5f, cx = (minX + maxX) * 0.5f, eye = Mathf.Min(floor + 1.5f, ceil - 0.2f);
            // Push out to the walls (furniture blocks some rays: use the far quartile).
            var lefts = new List<float>(); var rights = new List<float>(); var fronts = new List<float>(); var rears = new List<float>();
            foreach (var y in new[] { eye, floor + 1.0f })
                for (int k = 0; k < 7; k++)
                {
                    float z = Mathf.Lerp(minZ, maxZ, k / 6f);
                    if (Cast(new Vector3(cx, y, z), Vector3.left, out var a, w)) lefts.Add(L(a.point).x);
                    if (Cast(new Vector3(cx, y, z), Vector3.right, out var b, w)) rights.Add(L(b.point).x);
                    float x = Mathf.Lerp(minX, maxX, k / 6f);
                    if (Cast(new Vector3(x, y, midZ), Vector3.forward, out var c, len)) fronts.Add(L(c.point).z);
                    if (Cast(new Vector3(x, y, midZ), Vector3.back, out var d, len)) rears.Add(L(d.point).z);
                }
            float Far(List<float> v, bool low, float fallback) { if (v.Count == 0) return fallback; var s = v.OrderBy(x => x).ToList(); return low ? s[s.Count / 4] : s[s.Count * 3 / 4]; }
            minX = Mathf.Min(minX, Far(lefts, true, minX)); maxX = Mathf.Max(maxX, Far(rights, false, maxX));
            minZ = Mathf.Min(minZ, Far(rears, true, minZ)); maxZ = Mathf.Max(maxZ, Far(fronts, false, maxZ));
            var min = new Vector3(minX, floor, minZ); var max = new Vector3(maxX, ceil, maxZ);
            rig.interiorBounds = new Bounds((min + max) * 0.5f, max - min);

            // Ceiling lights every ~1.1 m, nudged down when they would sit inside a cabinet.
            int count = Mathf.Clamp(Mathf.RoundToInt((maxZ - minZ) / 1.1f), 2, 5);
            float lx = (minX + maxX) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float z = Mathf.Lerp(maxZ - 0.35f, minZ + 0.35f, i / (count - 1f));
                for (float y = ceil - 0.15f; y > floor + 1.3f; y -= 0.15f)
                {
                    var wp = rig.transform.TransformPoint(new Vector3(lx, y, z));
                    if (Physics.OverlapSphere(wp, 0.1f, ~0, QueryTriggerInteraction.Ignore).Any(c => probes.Contains(c))) continue;
                    rig.interiorLightPoints.Add(new Vector3(lx, y, z));
                    break;
                }
            }
            Debug.Log($"[SHYEN BOX] Interior measured: {rig.interiorBounds.size.x:0.00} × {rig.interiorBounds.size.y:0.00} × {rig.interiorBounds.size.z:0.00} m, {rig.interiorLightPoints.Count} ceiling lights.");
        }

        // ================================================================== Remove / fix

        /// <summary>The model shipped with a stock photo as kitchen backsplash (with a "5 pack" shop badge). Replace with real tiles.</summary>
        private static void FixStockTextures(Mats m)
        {
            var tiles = TileTexture();
            foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat == null || !mat.name.ToLowerInvariant().Contains("backsplash")) continue;
                    mat.SetTexture("_BaseMap", tiles);
                    mat.SetTextureScale("_BaseMap", new Vector2(3f, 2f));
                    mat.SetColor("_BaseColor", Color.white);
                    if (mat.HasProperty("_MetallicGlossMap")) mat.SetTexture("_MetallicGlossMap", null);
                    mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetFloat("_Metallic", 0f);
                    mat.SetFloat("_Smoothness", 0.78f);
                    EditorUtility.SetDirty(mat);
                }
        }

        private static void ReplacePlates(Mats m)
        {
            foreach (var r in rig.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mats = r.sharedMaterials;
                bool has = false;
                Bounds wb = default;
                for (int i = 0; i < mats.Length && i < mf.sharedMesh.subMeshCount; i++)
                {
                    if (mats[i] == null || !mats[i].name.ToLowerInvariant().Contains("licplate")) continue;
                    var sb = mf.sharedMesh.GetSubMesh(i).bounds;
                    var corners = new Vector3[8];
                    VehicleRig.GetCorners(sb, corners);
                    foreach (var c in corners)
                    {
                        var p = rig.transform.InverseTransformPoint(r.transform.TransformPoint(c));
                        if (!has) { wb = new Bounds(p, Vector3.zero); has = true; } else wb.Encapsulate(p);
                    }
                    mats[i] = m.invisible; // the vendor's plate text disappears
                }
                if (!has) continue;
                r.sharedMaterials = mats;

                // Plate faces along its thinnest axis, outward from the vehicle centre.
                var size = wb.size;
                Vector3 normal = size.z <= size.x && size.z <= size.y ? Vector3.forward : size.x <= size.y ? Vector3.right : Vector3.up;
                float sign = Mathf.Sign(Vector3.Dot(wb.center - lb.center, normal));
                normal *= sign == 0 ? 1 : sign;
                Vector2 plate = normal.z != 0 ? new Vector2(size.x, size.y) : new Vector2(size.z, size.y);
                // Standard EU plate proportions if the vendor plate was only lettering.
                if (plate.x < 0.3f) plate.x = 0.52f;
                plate.y = Mathf.Clamp(plate.y, 0.1f, 0.13f);
                var center = wb.center + normal * (Vector3.Dot(wb.extents, Abs(normal)));
                MakePlate(r.transform, center, normal, plate, m);
            }
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        private static void MakePlate(Transform parent, Vector3 localCenter, Vector3 localNormal, Vector2 size, Mats m)
        {
            var rot = rig.transform.rotation * Quaternion.LookRotation(-localNormal, Vector3.up);
            var pos = rig.transform.TransformPoint(localCenter + localNormal * 0.004f);
            var plate = new GameObject("SB Plate").transform;
            plate.SetPositionAndRotation(pos, rot);
            plate.SetParent(parent, true);

            Box("SB Plate Base", plate, Vector3.zero, new Vector3(size.x, size.y, 0.006f), m.plateWhite);
            Box("SB Plate Band", plate, new Vector3(-size.x * 0.5f + size.x * 0.045f, 0, -0.0035f), new Vector3(size.x * 0.09f, size.y * 0.94f, 0.002f), m.plateBand);
            var t = Text3D("SB Plate Text", plate, new Vector3(size.x * 0.045f, 0, -0.0045f), new Vector2(size.x * 0.84f, size.y * 0.8f), new Color(0.05f, 0.05f, 0.06f), true);
            ShowroomBuilder.AddBrand(t.gameObject, BrandText.Role.BrandName);
            t.GetComponent<BrandText>().accentLastWord = false;
            t.GetComponent<BrandText>().Refresh();
            var mono = Text3D("SB Plate Mark", plate, new Vector3(-size.x * 0.5f + size.x * 0.045f, 0, -0.0048f), new Vector2(size.x * 0.08f, size.y * 0.5f), Color.white, true);
            ShowroomBuilder.AddBrand(mono.gameObject, BrandText.Role.Monogram);
        }

        // ================================================================== Branding on the body

        private static void AddDecals()
        {
            float h = lb.size.y, L = lb.size.z;
            // Side graphics: big wordmark low on both flanks + edition line.
            for (int s = -1; s <= 1; s += 2)
            {
                var origin = new Vector3(lb.center.x + s * (lb.size.x + 1f), lb.min.y + h * 0.44f, lb.center.z - L * 0.1f);
                if (!Cast(origin, new Vector3(-s, 0, 0), out var hit)) continue;
                var n = rig.transform.InverseTransformDirection(hit.normal);
                if (Mathf.Abs(n.x) < 0.6f) continue;
                var decal = Anchor("SB Side Decal", hit, 0.006f);
                var word = Text3D("SB Side Wordmark", decal, Vector3.zero, new Vector2(L * 0.3f, h * 0.11f), Color.white, true);
                ShowroomBuilder.AddBrand(word.gameObject, BrandText.Role.BrandName);
                word.outlineWidth = 0.18f;
                word.outlineColor = new Color32(0, 0, 0, 140);
                var ed = Text3D("SB Side Edition", decal, new Vector3(0, -h * 0.085f, 0), new Vector2(L * 0.3f, h * 0.035f), new Color(1f, 1f, 1f, 0.85f), true);
                ShowroomBuilder.AddBrand(ed.gameObject, BrandText.Role.Custom, "NOMAD  ·  OFF-GRID EDITION");
                ed.characterSpacing = 18f;
            }

            // Rear badge (on the door that it lands on, so it opens with it).
            if (Cast(new Vector3(lb.center.x - lb.size.x * 0.22f, lb.min.y + h * 0.6f, lb.min.z - 1f), Vector3.forward, out var rear))
            {
                var d = Anchor("SB Rear Badge", rear, 0.005f);
                var t = Text3D("SB Rear Wordmark", d, Vector3.zero, new Vector2(lb.size.x * 0.32f, h * 0.06f), Color.white, true);
                ShowroomBuilder.AddBrand(t.gameObject, BrandText.Role.BrandName);
                t.outlineWidth = 0.18f;
                t.outlineColor = new Color32(0, 0, 0, 140);
            }

            // Front monogram on the grille / bonnet.
            if (Cast(new Vector3(lb.center.x, lb.min.y + h * 0.4f, lb.max.z + 1f), Vector3.back, out var front))
            {
                var d = Anchor("SB Front Badge", front, 0.008f);
                var t = Text3D("SB Front Monogram", d, Vector3.zero, new Vector2(0.24f, 0.12f), theme.accent * 1.6f, true);
                ShowroomBuilder.AddBrand(t.gameObject, BrandText.Role.Monogram);
            }
        }

        /// <summary>An anchor on the hit surface, facing outward, parented to the part that was hit (doors carry their decals).</summary>
        private static Transform Anchor(string name, RaycastHit hit, float lift)
        {
            var a = new GameObject(name).transform;
            var up = Vector3.ProjectOnPlane(rig.transform.up, hit.normal);
            if (up.sqrMagnitude < 0.01f) up = rig.transform.forward;
            a.SetPositionAndRotation(hit.point + hit.normal * lift, Quaternion.LookRotation(-hit.normal, up));
            a.SetParent(hit.collider.transform, true);
            return a;
        }

        // ================================================================== New exterior equipment

        private static void AddExterior(Transform c, Mats m, List<(string, string, string, float, bool, bool, List<GameObject>)> groups)
        {
            float w = lb.size.x, h = lb.size.y, L = lb.size.z;
            var wheels = WheelBounds();

            // LED light bar on the front of the roof.
            {
                float z = lb.max.z - L * 0.17f;
                float y = RoofY(lb.center.x, z);
                var g = Group(c, "SB Light Bar");
                Box("SB Light Bar Housing", g, new Vector3(lb.center.x, y + 0.075f, z), new Vector3(w * 0.62f, 0.075f, 0.09f), m.matteBlack);
                var led = Box("SB Light Bar LED", g, new Vector3(lb.center.x, y + 0.075f, z + 0.047f), new Vector3(w * 0.58f, 0.045f, 0.006f), m.led);
                for (int s = -1; s <= 1; s += 2)
                    Box("SB Light Bar Mount", g, new Vector3(lb.center.x + s * w * 0.26f, y + 0.02f, z), new Vector3(0.04f, 0.07f, 0.05f), m.matteBlack);
                RegisterLightSlot("sb-lightbar", "LED light bar", led.GetComponent<Renderer>());
                groups.Add(("sb-light-bar", "LED light bar", "Roof-mounted 120 W LED bar — turns night into day on forest tracks. Try it with the Lights button.", 890, false, false, new List<GameObject> { g.gameObject }));
                AddHotspot(c, "LED light bar", "120 W roof light bar with daytime running strip.", new Vector3(lb.center.x, y + 0.2f, z), "sb-light-bar");
            }

            // Running boards between the wheels.
            {
                var g = Group(c, "SB Running Boards");
                float zFront = wheels.Count > 0 ? wheels.Where(b => b.center.z > lb.center.z).Select(b => b.min.z).DefaultIfEmpty(lb.center.z + L * 0.22f).Min() - 0.08f : lb.center.z + L * 0.22f;
                float zRear = wheels.Count > 0 ? wheels.Where(b => b.center.z < lb.center.z).Select(b => b.max.z).DefaultIfEmpty(lb.center.z - L * 0.22f).Max() + 0.08f : lb.center.z - L * 0.22f;
                float y = lb.min.y + h * 0.15f;
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = Cast(new Vector3(lb.center.x + s * (w + 1), lb.min.y + h * 0.22f, (zFront + zRear) * 0.5f), new Vector3(-s, 0, 0), out var hit)
                        ? rig.transform.InverseTransformPoint(hit.point).x : lb.center.x + s * w * 0.5f;
                    Box("SB Step", g, new Vector3(x + s * 0.1f, y, (zFront + zRear) * 0.5f), new Vector3(0.2f, 0.035f, zFront - zRear), m.aluminium);
                    Box("SB Step Grip", g, new Vector3(x + s * 0.1f, y + 0.02f, (zFront + zRear) * 0.5f), new Vector3(0.16f, 0.006f, (zFront - zRear) * 0.96f), m.rubber);
                    for (int k = 0; k < 3; k++)
                        Box("SB Step Bracket", g, new Vector3(x + s * 0.04f, y + 0.04f, Mathf.Lerp(zRear + 0.2f, zFront - 0.2f, k / 2f)), new Vector3(0.1f, 0.08f, 0.04f), m.matteBlack);
                }
                groups.Add(("sb-running-boards", "Running boards", "Anodised aluminium side steps with rubber grip — easy roof access, extra sill protection.", 690, false, false, new List<GameObject> { g.gameObject }));
            }

            // Rear ladder (carried by the rear door it is mounted on).
            if (Cast(new Vector3(lb.center.x + w * 0.3f, lb.min.y + h * 0.55f, lb.min.z - 1f), Vector3.forward, out var rearHit))
            {
                var anchor = Anchor("SB Ladder", rearHit, 0.05f);
                float top = lb.max.y - (lb.min.y + h * 0.55f) - 0.05f, bottom = -h * 0.3f;
                for (int s = -1; s <= 1; s += 2)
                    Box("SB Ladder Rail", anchor, new Vector3(s * 0.17f, (top + bottom) * 0.5f, 0), new Vector3(0.03f, top - bottom, 0.03f), m.aluminium, true);
                for (float y = bottom + 0.15f; y < top - 0.05f; y += 0.28f)
                    Box("SB Ladder Rung", anchor, new Vector3(0, y, 0), new Vector3(0.34f, 0.025f, 0.03f), m.aluminium, true);
                groups.Add(("sb-ladder", "Rear ladder", "Folding aluminium ladder to the roof deck — rated to 150 kg.", 540, false, false, new List<GameObject> { anchor.gameObject }));
            }

            // Mud flaps behind each wheel.
            if (wheels.Count > 0)
            {
                var g = Group(c, "SB Mud Flaps");
                foreach (var wb in wheels)
                {
                    float side = Mathf.Sign(wb.center.x - lb.center.x);
                    float x = wb.center.x;
                    Box("SB Mud Flap", g, new Vector3(x, lb.min.y + wb.size.y * 0.42f, wb.min.z - 0.06f), new Vector3(Mathf.Max(0.24f, wb.size.x * 1.05f), wb.size.y * 0.55f, 0.012f), m.rubber);
                }
                groups.Add(("sb-mud-flaps", "Mud flaps", "Heavy-duty rubber flaps keep stone chips off the paint.", 190, false, false, new List<GameObject> { g.gameObject }));
            }

            // Aerodynamic roof cargo box.
            {
                float z = lb.center.z - L * 0.18f;
                float y = RoofY(lb.center.x, z);
                var g = Group(c, "SB Cargo Box");
                Box("SB Cargo Box Shell", g, new Vector3(lb.center.x, y + 0.22f, z), new Vector3(w * 0.5f, 0.36f, L * 0.3f), m.black);
                Box("SB Cargo Box Lid Line", g, new Vector3(lb.center.x, y + 0.29f, z), new Vector3(w * 0.505f, 0.012f, L * 0.302f), m.chromeDark);
                groups.Add(("sb-cargo-box", "Roof cargo box", "420 L aerodynamic roof box, lockable, opens from both sides.", 790, false, false, new List<GameObject> { g.gameObject }));
            }

            // Front bull bar / skid protection.
            if (Cast(new Vector3(lb.center.x, lb.min.y + h * 0.2f, lb.max.z + 1f), Vector3.back, out var fhit))
            {
                float zf = rig.transform.InverseTransformPoint(fhit.point).z + 0.12f;
                var g = Group(c, "SB Bull Bar");
                Box("SB Bull Bar Top", g, new Vector3(lb.center.x, lb.min.y + h * 0.27f, zf), new Vector3(w * 0.62f, 0.06f, 0.06f), m.matteBlack);
                Box("SB Bull Bar Low", g, new Vector3(lb.center.x, lb.min.y + h * 0.13f, zf - 0.02f), new Vector3(w * 0.7f, 0.06f, 0.06f), m.matteBlack);
                for (int s = -1; s <= 1; s += 2)
                    Box("SB Bull Bar Upright", g, new Vector3(lb.center.x + s * w * 0.22f, lb.min.y + h * 0.2f, zf - 0.01f), new Vector3(0.06f, h * 0.16f, 0.06f), m.matteBlack);
                Box("SB Skid Plate", g, new Vector3(lb.center.x, lb.min.y + h * 0.07f, zf - 0.12f), new Vector3(w * 0.6f, 0.02f, 0.3f), m.aluminium);
                groups.Add(("sb-bull-bar", "Bull bar & skid plate", "Powder-coated steel bull bar with aluminium skid plate.", 1190, false, false, new List<GameObject> { g.gameObject }));
            }
        }

        private static List<Bounds> WheelBounds()
        {
            var list = new List<Bounds>();
            foreach (var g in rig.partGroups)
            {
                string id = g.id.ToLowerInvariant();
                if (!(id.Contains("tyre") || id.Contains("tire") || id.Contains("wheel")) || id.Contains("base") || id.Contains("spare")) continue;
                foreach (var go in g.objects)
                {
                    if (go == null) continue;
                    var b = VehicleRig.CalculateLocalBounds(go.transform, rig.transform);
                    if (b.size.y > lb.size.y * 0.08f && b.size.y < lb.size.y * 0.5f) list.Add(b);
                }
            }
            return list;
        }

        // ================================================================== New interior comforts

        private static void AddInterior(Transform c, Mats m, List<(string, string, string, float, bool, bool, List<GameObject>)> groups)
        {
            float w = lb.size.x, h = lb.size.y, L = lb.size.z;
            var floorProbe = new Vector3(lb.center.x, lb.min.y + h * 0.5f, lb.center.z - L * 0.08f);
            float floorY = Cast(floorProbe, Vector3.down, out var fh) ? rig.transform.InverseTransformPoint(fh.point).y : lb.min.y + h * 0.22f;
            float ceilY = Cast(floorProbe, Vector3.up, out var ch) ? rig.transform.InverseTransformPoint(ch.point).y : lb.max.y - h * 0.08f;
            float inner = Cast(new Vector3(lb.center.x, floorY + 1.0f, lb.center.z - L * 0.08f), Vector3.right, out var sh)
                ? rig.transform.InverseTransformPoint(sh.point).x - lb.center.x : w * 0.42f;
            inner = Mathf.Clamp(Mathf.Abs(inner), w * 0.25f, w * 0.48f);
            float zFront = lb.center.z + L * 0.08f, zBack = lb.min.z + L * 0.12f;
            var wall = rig.GetGroup(rig.partGroups.FirstOrDefault(g => g.id.Contains("partation") || g.id.Contains("partition") || g.id.Contains("wall"))?.id);
            if (wall != null && wall.objects.Count > 0 && wall.objects[0] != null)
                zFront = VehicleRig.CalculateLocalBounds(wall.objects[0].transform, rig.transform).min.z - 0.02f;

            // Ambient LED strips along both ceiling edges (coloured by the Ambient lighting option).
            {
                var g = Group(c, "SB Ambient LED");
                var rends = new List<Renderer>();
                for (int s = -1; s <= 1; s += 2)
                    rends.Add(Box("SB LED Strip", g, new Vector3(lb.center.x + s * (inner - 0.04f), ceilY - 0.025f, (zFront + zBack) * 0.5f), new Vector3(0.025f, 0.012f, zFront - zBack), m.ledAmbient, false).GetComponent<Renderer>());
                Box("SB LED Strip Rear", g, new Vector3(lb.center.x, ceilY - 0.025f, zBack + 0.02f), new Vector3(inner * 2f - 0.1f, 0.012f, 0.025f), m.ledAmbient, false);
                rends.Add(g.GetChild(g.childCount - 1).GetComponent<Renderer>());
                RegisterLightSlot("sb-ambient-led", "Ambient LED strips", rends.ToArray());
                groups.Add(("sb-ambient-led", "Ambient LED strips", "Dimmable full-length LED cove lighting. Pick its colour under Ambient lighting.", 390, true, true, new List<GameObject> { g.gameObject }));
            }

            // Smart TV on the partition wall, facing the living area.
            {
                var g = Group(c, "SB Smart TV");
                float tw = Mathf.Min(0.82f, inner * 1.1f), th = tw * 0.5625f;
                var pos = new Vector3(lb.center.x, floorY + 1.28f, zFront - 0.035f);
                Box("SB TV Bezel", g, pos, new Vector3(tw + 0.02f, th + 0.02f, 0.03f), m.tvBezel);
                Box("SB TV Screen", g, pos + new Vector3(0, 0, -0.016f), new Vector3(tw, th, 0.002f), m.tvGlass);
                var t = Text3D("SB TV Logo", g, pos + new Vector3(0, 0.03f, -0.018f), new Vector2(tw * 0.6f, th * 0.22f), Color.white, false);
                ShowroomBuilder.AddBrand(t.gameObject, BrandText.Role.BrandName);
                var sub = Text3D("SB TV Welcome", g, pos + new Vector3(0, -th * 0.18f, -0.018f), new Vector2(tw * 0.6f, th * 0.09f), new Color(0.75f, 0.77f, 0.82f), false);
                ShowroomBuilder.AddBrand(sub.gameObject, BrandText.Role.Custom, "WELCOME ABOARD");
                groups.Add(("sb-smart-tv", "32\" smart TV", "Swivel-mounted 32\" smart TV with streaming and van-wide audio.", 690, false, true, new List<GameObject> { g.gameObject }));
                AddHotspot(c, "Smart TV", "32\" smart TV with streaming and van-wide audio.", pos, "sb-smart-tv", true);
            }

            // Floor rug.
            {
                var g = Group(c, "SB Rug");
                Box("SB Rug", g, new Vector3(lb.center.x, floorY + 0.006f, (zFront + zBack) * 0.5f + L * 0.04f), new Vector3(inner * 1.1f, 0.012f, L * 0.2f), m.rug, false);
                groups.Add(("sb-rug", "Wool rug", "Hand-woven wool rug — warm underfoot, machine-washable.", 160, true, true, new List<GameObject> { g.gameObject }));
            }

            // Throw cushions on the benches.
            var benches = rig.partGroups.Where(pg => pg.id.Contains("bench")).SelectMany(pg => pg.objects).Where(o => o != null).ToList();
            if (benches.Count > 0)
            {
                var g = Group(c, "SB Cushions");
                int k = 0;
                foreach (var b in benches.Take(3))
                {
                    var bb = VehicleRig.CalculateLocalBounds(b.transform, rig.transform);
                    if (bb.size.y > h * 0.6f) continue;
                    float side = Mathf.Sign(bb.center.x - lb.center.x);
                    float x = bb.center.x + side * bb.extents.x * 0.55f;
                    for (int i = 0; i < 2; i++)
                    {
                        var cu = Sphere("SB Cushion", g, new Vector3(x, bb.max.y + 0.17f, bb.center.z + (i == 0 ? -1 : 1) * bb.extents.z * 0.4f), new Vector3(0.12f, 0.34f, 0.36f), (k++ % 2 == 0) ? m.cushionA : m.cushionB);
                        cu.transform.localRotation = Quaternion.Euler(0, 0, -side * 12f);
                    }
                }
                groups.Add(("sb-cushions", "Throw cushions", "Set of four cushions in SHYEN Amber and Graphite.", 120, true, true, new List<GameObject> { g.gameObject }));
            }

            // Plant on the kitchen counter.
            var counter = rig.partGroups.FirstOrDefault(pg => pg.id.Contains("counter") && !pg.id.Contains("pop"));
            if (counter != null && counter.objects.Count > 0 && counter.objects[0] != null)
            {
                var cb = VehicleRig.CalculateLocalBounds(counter.objects[0].transform, rig.transform);
                var g = Group(c, "SB Plant");
                var p = new Vector3(cb.center.x, cb.max.y, cb.min.z + 0.15f);
                Box("SB Plant Pot", g, p + new Vector3(0, 0.07f, 0), new Vector3(0.13f, 0.14f, 0.13f), m.pot);
                Sphere("SB Plant Leaves", g, p + new Vector3(0, 0.24f, 0), new Vector3(0.24f, 0.22f, 0.24f), m.leaf);
                Sphere("SB Plant Leaves 2", g, p + new Vector3(0.05f, 0.33f, -0.03f), new Vector3(0.15f, 0.16f, 0.15f), m.leaf);
                groups.Add(("sb-plant", "Living plant", "Low-maintenance pothos in a non-tip ceramic pot.", 45, false, true, new List<GameObject> { g.gameObject }));
            }
        }

        private static void AddContactShadow(Transform c, Mats m)
        {
            var go = new GameObject("SB Contact Shadow");
            go.transform.SetParent(c, false);
            go.transform.localPosition = new Vector3(lb.center.x, lb.min.y + 0.004f, lb.center.z);
            go.transform.localScale = new Vector3(lb.size.x * 1.35f, 1f, lb.size.z * 1.15f);
            go.AddComponent<MeshFilter>().sharedMesh = FlatQuad();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m.contact;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ================================================================== Options

        private static void AddOptions(VehicleDefinition def, List<(string id, string name, string desc, float price, bool standard, bool interior, List<GameObject> objs)> groups)
        {
            def.categories.RemoveAll(cat => cat.id == "accessories" || cat.id == "comfort");
            foreach (var cat in def.categories) cat.options.RemoveAll(o => o.id.StartsWith("sb-"));

            OptionCategory Make(string id, string name, string section, string vp)
            {
                var cat = new OptionCategory { id = id, displayName = name, section = section, focusViewpoint = vp, selection = SelectionMode.Multiple };
                return cat;
            }
            var ext = Make("accessories", "Accessories", "Exterior", "front34");
            var inn = Make("comfort", "Comfort & Living", "Interior", "interior-living");
            foreach (var g in groups)
            {
                var opt = new ConfigOption { id = g.id, displayName = g.name, description = g.desc, price = g.price, swatch = new Color(0, 0, 0, 0), badge = g.standard ? null : (g.price >= 800 ? "New" : null) };
                opt.actions.Add(new OptionAction { type = OptionActionType.ShowParts, target = g.id });
                var cat = g.interior ? inn : ext;
                cat.options.Add(opt);
                if (g.standard) cat.defaultOptions.Add(opt.id);
            }
            // Rules: the cargo box and the solar roof share the same roof space.
            var cargo = ext.options.Find(o => o.id == "sb-cargo-box");
            var solar = def.categories.SelectMany(cc => cc.options).FirstOrDefault(o => o.id == "equip-solar-roof");
            if (cargo != null && solar != null) cargo.excludes.Add(solar.id);

            int at = Mathf.Max(0, def.categories.FindIndex(cc => cc.id == "equipment"));
            if (ext.options.Count > 0) def.categories.Insert(Mathf.Min(at + 1, def.categories.Count), ext);
            if (inn.options.Count > 0) def.categories.Insert(Mathf.Min(def.categories.IndexOf(ext) + 1, def.categories.Count), inn);

            // Adventure Pack bundle.
            var need = new[] { "sb-light-bar", "sb-running-boards", "sb-ladder", "sb-mud-flaps" }.Where(id => ext.options.Exists(o => o.id == id)).ToList();
            if (need.Count >= 3)
            {
                var pack = def.categories.Find(cc => cc.id == "packages");
                if (pack == null)
                {
                    pack = new OptionCategory { id = "packages", displayName = "Packages", section = "Packages", focusViewpoint = "front34", selection = SelectionMode.Multiple };
                    def.categories.Add(pack);
                }
                pack.options.RemoveAll(o => o.id == "pack-adventure");
                var adv = new ConfigOption { id = "pack-adventure", displayName = "Adventure Pack", description = "Light bar, running boards, ladder and mud flaps. Save " + def.currencySymbol + "350.", price = -350, badge = "Save", swatch = new Color(0, 0, 0, 0) };
                adv.requires.AddRange(need);
                pack.options.Insert(0, adv);
            }

            // The new LED strips follow the Ambient lighting colour.
            var amb = def.categories.Find(cc => cc.id == "ambient");
            if (amb != null)
                foreach (var o in amb.options)
                {
                    o.actions.RemoveAll(a => a.target == "sb-ambient-led");
                    var first = o.actions.Find(a => a.type == OptionActionType.SetEmission);
                    if (first != null) o.actions.Add(new OptionAction { type = OptionActionType.SetEmission, target = "sb-ambient-led", color = first.color });
                }
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssets();
        }

        // ================================================================== Builders

        private static Transform Group(Transform parent, string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            return g;
        }

        private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool localToParent = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = CubeMesh();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            return go;
        }

        private static GameObject Sphere(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            var go = Box(name, parent, pos, size, mat);
            go.GetComponent<MeshFilter>().sharedMesh = SphereMesh();
            return go;
        }

        private static TextMeshPro Text3D(string name, Transform parent, Vector3 localPos, Vector2 size, Color color, bool bold)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var t = go.AddComponent<TextMeshPro>();
            if (theme != null && theme.font != null) t.font = theme.font;
            t.rectTransform.sizeDelta = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.05f;
            t.fontSizeMax = 40f;
            t.enableWordWrapping = false;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.color = color;
            t.characterSpacing = 8f;
            t.text = "SHYEN BOX";
            return t;
        }

        private static void RegisterLightSlot(string id, string name, params Renderer[] renderers)
        {
            var slot = new MaterialSlot { id = id, displayName = name, kind = SlotKind.Light };
            foreach (var r in renderers) if (r != null) slot.targets.Add(new MaterialTarget { renderer = r, materialIndex = 0 });
            rig.materialSlots.Add(slot);
            rig.lightSlots.Add(id);
        }

        private static void AddHotspot(Transform parent, string title, string description, Vector3 localPos, string group, bool interior = false)
        {
            var hs = new GameObject("SB Hotspot - " + title).AddComponent<Hotspot>();
            hs.transform.SetParent(parent, false);
            hs.transform.localPosition = localPos;
            hs.title = title;
            hs.description = description;
            hs.requiresPartGroup = group;
            hs.space = interior ? HotspotSpace.Interior : HotspotSpace.Exterior;
            hs.focusDistance = interior ? 1.2f : 2.4f;
            if (interior) hs.viewpointId = "interior-living";
        }

        // ================================================================== Assets

        private static Mats Materials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Material M(string name, Shader sh, Color c, float metallic, float smooth)
            {
                string path = $"{Folder}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
                mat.shader = sh;
                mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                return mat;
            }
            Material Emissive(string name, Color baseC, Color emission)
            {
                var mat = M(name, lit, baseC, 0f, 0.8f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                return mat;
            }
            var mats = new Mats
            {
                invisible = Transparent(M("SB_Invisible", unlit, new Color(0, 0, 0, 0), 0, 0)),
                plateWhite = M("SB_Plate_White", lit, new Color(0.93f, 0.93f, 0.92f), 0f, 0.55f),
                plateBand = M("SB_Plate_Band", lit, new Color(1f, 0.42f, 0.05f), 0f, 0.5f),
                black = M("SB_Gloss_Black", lit, new Color(0.02f, 0.02f, 0.022f), 0.2f, 0.88f),
                matteBlack = M("SB_Matte_Black", lit, new Color(0.035f, 0.035f, 0.038f), 0.35f, 0.32f),
                aluminium = M("SB_Brushed_Aluminium", lit, new Color(0.72f, 0.73f, 0.75f), 0.92f, 0.58f),
                rubber = M("SB_Rubber", lit, new Color(0.03f, 0.03f, 0.03f), 0f, 0.18f),
                chromeDark = M("SB_Dark_Chrome", lit, new Color(0.3f, 0.31f, 0.33f), 1f, 0.92f),
                // Light-slot materials: a whisper of emission keeps the variant in WebGL builds; the configurator drives the real glow.
                led = Emissive("SB_LED_Bar", new Color(0.9f, 0.92f, 0.95f), new Color(0.0005f, 0.0005f, 0.0005f)),
                ledAmbient = Emissive("SB_LED_Ambient", new Color(0.9f, 0.85f, 0.75f), new Color(0.0005f, 0.0005f, 0.0005f)),
                tvBezel = M("SB_TV_Bezel", lit, new Color(0.02f, 0.02f, 0.02f), 0.4f, 0.6f),
                tvGlass = M("SB_TV_Glass", lit, new Color(0.01f, 0.012f, 0.018f), 0f, 0.96f),
                rug = M("SB_Rug", lit, Color.white, 0f, 0.05f),
                cushionA = M("SB_Cushion_Amber", lit, new Color(0.85f, 0.42f, 0.1f), 0f, 0.12f),
                cushionB = M("SB_Cushion_Graphite", lit, new Color(0.22f, 0.23f, 0.25f), 0f, 0.12f),
                leaf = M("SB_Plant_Leaf", lit, new Color(0.12f, 0.38f, 0.14f), 0f, 0.45f),
                pot = M("SB_Plant_Pot", lit, new Color(0.88f, 0.86f, 0.82f), 0f, 0.7f),
                contact = Transparent(M("SB_Contact_Shadow", unlit, Color.white, 0, 0)),
            };
            mats.rug.SetTexture("_BaseMap", RugTexture());
            mats.contact.SetTexture("_BaseMap", ShadowTexture());
            mats.contact.SetColor("_BaseColor", new Color(0, 0, 0, 0.72f));
            foreach (var mat in new[] { mats.led, mats.ledAmbient })
                UnityEditor.BaseShaderGUI.SetMaterialKeywords(mat, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);
            AssetDatabase.SaveAssets();
            return mats;
        }

        private static Material Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        private static Texture2D SaveTex(string name, int w, int h, System.Func<int, int, Color> f, bool alpha)
        {
            string path = $"{Folder}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var tex = new Texture2D(w, h, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.alphaIsTransparency = alpha;
            ti.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            WebGLSettings.ApplyWebTextureOverride(ti, false);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Soft rounded-rectangle darkening for under the vehicle.</summary>
        private static Texture2D ShadowTexture() => SaveTex("SB_ContactShadow", 128, 256, (x, y) =>
        {
            float u = Mathf.Abs(x / 127f * 2 - 1), v = Mathf.Abs(y / 255f * 2 - 1);
            float d = Mathf.Pow(Mathf.Pow(u, 4) + Mathf.Pow(v, 4), 0.25f);
            float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.55f, 1f, d));
            return new Color(0, 0, 0, a * a);
        }, true);

        /// <summary>White metro tiles with grey grout.</summary>
        private static Texture2D TileTexture() => SaveTex("SB_MetroTiles", 512, 512, (x, y) =>
        {
            int row = y / 64;
            int xo = (x + (row % 2) * 64) % 128;
            bool grout = (y % 64) < 4 || xo < 4;
            float bevel = Mathf.Clamp01(Mathf.Min(y % 64 - 4, 60 - (y % 64), xo - 4, 124 - xo) / 6f);
            float n = Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.04f;
            return grout ? new Color(0.62f, 0.62f, 0.6f) : Color.Lerp(new Color(0.84f, 0.85f, 0.86f), new Color(0.97f, 0.97f, 0.96f) - new Color(n, n, n), bevel);
        }, false);

        private static Texture2D RugTexture() => SaveTex("SB_Rug", 256, 256, (x, y) =>
        {
            bool border = x < 14 || x > 241 || y < 14 || y > 241;
            bool stripe = ((y / 18) % 4) == 0;
            float n = Mathf.PerlinNoise(x * 0.3f, y * 0.3f) * 0.06f;
            var c = border ? new Color(0.2f, 0.2f, 0.22f) : stripe ? new Color(0.85f, 0.45f, 0.15f) : new Color(0.82f, 0.78f, 0.7f);
            return c - new Color(n, n, n);
        }, false);

        private static Mesh cube, sphere, flat;
        private static Mesh CubeMesh() => cube != null ? cube : (cube = LoadMesh("SB_Cube", () => Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"))));
        private static Mesh SphereMesh() => sphere != null ? sphere : (sphere = LoadMesh("SB_Sphere", () => Object.Instantiate(Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx"))));
        private static Mesh FlatQuad() => flat != null ? flat : (flat = LoadMesh("SB_Flat", () =>
        {
            var m = new Mesh();
            m.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }));

        private static Mesh LoadMesh(string name, System.Func<Mesh> make)
        {
            string path = $"{Folder}/SB_Meshes.asset";
            var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(x => x.name == name);
            if (existing != null) return existing;
            var mesh = make();
            mesh.name = name;
            if (!File.Exists(path)) AssetDatabase.CreateAsset(mesh, path); else AssetDatabase.AddObjectToAsset(mesh, path);
            AssetDatabase.SaveAssets();
            return mesh;
        }
    }

    /// <summary>Temporary marker: colliders switched off during the makeover's ray-casts.</summary>
    [AddComponentMenu("")]
    internal class SBReenable : MonoBehaviour { }
}
