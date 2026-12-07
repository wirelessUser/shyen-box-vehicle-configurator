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
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>
    /// Turns any vehicle model (GLB/glTF, FBX, OBJ or an object already in the scene) into a configurable
    /// SHYEN BOX vehicle: editable AAA materials, compressed textures and meshes, a VehicleRig with material
    /// slots / part groups / viewpoints, openable doors, headlights, feature hotspots, and a VehicleDefinition
    /// with a complete option catalogue and prices — all in one click, all editable afterwards.
    /// </summary>
    public class VehicleImportWizard : EditorWindow
    {
        public enum ForwardAxis { Auto, PositiveZ, NegativeZ, PositiveX, NegativeX }

        private GameObject source;
        private string vehicleName = "SHYEN BOX Nomad";
        private string tagline = "Your home. Anywhere.";
        private float basePrice = 64900f;
        private string currency = "$";
        private float targetLength;
        private ForwardAxis forward = ForwardAxis.Auto;
        private bool flipSides;
        private bool convertMaterials = true;
        private bool compressMeshes = true;
        private bool detectDoors = true;
        private bool createHotspots = true;
        private bool createLights = true;
        private bool generateOptions = true;
        private bool addAccessories = true;
        private Vector2 scroll;
        private string analysis;

        [MenuItem("SHYEN BOX/2. Vehicle Import Wizard...", priority = 2)]
        public static void Open()
        {
            var w = GetWindow<VehicleImportWizard>(true, "SHYEN BOX — Vehicle Import Wizard");
            w.minSize = new Vector2(480, 620);
            if (Selection.activeGameObject != null) w.source = Selection.activeGameObject;
            if (w.source == null) w.source = GuessSceneVehicle();
            w.Show();
        }

        /// <summary>Largest renderer hierarchy in the open scene — usually the vehicle.</summary>
        public static GameObject GuessSceneVehicle()
        {
            GameObject best = null;
            float bestSize = 0;
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (!go.activeInHierarchy || go.GetComponentInChildren<VehicleRig>() != null) continue;
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length < 5) continue;
                string n = go.name.ToLowerInvariant();
                if (n.Contains("garage") || n.Contains("floor") || n.Contains("environment") || n.Contains("room")) continue;
                float size = VehicleRig.CalculateWorldBounds(go.transform).size.magnitude * Mathf.Sqrt(rs.Length);
                if (size > bestSize) { bestSize = size; best = go; }
            }
            return best;
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Space(6);
            EditorGUILayout.LabelField("SHYEN BOX", new GUIStyle(EditorStyles.boldLabel) { fontSize = 18 });
            EditorGUILayout.LabelField("Make any car, van or truck configurable.", EditorStyles.miniLabel);
            GUILayout.Space(8);

            source = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Vehicle model", "A model asset (GLB, FBX...) or a vehicle in the open scene."), source, typeof(GameObject), true);
            vehicleName = EditorGUILayout.TextField("Display name", vehicleName);
            tagline = EditorGUILayout.TextField("Tagline", tagline);
            using (new EditorGUILayout.HorizontalScope())
            {
                basePrice = EditorGUILayout.FloatField("Base price", basePrice);
                currency = EditorGUILayout.TextField(currency, GUILayout.Width(40));
            }

            GUILayout.Space(8);
            EditorGUILayout.LabelField("Orientation & size", EditorStyles.boldLabel);
            forward = (ForwardAxis)EditorGUILayout.EnumPopup(new GUIContent("Front of vehicle", "Auto uses part names (front/rear) to find the front."), forward);
            flipSides = EditorGUILayout.Toggle(new GUIContent("Turn around 180°", "Use if the vehicle ends up facing backwards."), flipSides);
            targetLength = EditorGUILayout.FloatField(new GUIContent("Real length (m)", "0 = keep model scale. Vans are ~5–6 m, cars ~4.5 m."), targetLength);

            GUILayout.Space(8);
            EditorGUILayout.LabelField("Processing", EditorStyles.boldLabel);
            convertMaterials = EditorGUILayout.ToggleLeft("Convert materials to editable AAA URP materials (paint clear coat, glass, chrome)", convertMaterials);
            compressMeshes = EditorGUILayout.ToggleLeft("Compress & optimise meshes (smaller WebGL download)", compressMeshes);
            detectDoors = EditorGUILayout.ToggleLeft("Detect doors / bonnet / tailgate and make them open", detectDoors);
            createLights = EditorGUILayout.ToggleLeft("Add headlights and cabin light", createLights);
            createHotspots = EditorGUILayout.ToggleLeft("Add feature hotspots", createHotspots);
            addAccessories = EditorGUILayout.ToggleLeft("Add brand plates/decals + new accessories (light bar, steps, ladder, TV, LED strips…)", addAccessories);
            generateOptions = EditorGUILayout.ToggleLeft("Generate option catalogue (paint, wheels, glass, interior, equipment, packages)", generateOptions);

            GUILayout.Space(10);
            using (new EditorGUI.DisabledScope(source == null))
            {
                if (GUILayout.Button("Analyse", GUILayout.Height(26))) analysis = Analyse(source);
                GUI.backgroundColor = new Color(1f, 0.65f, 0.3f);
                if (GUILayout.Button("Build configurable vehicle", GUILayout.Height(38)))
                {
                    var result = Build();
                    if (result.definition != null)
                    {
                        EditorGUIUtility.PingObject(result.definition);
                        Selection.activeObject = result.definition;
                        if (EditorUtility.DisplayDialog("SHYEN BOX", result.summary + "\n\nBuild the showroom scene now?", "Build showroom", "Later"))
                            ShowroomBuilder.Build(result.definition);
                    }
                }
                GUI.backgroundColor = Color.white;
            }
            if (!string.IsNullOrEmpty(analysis)) EditorGUILayout.HelpBox(analysis, MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        private string Analyse(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            var mats = renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
            var gltf = GltfMaterialInfo.Read(SourceAssetPath(go));
            var counts = new Dictionary<SlotKind, int>();
            foreach (var m in mats)
            {
                gltf.TryGetValue(m.name, out var info);
                var k = MaterialConverter.Classify(m.name, "", info, m);
                counts[k] = counts.TryGetValue(k, out var c) ? c + 1 : 1;
            }
            var b = VehicleRig.CalculateWorldBounds(go.transform);
            int meshes = go.GetComponentsInChildren<MeshFilter>(true).Length;
            long verts = go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).Sum(f => (long)f.sharedMesh.vertexCount);
            return $"Size: {b.size.x:0.00} × {b.size.y:0.00} × {b.size.z:0.00} m\nMeshes: {meshes}  ({verts:N0} vertices)\nMaterials: {mats.Count}\n" +
                   string.Join("\n", counts.OrderByDescending(kv => kv.Value).Select(kv => $"  • {kv.Key}: {kv.Value}")) +
                   (gltf.Count > 0 ? $"\nglTF extras recovered for {gltf.Count} materials (clear coat, glass, emissive)." : "");
        }

        private static string SourceAssetPath(GameObject go)
        {
            if (go == null) return null;
            string p = AssetDatabase.GetAssetPath(go);
            if (!string.IsNullOrEmpty(p)) return p;
            var prefabSource = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            if (prefabSource != null) return AssetDatabase.GetAssetPath(prefabSource);
            // Look for any mesh that comes from a model file.
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                p = AssetDatabase.GetAssetPath(mf.sharedMesh);
                if (!string.IsNullOrEmpty(p) && (p.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".gltf", StringComparison.OrdinalIgnoreCase))) return p;
            }
            return null;
        }

        // ================================================================== Build

        public struct BuildResult
        {
            public VehicleDefinition definition;
            public string summary;
        }

        public BuildResult Build()
        {
            return Build(source, vehicleName, tagline, basePrice, currency, targetLength, forward, flipSides,
                convertMaterials, compressMeshes, detectDoors, createLights, createHotspots, generateOptions, addAccessories);
        }

        public static BuildResult Build(GameObject source, string vehicleName, string tagline, float basePrice, string currency,
            float targetLength, ForwardAxis forward, bool flipSides, bool convertMaterials, bool compressMeshes, bool detectDoors,
            bool createLights, bool createHotspots, bool generateOptions, bool addAccessories = true)
        {
            var result = new BuildResult();
            if (source == null) return result;
            string id = Slug.Make(vehicleName);
            string folder = $"{RenderingSetup.Root}/Generated/{MaterialConverter.SafeFile(vehicleName)}";
            RenderingSetup.EnsureFolder(folder + "/Materials");
            RenderingSetup.EnsureFolder(folder + "/Textures");
            if (GraphicsSettingsMissing()) RenderingSetup.Run(false);

            GameObject root = null;
            try
            {
                EditorUtility.DisplayProgressBar("SHYEN BOX", "Copying model…", 0.05f);
                string srcPath = SourceAssetPath(source);

                // ---- 1. Working copy, never touching the original.
                GameObject model;
                if (EditorUtility.IsPersistent(source))
                {
                    model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                    if (model == null) model = Instantiate(source);
                }
                else model = Instantiate(source);
                if (PrefabUtility.IsPartOfPrefabInstance(model))
                    PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.name = "Model";
                model.SetActive(true);
                if (!EditorUtility.IsPersistent(source)) model.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);

                root = new GameObject(vehicleName);
                CleanUp(model);

                // ---- 2. Normalise: front = +Z, wheels on the ground, centred.
                EditorUtility.DisplayProgressBar("SHYEN BOX", "Aligning…", 0.1f);
                var fwd = DetectForward(model.transform, forward);
                float angle = Vector3.SignedAngle(fwd, Vector3.forward, Vector3.up) + (flipSides ? 180f : 0f);
                var pivotPoint = VehicleRig.CalculateWorldBounds(model.transform).center;
                model.transform.RotateAround(pivotPoint, Vector3.up, angle);
                var wb = VehicleRig.CalculateWorldBounds(model.transform);
                float length = Mathf.Max(wb.size.z, 0.01f);
                if (targetLength > 0.1f)
                {
                    float s = targetLength / length;
                    model.transform.localScale *= s;
                    wb = VehicleRig.CalculateWorldBounds(model.transform);
                }
                model.transform.position += new Vector3(-wb.center.x, -wb.min.y, -wb.center.z);
                model.transform.SetParent(root.transform, true);

                // ---- 3. Meshes
                if (compressMeshes) CompressMeshes(model, folder + "/" + MaterialConverter.SafeFile(vehicleName) + "_Meshes.asset");

                // ---- 4. Materials & rig
                var rig = root.AddComponent<VehicleRig>();
                var converter = new MaterialConverter
                {
                    materialFolder = folder + "/Materials",
                    textureFolder = folder + "/Textures",
                    gltf = GltfMaterialInfo.Read(srcPath)
                };
                BuildMaterialSlots(model, rig, converter, convertMaterials);

                EditorUtility.DisplayProgressBar("SHYEN BOX", "Detecting parts…", 0.7f);
                var container = FindPartContainer(model.transform);
                var groups = BuildPartGroups(container, rig);
                var lb = VehicleRig.CalculateLocalBounds(root.transform);
                if (detectDoors) SetupDoors(root.transform, lb, groups);
                if (createLights) AddLights(rig, lb);
                bool hasInterior = groups.Keys.Any(k => FeatureCatalog.IsInterior(k)) ||
                                   rig.materialSlots.Any(s => s.kind == SlotKind.Wood || s.kind == SlotKind.Fabric || s.kind == SlotKind.Interior);
                rig.GenerateDefaultViewpoints(hasInterior);
                if (createHotspots) AddHotspots(rig, groups);

                // ---- 5. Prefab + definition
                EditorUtility.DisplayProgressBar("SHYEN BOX", "Saving prefab…", 0.85f);
                string defPath = $"{folder}/{MaterialConverter.SafeFile(vehicleName)} Definition.asset";
                var def = AssetDatabase.LoadAssetAtPath<VehicleDefinition>(defPath);
                if (def == null)
                {
                    def = CreateInstance<VehicleDefinition>();
                    AssetDatabase.CreateAsset(def, defPath);
                }
                def.vehicleId = id;
                def.displayName = vehicleName;
                def.manufacturer = "SHYEN BOX";
                def.tagline = tagline;
                def.basePrice = basePrice;
                def.currencySymbol = currency;
                def.defaultViewpoint = "front34";
                if (generateOptions) OptionCatalog.Generate(def, rig, groups.Keys.ToList());
                if (addAccessories) VehicleMakeover.Apply(rig, generateOptions ? def : null);

                string prefabPath = $"{folder}/{MaterialConverter.SafeFile(vehicleName)}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                def.prefab = prefab.GetComponent<VehicleRig>();
                EditorUtility.SetDirty(def);
                AssetDatabase.SaveAssets();

                result.definition = def;
                result.summary = $"'{vehicleName}' is ready.\n\n• {rig.materialSlots.Count} material slots\n• {rig.partGroups.Count} part groups\n" +
                                 $"• {root.GetComponentsInChildren<AnimatedPart>().Length} openable parts\n• {root.GetComponentsInChildren<Hotspot>().Length} hotspots\n" +
                                 $"• {def.categories.Count} option categories, {def.categories.Sum(c => c.options.Count)} options\n\nSaved to {folder}";
                Debug.Log("[SHYEN BOX] " + result.summary.Replace("\n", " "));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("SHYEN BOX", "Import failed: " + e.Message, "OK");
            }
            finally
            {
                if (root != null) DestroyImmediate(root);
                EditorUtility.ClearProgressBar();
            }
            return result;
        }

        private static bool GraphicsSettingsMissing() => UnityEngine.Rendering.GraphicsSettings.renderPipelineAsset == null;

        // ------------------------------------------------------------------ Steps

        /// <summary>Removes scripts from the old project (they expect objects that no longer exist), cameras and imported lights.</summary>
        private static void CleanUp(GameObject model)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            foreach (var mb in model.GetComponentsInChildren<MonoBehaviour>(true))
            {
                var asm = mb.GetType().Assembly.GetName().Name;
                if (asm.StartsWith("Assembly-CSharp")) DestroyImmediate(mb);
            }
            // URP's additional data components require their Camera / Light, so remove them first.
            foreach (var d in model.GetComponentsInChildren<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(true)) DestroyImmediate(d);
            foreach (var d in model.GetComponentsInChildren<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>(true)) DestroyImmediate(d);
            foreach (var a in model.GetComponentsInChildren<AudioListener>(true)) DestroyImmediate(a);
            foreach (var c in model.GetComponentsInChildren<Camera>(true)) DestroyImmediate(c);
            foreach (var l in model.GetComponentsInChildren<Light>(true)) DestroyImmediate(l);
            foreach (var a in model.GetComponentsInChildren<Animator>(true)) if (a.runtimeAnimatorController == null) DestroyImmediate(a);
        }

        internal static Vector3 DetectForward(Transform model, ForwardAxis axis)
        {
            switch (axis)
            {
                case ForwardAxis.PositiveZ: return Vector3.forward;
                case ForwardAxis.NegativeZ: return Vector3.back;
                case ForwardAxis.PositiveX: return Vector3.right;
                case ForwardAxis.NegativeX: return Vector3.left;
            }
            // Use part names: front/frnt/head vs rear/back/tail.
            Vector3 front = Vector3.zero, rear = Vector3.zero;
            int nf = 0, nr = 0;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                string n = (r.name + " " + (r.transform.parent ? r.transform.parent.name : "")).ToLowerInvariant();
                bool isFront = n.Contains("front") || n.Contains("frnt") || n.Contains("headlight") || n.Contains("bonnet") || n.Contains("hood");
                bool isRear = n.Contains("rear") || n.Contains("back") || n.Contains("tail") || n.Contains("trunk") || n.Contains("boot");
                if (isFront && !isRear) { front += r.bounds.center; nf++; }
                else if (isRear && !isFront) { rear += r.bounds.center; nr++; }
            }
            var b = VehicleRig.CalculateWorldBounds(model);
            Vector3 dir;
            if (nf > 0 && nr > 0) dir = front / nf - rear / nr;
            else dir = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
            dir.y = 0;
            // Snap to the dominant horizontal axis.
            return Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? new Vector3(Mathf.Sign(dir.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(dir.z == 0 ? 1 : dir.z));
        }

        private static void CompressMeshes(GameObject model, string assetPath)
        {
            var copies = new Dictionary<Mesh, Mesh>();
            Mesh container = null;
            var filters = model.GetComponentsInChildren<MeshFilter>(true);
            var skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int i = 0;
            foreach (var mf in filters)
            {
                EditorUtility.DisplayProgressBar("SHYEN BOX", "Compressing meshes…", 0.15f + 0.25f * (i++ / (float)Mathf.Max(1, filters.Length)));
                if (mf.sharedMesh != null) mf.sharedMesh = CopyMesh(mf.sharedMesh, copies, ref container, assetPath);
            }
            foreach (var sm in skinned)
                if (sm.sharedMesh != null) sm.sharedMesh = CopyMesh(sm.sharedMesh, copies, ref container, assetPath);
            foreach (var mc in model.GetComponentsInChildren<MeshCollider>(true))
                if (mc.sharedMesh != null && copies.TryGetValue(mc.sharedMesh, out var m)) mc.sharedMesh = m;
            AssetDatabase.SaveAssets();
        }

        private static Mesh CopyMesh(Mesh src, Dictionary<Mesh, Mesh> copies, ref Mesh container, string assetPath)
        {
            if (copies.TryGetValue(src, out var done)) return done;
            var copy = Instantiate(src);
            copy.name = src.name;
            MeshUtility.Optimize(copy);
            MeshUtility.SetMeshCompression(copy, ModelImporterMeshCompression.Medium);
            if (container == null)
            {
                AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(assetPath));
                container = copy;
            }
            else AssetDatabase.AddObjectToAsset(copy, container);
            var so = new SerializedObject(copy);
            var readable = so.FindProperty("m_IsReadable");
            if (readable != null) { readable.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            copies[src] = copy;
            return copy;
        }

        internal static void BuildMaterialSlots(GameObject model, VehicleRig rig, MaterialConverter converter, bool convert)
        {
            var slots = new Dictionary<string, MaterialSlot>();
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            int done = 0;
            foreach (var r in renderers)
            {
                EditorUtility.DisplayProgressBar("SHYEN BOX", "Converting materials… " + r.name, 0.4f + 0.3f * (done++ / (float)Mathf.Max(1, renderers.Length)));
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    SlotKind kind;
                    if (convert)
                    {
                        mats[i] = converter.Convert(src, r.name);
                        kind = converter.KindOf(mats[i]);
                    }
                    else
                    {
                        converter.gltf.TryGetValue(src.name, out var info);
                        kind = MaterialConverter.Classify(src.name, r.name, info, src);
                    }

                    string slotId = SlotIdFor(kind, src.name);
                    if (!slots.TryGetValue(slotId, out var slot))
                    {
                        slot = new MaterialSlot { id = slotId, displayName = SlotName(kind, src.name), kind = kind };
                        slots.Add(slotId, slot);
                    }
                    slot.targets.Add(new MaterialTarget { renderer = r, materialIndex = i });
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
                if (r is MeshRenderer mr) mr.allowOcclusionWhenDynamic = true;
            }
            rig.materialSlots = slots.Values.OrderBy(s => s.kind).ThenBy(s => s.id).ToList();
            rig.lightSlots = rig.materialSlots.Where(s => s.kind == SlotKind.Light).Select(s => s.id).ToList();
        }

        private static string SlotIdFor(SlotKind kind, string materialName)
        {
            switch (kind)
            {
                case SlotKind.Paint: return "paint";
                case SlotKind.Glass:
                    string n = materialName.ToLowerInvariant();
                    if (n.Contains("red") || n.Contains("orange") || n.Contains("amber")) return "lens-" + Slug.Make(Slug.BaseName(materialName));
                    return "glass";
                case SlotKind.Rim: return "rims";
                case SlotKind.Tire: return "tires";
                case SlotKind.Chrome: return "chrome";
                default: return Slug.Make(Slug.BaseName(materialName));
            }
        }

        private static string SlotName(SlotKind kind, string materialName)
        {
            switch (kind)
            {
                case SlotKind.Paint: return "Body paint";
                case SlotKind.Glass: return "Glass";
                case SlotKind.Rim: return "Wheels";
                case SlotKind.Tire: return "Tyres";
                case SlotKind.Chrome: return "Chrome";
                default: return Slug.Pretty(materialName);
            }
        }

        /// <summary>Skips single-child wrapper nodes (common in FBX / glTF exports) to reach the real parts.</summary>
        internal static Transform FindPartContainer(Transform model)
        {
            var t = model;
            while (t.childCount == 1 && t.GetChild(0).childCount > 0) t = t.GetChild(0);
            return t;
        }

        internal static Dictionary<string, List<GameObject>> BuildPartGroups(Transform container, VehicleRig rig)
        {
            var groups = new Dictionary<string, List<GameObject>>();
            foreach (Transform child in container)
            {
                string id = Slug.Make(Slug.BaseName(child.name));
                if (!groups.TryGetValue(id, out var list)) groups[id] = list = new List<GameObject>();
                list.Add(child.gameObject);
            }
            rig.partGroups = groups.Select(kv => new PartGroup
            {
                id = kv.Key,
                displayName = Slug.Pretty(kv.Value[0].name),
                objects = kv.Value
            }).ToList();
            return groups;
        }

        // ------------------------------------------------------------------ Doors

        private static readonly string[] DoorWords = { "door", "hood", "bonnet", "trunk", "boot", "tailgate", "hatch", "liftgate" };

        internal static void SetupDoors(Transform root, Bounds vehicle, Dictionary<string, List<GameObject>> groups)
        {
            foreach (var kv in groups)
            {
                if (kv.Value.Count != 1) continue; // repeated names (e.g. 80 body pieces called door_x) are not a door
                var go = kv.Value[0];
                string n = go.name.ToLowerInvariant();
                if (!DoorWords.Any(w => n.Contains(w))) continue;
                if (n.Contains("storage") || n.Contains("cabinet") || n.Contains("fridge") || n.Contains("handle")) continue;

                var b = LocalBounds(root, go.transform);
                if (b.size.z > vehicle.size.z * 0.5f || b.size.y > vehicle.size.y * 1.01f || b.size.magnitude < 0.2f) continue;

                var part = go.AddComponent<AnimatedPart>();
                part.id = kv.Key;
                part.displayName = Slug.Pretty(go.name);
                float side = Mathf.Sign(b.center.x - vehicle.center.x);
                if (Mathf.Abs(b.center.x - vehicle.center.x) < vehicle.size.x * 0.1f) side = 0f;

                if (n.Contains("slid"))
                {
                    part.motion = PartMotion.Slide;
                    var pop = new Vector3((side == 0 ? 1 : side) * 0.09f, 0, 0);
                    var slide = new Vector3(0, 0, -b.size.z * 0.92f);
                    part.popOffset = ToLocalVector(root, go.transform, pop);
                    part.slideOffset = ToLocalVector(root, go.transform, slide);
                    part.duration = 1.6f;
                    continue;
                }

                bool horizontalHinge = n.Contains("hood") || n.Contains("bonnet") || n.Contains("trunk") || n.Contains("boot") || n.Contains("tailgate") || n.Contains("hatch") || n.Contains("liftgate");
                bool atRear = b.center.z < vehicle.min.z + vehicle.size.z * 0.22f;
                bool facesRear = b.size.x > b.size.z * 1.2f; // panel spans across the back of the vehicle
                Vector3 pivot, axis;
                float angle;
                if (horizontalHinge)
                {
                    bool front = n.Contains("hood") || n.Contains("bonnet");
                    // Bonnet hinges at the windscreen edge, tailgates at the roof edge.
                    pivot = new Vector3(b.center.x, b.max.y, front ? b.min.z : b.max.z);
                    axis = Vector3.right;
                    angle = front ? 55f : 80f;
                    angle = BestSign(pivot, axis, angle, b.center, c => c.y);
                }
                else if (atRear && facesRear)
                {
                    // Barn doors: hinge on the outer edge, swing out to the side.
                    float s = side == 0 ? 1 : side;
                    pivot = new Vector3(s > 0 ? b.max.x : b.min.x, b.center.y, b.min.z);
                    axis = Vector3.up;
                    angle = BestSign(pivot, axis, 100f, b.center, c => new Vector2(c.x - vehicle.center.x, c.z - vehicle.center.z).magnitude);
                }
                else
                {
                    // Side doors: hinge at the front edge.
                    pivot = new Vector3(side >= 0 ? b.max.x : b.min.x, b.center.y, b.max.z);
                    axis = Vector3.up;
                    angle = BestSign(pivot, axis, 65f, b.center, c => Mathf.Abs(c.x - vehicle.center.x));
                }
                part.motion = PartMotion.Hinge;
                part.hingePivot = go.transform.InverseTransformPoint(root.TransformPoint(pivot));
                part.hingeAxis = go.transform.InverseTransformDirection(root.TransformDirection(axis)).normalized;
                part.openAngle = angle;
            }
        }

        /// <summary>Picks +angle or -angle depending on which moves the part's centre "outward" by the given measure.</summary>
        private static float BestSign(Vector3 pivot, Vector3 axis, float angle, Vector3 center, Func<Vector3, float> outward)
        {
            var plus = pivot + Quaternion.AngleAxis(angle, axis) * (center - pivot);
            var minus = pivot + Quaternion.AngleAxis(-angle, axis) * (center - pivot);
            return outward(plus) >= outward(minus) ? angle : -angle;
        }

        internal static Bounds LocalBounds(Transform root, Transform part)
        {
            bool has = false;
            var b = new Bounds();
            var corners = new Vector3[8];
            foreach (var r in part.GetComponentsInChildren<Renderer>(true))
            {
                VehicleRig.GetCorners(r.bounds, corners);
                foreach (var c in corners)
                {
                    var lp = root.InverseTransformPoint(c);
                    if (!has) { b = new Bounds(lp, Vector3.zero); has = true; }
                    else b.Encapsulate(lp);
                }
            }
            return b;
        }

        private static Vector3 ToLocalVector(Transform root, Transform part, Vector3 vehicleVector)
        {
            return part.InverseTransformVector(root.TransformVector(vehicleVector));
        }

        // ------------------------------------------------------------------ Lights & hotspots

        internal static void AddLights(VehicleRig rig, Bounds lb)
        {
            var parent = new GameObject("Lights").transform;
            parent.SetParent(rig.transform, false);
            for (int s = -1; s <= 1; s += 2)
            {
                var go = new GameObject(s < 0 ? "Headlight L" : "Headlight R");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(lb.center.x + s * lb.size.x * 0.36f, lb.min.y + lb.size.y * 0.32f, lb.max.z + 0.05f);
                go.transform.localRotation = Quaternion.Euler(6f, s * 4f, 0f);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.range = 22f;
                l.spotAngle = 62f;
                l.innerSpotAngle = 30f;
                l.intensity = 4f;
                l.color = new Color(1f, 0.96f, 0.9f);
                l.shadows = LightShadows.None;
                l.enabled = false;
                rig.lights.Add(l);
            }
            var cabin = new GameObject("Cabin light");
            cabin.transform.SetParent(parent, false);
            cabin.transform.localPosition = new Vector3(lb.center.x, lb.min.y + lb.size.y * 0.8f, lb.center.z);
            var cl = cabin.AddComponent<Light>();
            cl.type = LightType.Point;
            cl.range = Mathf.Max(2.5f, lb.size.z * 0.6f);
            cl.intensity = 1.4f;
            cl.color = new Color(1f, 0.85f, 0.65f);
            cl.shadows = LightShadows.None;
            cl.enabled = false;
            rig.lights.Add(cl);
        }

        internal static void AddHotspots(VehicleRig rig, Dictionary<string, List<GameObject>> groups)
        {
            var parent = new GameObject("Hotspots").transform;
            parent.SetParent(rig.transform, false);
            var used = new HashSet<string>();
            foreach (var kv in groups)
            {
                var f = FeatureCatalog.Find(kv.Key);
                if (f == null || !used.Add(f.title)) continue;
                var b = LocalBounds(rig.transform, kv.Value[0].transform);
                foreach (var go in kv.Value.Skip(1)) b.Encapsulate(LocalBounds(rig.transform, go.transform));
                var hs = new GameObject("Hotspot - " + f.title).AddComponent<Hotspot>();
                hs.transform.SetParent(parent, false);
                hs.transform.localPosition = f.interior ? b.center : new Vector3(b.center.x, b.max.y + 0.05f, b.center.z);
                hs.title = f.title;
                hs.description = f.description;
                hs.space = f.interior ? HotspotSpace.Interior : HotspotSpace.Exterior;
                hs.focusDistance = f.interior ? 1.2f : 2.6f;
                hs.requiresPartGroup = kv.Key;
                if (f.interior) hs.viewpointId = "interior";
            }
        }
    }
}
