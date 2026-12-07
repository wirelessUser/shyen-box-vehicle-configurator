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
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>
    /// Upgrades the project's EXISTING scenes in place: the van already in the scene becomes a SHYEN BOX
    /// vehicle (AAA materials, opening doors, lights, hotspots, option catalogue), the old BBV UI / cameras /
    /// image effects are switched off, and the new configurator UI, cinematic camera, lighting moods,
    /// reflections and post-processing are added. Originals are backed up first.
    /// </summary>
    [InitializeOnLoad]
    public static class SceneUpgrader
    {
        private static readonly string[] Scenes = { "Assets/Scenes/SampleScene.unity", "Assets/Scene/Andrid.unity" };
        private const string BackupFolder = RenderingSetup.Root + "/Backup";
        private const string AskedKey = "ShyenBox.SceneUpgrader.Asked.v10"; // bump to re-run after updates

        static SceneUpgrader()
        {
            // Runs automatically, once, right after these scripts first compile.
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || SessionState.GetBool(AskedKey, false)) return;
                SessionState.SetBool(AskedKey, true);
                var existing = Scenes.Where(File.Exists).ToList();
                if (existing.Count == 0) return;
                if (!existing.All(IsUpgraded)) UpgradeAll();
                else if (!existing.All(IsCurrent)) RefreshAll();
            };
        }

        private const string RefreshMarker = "Library/ShyenBox.refresh.v10"; // road v2 + interior repair + glass clean

        private static bool IsCurrent(string path)
        {
            var text = File.ReadAllText(path);
            return text.Contains(VehicleMakeover.Marker) && text.Contains("Mountains") && HighlightTuning.IsDone && File.Exists(RefreshMarker);
        }

        /// <summary>Brings already-upgraded scenes up to date: van makeover, road environment, lighting moods, light limits.</summary>
        [MenuItem("SHYEN BOX/★ Refresh Upgraded Scenes (makeover, road, lighting)", priority = 2)]
        public static void RefreshAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            RenderingSetup.Run(false);
            HighlightTuning.Apply();
            var done = new List<string>();
            foreach (var path in Scenes)
            {
                if (!File.Exists(path) || !IsUpgraded(path)) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                try
                {
                    EditorUtility.DisplayProgressBar("SHYEN BOX", "Refreshing " + scene.name + "…", 0.3f);
                    var mgr = Object.FindObjectOfType<ConfiguratorManager>();
                    if (mgr == null) continue;
                    foreach (var entry in mgr.vehicles)
                        if (entry.sceneRig != null) VehicleMakeover.Apply(entry.sceneRig, entry.definition);
                    EditorUtility.DisplayProgressBar("SHYEN BOX", "Building the open road…", 0.7f);
                    ShowroomBuilder.RefreshEnvironment(mgr.environment);
                    HighlightTuning.ApplyToOpenScene();
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    done.Add(scene.name);
                }
                finally { EditorUtility.ClearProgressBar(); }
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText(RefreshMarker, "1");
            if (File.Exists(Scenes[0])) EditorSceneManager.OpenScene(Scenes[0]);
            EditorUtility.DisplayDialog("SHYEN BOX — refreshed",
                "Updated: " + string.Join(", ", done) +
                "\n\n• SHYEN BOX number plates, side decals and badges (vendor plates removed)\n• New accessories and interior comforts (Accessories / Comfort & Living tabs)\n" +
                "• Open Road environment: Day, Golden Hour, Night\n• Bright interior lighting when you step inside\n\nPress Play.", "Play it");
        }

        private static bool IsUpgraded(string path) => File.Exists(path) && File.ReadAllText(path).Contains("SHYEN BOX Configurator");

        [MenuItem("SHYEN BOX/★ Upgrade Existing Scenes (van, UI, camera, lighting)", priority = 1)]
        public static void UpgradeAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            RenderingSetup.Run(false);
            int mats = UpgradeProjectMaterials();
            HighlightTuning.Apply();
            bool slimmed = RetireResourcesFolder();
            string first = null;
            var done = new List<string>();
            foreach (var path in Scenes)
            {
                if (!File.Exists(path)) continue;
                if (IsUpgraded(path)) { done.Add(Path.GetFileNameWithoutExtension(path) + " (already upgraded)"); first ??= path; continue; }
                Backup(path);
                if (UpgradeScene(path)) { done.Add(Path.GetFileNameWithoutExtension(path)); first ??= path; }
            }
            // SampleScene is the main scene: make it the one that starts.
            var order = EditorBuildSettings.scenes.ToList();
            var main = order.FirstOrDefault(s => s.path == Scenes[0]);
            if (main != null) { order.Remove(main); order.Insert(0, new EditorBuildSettingsScene(main.path, true)); EditorBuildSettings.scenes = order.ToArray(); }

            WebGLSettings.Apply();
            int tex = WebGLSettings.OptimiseSceneTextures(true);
            AssetDatabase.SaveAssets();
            if (first != null) EditorSceneManager.OpenScene(Scenes[0] != null && File.Exists(Scenes[0]) ? Scenes[0] : first);
            EditorUtility.DisplayDialog("SHYEN BOX — upgrade complete",
                "Upgraded scenes: " + string.Join(", ", done) +
                $"\nMaterials rebuilt as AAA URP: {mats}\nTextures compressed for WebGL: {tex}" +
                (slimmed ? "\nRemoved the duplicate van + old shaders from Resources (smaller, faster WebGL)" : "") +
                "\n\nPress Play to see the new configurator.\nOriginal scenes: " + BackupFolder, "Play it");
        }

        private static void Backup(string path)
        {
            RenderingSetup.EnsureFolder(BackupFolder);
            string dest = $"{BackupFolder}/{Path.GetFileNameWithoutExtension(path)}_ORIGINAL.unity";
            if (!File.Exists(dest)) AssetDatabase.CopyAsset(path, dest);
        }

        public static bool UpgradeScene(string path)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var van = FindVan();
            if (van == null) { Debug.LogWarning("[SHYEN BOX] No vehicle found in " + path); return false; }

            try
            {
                EditorUtility.DisplayProgressBar("SHYEN BOX", "Upgrading " + scene.name + "…", 0.1f);
                // The van is an instance of the model file; unpack it so its parts can be re-parented and edited.
                var outer = PrefabUtility.GetOutermostPrefabInstanceRoot(van);
                if (outer != null) PrefabUtility.UnpackPrefabInstance(outer, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                RetireLegacy(van);

                // ---- The van becomes a VehicleRig, aligned so its front is the rig's +Z.
                var fwd = VehicleImportWizard.DetectForward(van.transform, VehicleImportWizard.ForwardAxis.Auto);
                var wb = VehicleRig.CalculateWorldBounds(van.transform);
                var rigGo = new GameObject("SHYEN BOX Nomad");
                rigGo.transform.SetPositionAndRotation(new Vector3(wb.center.x, wb.min.y, wb.center.z), Quaternion.LookRotation(fwd, Vector3.up));
                van.transform.SetParent(rigGo.transform, true);
                var rig = rigGo.AddComponent<VehicleRig>();

                string folder = $"{RenderingSetup.Root}/Generated/{scene.name} Van";
                RenderingSetup.EnsureFolder(folder + "/Materials");
                RenderingSetup.EnsureFolder(folder + "/Textures");
                var converter = new MaterialConverter
                {
                    materialFolder = folder + "/Materials",
                    textureFolder = folder + "/Textures",
                    gltf = GltfMaterialInfo.Read(GlbPath(van))
                };
                EditorUtility.DisplayProgressBar("SHYEN BOX", "Converting van materials…", 0.3f);
                VehicleImportWizard.BuildMaterialSlots(van, rig, converter, true);

                EditorUtility.DisplayProgressBar("SHYEN BOX", "Doors, lights, hotspots…", 0.7f);
                var groups = VehicleImportWizard.BuildPartGroups(VehicleImportWizard.FindPartContainer(van.transform), rig);
                var lb = VehicleRig.CalculateLocalBounds(rigGo.transform);
                VehicleImportWizard.SetupDoors(rigGo.transform, lb, groups);
                VehicleImportWizard.AddLights(rig, lb);
                rig.GenerateDefaultViewpoints(true);
                VehicleImportWizard.AddHotspots(rig, groups);

                string defPath = $"{folder}/{scene.name} Van Definition.asset";
                var def = AssetDatabase.LoadAssetAtPath<VehicleDefinition>(defPath);
                if (def == null) { def = ScriptableObject.CreateInstance<VehicleDefinition>(); AssetDatabase.CreateAsset(def, defPath); }
                def.vehicleId = Slug.Make(scene.name + "-nomad");
                def.displayName = "SHYEN BOX Nomad";
                def.manufacturer = "SHYEN BOX";
                def.tagline = "Your home. Anywhere.";
                def.basePrice = 64900f;
                def.currencySymbol = "$";
                def.prefab = null; // lives in the scene
                def.defaultViewpoint = "front34";
                OptionCatalog.Generate(def, rig, groups.Keys.ToList());
                EditorUtility.SetDirty(def);
                AssetDatabase.SaveAssets();

                // ---- Everything else in the scene with geometry is the original garage set.
                var legacyEnv = GatherEnvironment(scene, rigGo);

                EditorUtility.DisplayProgressBar("SHYEN BOX", "Studio, camera, UI…", 0.85f);
                ShowroomBuilder.Build(def, null, rig, legacyEnv);
                EditorUtility.DisplayProgressBar("SHYEN BOX", "SHYEN BOX makeover…", 0.95f);
                VehicleMakeover.Apply(rig, def);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return true;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        // ------------------------------------------------------------------ project-wide

        /// <summary>Every material still on a Built-in / GLTFUtility / broken shader becomes a tuned URP Lit (paint: clear coat) material, in place.</summary>
        public static int UpgradeProjectMaterials()
        {
            var converter = new MaterialConverter
            {
                materialFolder = RenderingSetup.Root + "/Generated/_Upgrade",
                textureFolder = RenderingSetup.Root + "/Generated/Textures",
                upgradeInPlace = true
            };
            RenderingSetup.EnsureFolder(converter.materialFolder);
            RenderingSetup.EnsureFolder(converter.textureFolder);
            int count = 0;
            var guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!p.EndsWith(".mat") || p.StartsWith(RenderingSetup.Root) || p.Contains("TextMesh Pro") || p.Contains("GLTFUtility")) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m == null || IsModernShader(m.shader)) continue;
                EditorUtility.DisplayProgressBar("SHYEN BOX", "Upgrading material " + m.name, i / (float)guids.Length);
                try { converter.Convert(m, ""); count++; }
                catch (System.Exception e) { Debug.LogWarning($"[SHYEN BOX] Could not upgrade {p}: {e.Message}"); }
            }
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
            return count;
        }

        private static bool IsModernShader(Shader s)
        {
            if (s == null) return false;
            string n = s.name;
            if (n == "Hidden/InternalErrorShader") return false;
            return n.StartsWith("Universal Render Pipeline/") || n.StartsWith("Skybox/") || n.StartsWith("TextMeshPro") ||
                   n.StartsWith("UI/") || n.StartsWith("Sprites/") || n.StartsWith("Hidden/") || n.StartsWith("GUI/");
        }

        /// <summary>
        /// Everything in a Resources folder ships in the build whether used or not. The old project kept a second full
        /// copy of the van, a 3 MB lightmap and Built-in shaders there — only the retired BBV controller loaded them.
        /// </summary>
        private static bool RetireResourcesFolder()
        {
            const string res = "Assets/Resources";
            if (!AssetDatabase.IsValidFolder(res)) return false;
            RenderingSetup.EnsureFolder("Assets/Legacy");
            string err = AssetDatabase.MoveAsset(res, "Assets/Legacy/Old Resources (not in build)");
            if (!string.IsNullOrEmpty(err)) { Debug.LogWarning("[SHYEN BOX] " + err); return false; }
            return true;
        }

        // ------------------------------------------------------------------ helpers

        private static GameObject FindVan()
        {
            // Prefer the hierarchy built from the van model files.
            GameObject best = null;
            int bestCount = 0;
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                int n = root.GetComponentsInChildren<MeshFilter>(true).Count(f => f.sharedMesh != null && IsVanAsset(AssetDatabase.GetAssetPath(f.sharedMesh)));
                if (n > bestCount) { bestCount = n; best = root; }
            }
            if (best == null) return VehicleImportWizard.GuessSceneVehicle();
            // Narrow down to the smallest child that still holds (almost) all van meshes.
            var t = best.transform;
            while (true)
            {
                Transform next = null;
                foreach (Transform c in t)
                {
                    int n = c.GetComponentsInChildren<MeshFilter>(true).Count(f => f.sharedMesh != null && IsVanAsset(AssetDatabase.GetAssetPath(f.sharedMesh)));
                    if (n >= bestCount * 0.95f) { next = c; break; }
                }
                if (next == null) break;
                t = next;
            }
            return t.gameObject;
        }

        private static bool IsVanAsset(string p) =>
            !string.IsNullOrEmpty(p) && (p.EndsWith(".glb") || p.EndsWith(".gltf") || p.Contains("30-08-24") || p.StartsWith("Assets/Mesh/"));

        private static string GlbPath(GameObject van)
        {
            foreach (var mf in van.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var p = AssetDatabase.GetAssetPath(mf.sharedMesh);
                if (p.EndsWith(".glb") || p.EndsWith(".gltf")) return p;
            }
            return File.Exists("Assets/30-08-24.glb") ? "Assets/30-08-24.glb" : null;
        }

        /// <summary>Switches off the old BBV UI, cameras, controllers and BiRP image effects (they stay in the scene, disabled).</summary>
        private static void RetireLegacy(GameObject van)
        {
            var scene = EditorSceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var c in root.GetComponentsInChildren<Canvas>(true))
                    if (c.isRootCanvas && !c.transform.IsChildOf(van.transform)) c.gameObject.SetActive(false);
                foreach (var es in root.GetComponentsInChildren<EventSystem>(true)) es.gameObject.SetActive(false);
                foreach (var cam in root.GetComponentsInChildren<Camera>(true))
                {
                    if (cam.GetComponentsInChildren<Renderer>(true).Length > 0 || cam.transform.IsChildOf(van.transform)) { cam.enabled = false; var al = cam.GetComponent<AudioListener>(); if (al) al.enabled = false; }
                    else cam.gameObject.SetActive(false);
                    cam.tag = "Untagged";
                }
                foreach (var l in root.GetComponentsInChildren<Light>(true))
                    if (l.type == LightType.Directional) l.gameObject.SetActive(false);
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    string asm = mb.GetType().Assembly.GetName().Name;
                    if (!asm.StartsWith("Assembly-CSharp")) continue;
                    string type = mb.GetType().Name;
                    // Old door script rotates the door's parent every frame — remove so the new doors can animate.
                    mb.enabled = false;
                    if (type == "DoorHandle" || type == "Move")
                    {
                        if (PrefabUtility.IsPartOfPrefabInstance(mb)) PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(mb), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                        Object.DestroyImmediate(mb);
                    }
                }
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            }
        }

        private static Transform GatherEnvironment(UnityEngine.SceneManagement.Scene scene, GameObject rig)
        {
            var roots = scene.GetRootGameObjects()
                .Where(r => r != rig && r.activeSelf && r.GetComponentsInChildren<Renderer>(true).Length > 0 && r.GetComponentInChildren<Canvas>(true) == null)
                .ToList();
            if (roots.Count == 0) return null;
            var env = new GameObject("Garage").transform;
            foreach (var r in roots) r.transform.SetParent(env, true);
            return env;
        }
    }
}
