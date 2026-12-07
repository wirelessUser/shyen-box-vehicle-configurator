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
using AppFanMedia.ShyenBox.Configurator.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>
    /// Builds the complete SHYEN BOX showroom scene: branded 3D studio (turntable with light ring, cyclorama,
    /// light blades, 3D logo), four lighting moods, reflection capture, post-processing, cinematic camera,
    /// and every configurator system wired together — then adds it to the build.
    /// </summary>
    public static class ShowroomBuilder
    {
        public const string ScenePath = RenderingSetup.Root + "/Scenes/SHYEN BOX Showroom.unity";
        private const string ShowroomFolder = RenderingSetup.SettingsFolder + "/Showroom";

        [MenuItem("SHYEN BOX/3. Build Showroom Scene", priority = 3)]
        public static void BuildMenu()
        {
            var defs = AssetDatabase.FindAssets("t:VehicleDefinition").Select(g => AssetDatabase.LoadAssetAtPath<VehicleDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(d => d != null && d.prefab != null).ToList();
            if (defs.Count == 0)
            {
                EditorUtility.DisplayDialog("SHYEN BOX", "No vehicle definitions with a prefab found.\nRun 2. Vehicle Import Wizard first.", "OK");
                return;
            }
            var selected = Selection.activeObject as VehicleDefinition;
            Build(selected != null ? selected : defs[0], defs);
        }

        public static void Build(VehicleDefinition primary, List<VehicleDefinition> all = null, VehicleRig sceneRig = null, Transform legacyEnvironment = null)
        {
            if (primary == null) return;
            if (sceneRig == null && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (GraphicsSettings.renderPipelineAsset == null) RenderingSetup.Run(false);
            RenderingSetup.EnsureFolder(ShowroomFolder);
            RenderingSetup.EnsureFolder(RenderingSetup.Root + "/Scenes");

            var scene = sceneRig != null ? EditorSceneManager.GetActiveScene() : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lb = sceneRig != null ? VehicleRig.CalculateLocalBounds(sceneRig.transform) : primary.prefab != null ? VehicleRig.CalculateLocalBounds(primary.prefab.transform) : new Bounds(new Vector3(0, 1.2f, 0), new Vector3(2.1f, 2.6f, 5.9f));
            float length = Mathf.Max(lb.size.z, 3f);

            ConfigureLighting();
            var mats = CreateMaterials();

            // ---------------------------------------------------------- Environment
            var env = new GameObject("Environment").transform;
            float tableRadius = length * 0.62f + 0.5f;
            float tableHeight = sceneRig != null ? 0.004f : 0.08f; // in place: the van keeps standing on its own floor
            BuildStudio(env, mats, tableRadius, tableHeight, length);
            BuildOutdoor(env, mats);

            // ---------------------------------------------------------- Lights
            var key = new GameObject("Key Light").AddComponent<Light>();
            key.type = LightType.Directional;
            key.shadows = LightShadows.Soft;
            key.shadowResolution = UnityEngine.Rendering.LightShadowResolution.VeryHigh;
            key.transform.rotation = Quaternion.Euler(48, -35, 0);
            key.gameObject.AddComponent<UniversalAdditionalLightData>();
            var fill = new GameObject("Fill Light").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(20, 150, 0);
            fill.gameObject.AddComponent<UniversalAdditionalLightData>();

            var probeGo = new GameObject("Reflection Probe");
            probeGo.transform.position = new Vector3(0, lb.size.y * 0.5f + tableHeight, 0);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 256;
            probe.hdr = true;
            probe.size = new Vector3(60, 30, 60);
            probe.boxProjection = false;
            probe.importance = 1;
            probe.intensity = 1f;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            // The vehicle itself must not be in its own reflection (it would mirror its interior).
            probe.cullingMask = ~(1 << VehicleLayer);
            EnsureLayerName(VehicleLayer, "Vehicle");

            // ---------------------------------------------------------- Post FX
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(RenderingSetup.VolumePath) ?? RenderingSetup.CreateVolumeProfile();

            // ---------------------------------------------------------- Camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 2000f;
            cam.fieldOfView = 35f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.035f);
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camData.renderShadows = true;
            camData.volumeLayerMask = 1; // Default layer: the global volume
            var orbit = camGo.AddComponent<OrbitCameraController>();
            camGo.transform.position = new Vector3(-length, 1.6f, length * 1.4f);
            camGo.transform.LookAt(new Vector3(0, 1, 0));

            // ---------------------------------------------------------- Systems
            var systems = new GameObject("SHYEN BOX Configurator");
            var spawn = new GameObject("Vehicle Spawn").transform;
            spawn.position = new Vector3(0, tableHeight, 0);

            var envManager = systems.AddComponent<EnvironmentManager>();
            envManager.keyLight = key;
            envManager.fillLight = fill;
            envManager.targetCamera = cam;
            envManager.volume = volume;
            envManager.reflectionProbe = probe;
            envManager.environmentObjects = env;
            envManager.presets = CreatePresets(mats, legacyEnvironment != null);

            var manager = systems.AddComponent<ConfiguratorManager>();
            manager.cameraController = orbit;
            manager.environment = envManager;
            manager.vehicleSpawnPoint = spawn;
            var defs = all ?? new List<VehicleDefinition> { primary };
            if (!defs.Contains(primary)) defs.Insert(0, primary);
            manager.vehicles = sceneRig != null
                ? new List<ConfiguratorManager.VehicleEntry> { new ConfiguratorManager.VehicleEntry { definition = primary, sceneRig = sceneRig } }
                : defs.OrderBy(d => d == primary ? 0 : 1).Select(d => new ConfiguratorManager.VehicleEntry { definition = d }).ToList();

            var quality = systems.AddComponent<QualityManager>();
            var shots = systems.AddComponent<ScreenshotService>();
            shots.captureCamera = cam;
            var showcase = systems.AddComponent<ShowcaseDirector>();
            showcase.manager = manager;
            var ui = systems.AddComponent<ConfiguratorUI>();
            ui.theme = CreateTheme();
            ui.manager = manager;
            ui.screenshots = shots;
            ui.showcase = showcase;
            ui.quality = quality;
            new GameObject(WebBridge.ObjectName).AddComponent<WebBridge>();
            var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));

            // Put the vehicle prefab on its own layer at spawn so the reflection probe skips it.
            systems.AddComponent<VehicleLayerAssigner>().layer = VehicleLayer;

            if (sceneRig != null)
            {
                // Everything above was laid out around the origin in vehicle space: move it onto the vehicle.
                var stage = new GameObject("SHYEN BOX Stage").transform;
                stage.SetPositionAndRotation(sceneRig.transform.position, sceneRig.transform.rotation);
                foreach (var t in new[] { env, key.transform, fill.transform, probeGo.transform, camGo.transform, spawn })
                    t.SetParent(stage, false);
                if (legacyEnvironment != null)
                {
                    legacyEnvironment.name = "Garage";
                    legacyEnvironment.SetParent(env, true);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AddToBuild(scene.path);
                Selection.activeGameObject = systems;
                return;
            }
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild(ScenePath);
            Selection.activeGameObject = systems;
            Debug.Log($"[SHYEN BOX] Showroom built: {ScenePath}. Press Play.");
            EditorUtility.DisplayDialog("SHYEN BOX", "The showroom scene is ready and set as the first scene in the build.\n\nPress Play to try the configurator.", "Let's go");
        }

        /// <summary>Rebuilds the outdoor road set and every lighting mood in an existing configurator scene.</summary>
        public static void RefreshEnvironment(EnvironmentManager em)
        {
            if (em == null || em.environmentObjects == null) return;
            var env = em.environmentObjects;
            foreach (var n in new[] { "Outdoor", "Street Lights", "Clouds", "Mountains" })
            {
                var old = env.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var mats = CreateMaterials();
            BuildOutdoor(env, mats);
            em.presets = CreatePresets(mats, env.Find("Garage") != null);
            // Distant mountains and clouds need a longer view distance.
            if (em.targetCamera != null) em.targetCamera.farClipPlane = 2000f;
            if (em.reflectionProbe != null) em.reflectionProbe.farClipPlane = 2000f;
            foreach (var tmp in env.GetComponentsInChildren<TMPro.TextMeshPro>(true))
            {
                if (tmp.name == "3D Title") AddBrand(tmp.gameObject, BrandText.Role.BrandName);
                else if (tmp.name == "3D Subtitle") AddBrand(tmp.gameObject, BrandText.Role.Subtitle);
                else if (tmp.text == "SB") AddBrand(tmp.gameObject, BrandText.Role.Monogram);
            }
            EditorUtility.SetDirty(em);
        }

        public const int VehicleLayer = 8;

        // ================================================================== Studio set

        private class Mats
        {
            public Material floor, turntable, ringGlow, backdrop, softbox, blade, bladeAmber, outdoorGround, title, titleSub;
            public Material skyDay, skySunset, skyNight, skyHdriDay, skyHdriGolden, skyHdriBlue;
        }

        private static Mats CreateMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Material M(string name, Shader shader, Color color, float metallic = 0, float smooth = 0.5f)
            {
                string path = $"{ShowroomFolder}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
                m.shader = shader;
                m.SetColor("_BaseColor", color);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                return m;
            }
            var amber = new Color(1f, 0.45f, 0.08f);
            var mats = new Mats
            {
                floor = M("SB_Floor_Gloss", lit, new Color(0.035f, 0.036f, 0.04f), 0f, 0.86f),
                turntable = M("SB_Turntable_Brushed", lit, new Color(0.11f, 0.115f, 0.12f), 0.85f, 0.62f),
                ringGlow = M("SB_Ring_Glow", unlit, amber * 3f),
                backdrop = M("SB_Cyclorama", lit, new Color(0.055f, 0.057f, 0.064f), 0f, 0.25f),
                softbox = M("SB_Softbox", unlit, new Color(1.6f, 1.58f, 1.52f)),
                blade = M("SB_LightBlade_White", unlit, new Color(1.4f, 1.4f, 1.45f)),
                bladeAmber = M("SB_LightBlade_Amber", unlit, amber * 2.2f),
                outdoorGround = M("SB_Ground_Asphalt", lit, new Color(0.16f, 0.16f, 0.165f), 0f, 0.35f),
            };

            var sky = Shader.Find("Skybox/Procedural");
            Material Sky(string name, Color tint, Color ground, float exposure, float atmosphere, float sunSize)
            {
                var m = M(name, sky, Color.white);
                m.SetColor("_SkyTint", tint);
                m.SetColor("_GroundColor", ground);
                m.SetFloat("_Exposure", exposure);
                m.SetFloat("_AtmosphereThickness", atmosphere);
                m.SetFloat("_SunSize", sunSize);
                m.SetFloat("_SunSizeConvergence", 6f);
                return m;
            }
            mats.skyDay = Sky("SB_Sky_Daylight", new Color(0.45f, 0.55f, 0.7f), new Color(0.32f, 0.3f, 0.28f), 1.25f, 0.9f, 0.035f);
            mats.skySunset = Sky("SB_Sky_GoldenHour", new Color(0.7f, 0.45f, 0.35f), new Color(0.25f, 0.18f, 0.14f), 1.1f, 1.6f, 0.05f);
            mats.skyHdriDay = HdriSky("SB_Sky_Photo_Day", "SB_Sky_HDRI_GoldenHour", RoadSunAzimuth, 1.05f, new Color(0.5f, 0.5f, 0.5f));
            mats.skyHdriGolden = HdriSky("SB_Sky_Photo_Golden", "SB_Sky_HDRI_GoldenHour", GoldenSunAzimuth, 0.95f, new Color(0.56f, 0.49f, 0.42f));
            mats.skyHdriBlue = HdriSky("SB_Sky_Photo_BlueHour", "SB_Sky_HDRI_BlueHour", BlueSunAzimuth, 1.0f, new Color(0.48f, 0.5f, 0.54f));
            mats.skyNight = Sky("SB_Sky_Night", new Color(0.12f, 0.15f, 0.3f), new Color(0.03f, 0.03f, 0.04f), 0.12f, 0.6f, 0.0f);

            // 3D title material: TMP SDF with an HDR face colour so bloom makes it glow.
            var tmpFont = TMP_Settings.defaultFontAsset;
            if (tmpFont != null)
            {
                string titlePath = $"{ShowroomFolder}/SB_Title_Glow.mat";
                var title = AssetDatabase.LoadAssetAtPath<Material>(titlePath);
                if (title == null) { title = new Material(tmpFont.material); AssetDatabase.CreateAsset(title, titlePath); }
                title.SetColor("_FaceColor", new Color(1.5f, 1.5f, 1.5f, 1f));
                mats.title = title;
                string subPath = $"{ShowroomFolder}/SB_Title_Sub.mat";
                var sub = AssetDatabase.LoadAssetAtPath<Material>(subPath);
                if (sub == null) { sub = new Material(tmpFont.material); AssetDatabase.CreateAsset(sub, subPath); }
                sub.SetColor("_FaceColor", new Color(0.75f, 0.76f, 0.8f, 1f));
                mats.titleSub = sub;
            }
            AssetDatabase.SaveAssets();
            return mats;
        }

        private static void BuildStudio(Transform env, Mats m, float tableRadius, float tableHeight, float length)
        {
            var studio = new GameObject("Studio").transform;
            studio.SetParent(env, false);
            var meshes = MeshAssets();

            // Glossy infinity floor.
            Part("Floor", studio, meshes.disc, m.floor, new Vector3(0, 0, 0), Vector3.one * 40f);

            // Turntable with chamfered brushed-metal plinth and a glowing light ring.
            Part("Turntable", studio, meshes.cylinder, m.turntable, new Vector3(0, tableHeight * 0.5f, 0), new Vector3(tableRadius, tableHeight * 0.5f, tableRadius));
            Part("Light Ring", studio, meshes.ring, m.ringGlow, new Vector3(0, 0.004f, 0), Vector3.one * (tableRadius + 0.1f));
            Part("Light Ring Inner", studio, meshes.thinRing, m.ringGlow, new Vector3(0, tableHeight + 0.002f, 0), Vector3.one * (tableRadius * 0.97f));

            // Curved cyclorama backdrop behind the vehicle.
            var cyc = Part("Cyclorama", studio, meshes.cyclorama, m.backdrop, new Vector3(0, 0, 0), new Vector3(16f, 8f, 16f));
            cyc.transform.rotation = Quaternion.Euler(0, 180f, 0);

            // Overhead softboxes: the long highlights you see sweep across the paint.
            for (int i = -1; i <= 1; i++)
            {
                var sb = Part("Softbox " + (i + 2), studio, meshes.quad, m.softbox, new Vector3(i * 2.6f, 6.2f, 0), new Vector3(1.4f, 1f, length * 1.6f));
                sb.transform.rotation = Quaternion.Euler(90, 0, 0);
                sb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // Side strip lights for rim highlights.
            for (int s = -1; s <= 1; s += 2)
            {
                var strip = Part(s < 0 ? "Strip L" : "Strip R", studio, meshes.quad, m.softbox, new Vector3(s * 7.5f, 2.2f, 0), new Vector3(0.35f, 1f, length * 1.8f));
                strip.transform.rotation = Quaternion.Euler(0, 0, s * -90f) * Quaternion.Euler(90, 0, 0);
                strip.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Light blades: vertical sculptural light bars on the backdrop.
            float[] xs = { -9f, -6.5f, 6.5f, 9f };
            for (int i = 0; i < xs.Length; i++)
            {
                bool amber = i == 1 || i == 2;
                var blade = Part("Light Blade " + (i + 1), studio, meshes.cube, amber ? m.bladeAmber : m.blade,
                    new Vector3(xs[i], 2.6f, -10.5f + Mathf.Abs(xs[i]) * 0.35f), new Vector3(0.08f, 5.2f, 0.08f));
                blade.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // 3D brand title on the backdrop.
            if (m.title != null)
            {
                var title = Title3D(studio, "SHYEN <color=#FF8A1F>BOX</color>", m.title, new Vector3(0, 4.3f, -12.4f), 3.2f, 18f);
                title.name = "3D Title";
                AddBrand(title, BrandText.Role.BrandName);
                var sub = Title3D(studio, "VEHICLE  STUDIO", m.titleSub, new Vector3(0, 3.1f, -12.4f), 0.7f, 40f);
                sub.name = "3D Subtitle";
                AddBrand(sub, BrandText.Role.Subtitle);

                // Logo totem: a monolith with the stacked brand mark.
                var totem = Part("Brand Totem", studio, meshes.cube, m.turntable, new Vector3(-tableRadius - 2.2f, 1.25f, -tableRadius * 0.4f), new Vector3(0.9f, 2.5f, 0.9f));
                totem.transform.rotation = Quaternion.Euler(0, 30f, 0);
                var mark = Title3D(totem.transform, "SB", m.title, new Vector3(0, 0.25f, 0.56f), 0.5f, 0f);
                mark.transform.localScale = new Vector3(1f / 0.9f, 1f / 2.5f, 1f / 0.9f);
                mark.transform.localRotation = Quaternion.Euler(0, 180, 0);
                AddBrand(mark, BrandText.Role.Monogram);
                var cap = Part("Totem Light", totem.transform, meshes.cube, m.bladeAmber, new Vector3(0, 0.51f, 0), new Vector3(1.02f, 0.01f, 1.02f));
                cap.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void BuildOutdoor(Transform env, Mats m)
        {
            var outdoor = new GameObject("Outdoor").transform;
            outdoor.SetParent(env, false);
            var lights = new GameObject("Street Lights").transform;
            lights.SetParent(env, false);
            var mountains = new GameObject("Mountains").transform;
            mountains.SetParent(env, false);
            // Photographic skies bring their own clouds and distant mountains; the modelled ranges are only used at night.
            RoadEnvironment.Build(outdoor, lights, null, mountains);
            outdoor.gameObject.SetActive(false);
            lights.gameObject.SetActive(false);
            mountains.gameObject.SetActive(false);
        }

        public static void AddBrand(GameObject go, BrandText.Role role, string custom = null)
        {
            var b = go.GetComponent<BrandText>(); if (b == null) b = go.AddComponent<BrandText>();
            b.theme = CreateTheme();
            b.role = role;
            b.customText = custom;
            b.Refresh();
        }

        private static GameObject Title3D(Transform parent, string text, Material mat, Vector3 position, float size, float spacing)
        {
            var go = new GameObject("Title");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var t = go.AddComponent<TextMeshPro>();
            t.text = text;
            t.fontSize = size * 10f;
            t.characterSpacing = spacing;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.fontStyle = FontStyles.Bold;
            if (mat != null) t.fontSharedMaterial = mat;
            t.rectTransform.sizeDelta = new Vector2(40, 6);
            return go;
        }

        private static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 position, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            return go;
        }

        // ================================================================== Procedural meshes

        private class MeshSet { public Mesh disc, cylinder, ring, thinRing, cyclorama, quad, cube; }

        private static MeshSet MeshAssets()
        {
            string path = ShowroomFolder + "/SB_ShowroomMeshes.asset";
            var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(x => x.name);
            Mesh Get(string name, System.Func<Mesh> make)
            {
                if (existing.TryGetValue(name, out var mesh)) return mesh;
                mesh = make();
                mesh.name = name;
                if (!System.IO.File.Exists(path)) AssetDatabase.CreateAsset(mesh, path);
                else AssetDatabase.AddObjectToAsset(mesh, path);
                existing[name] = mesh;
                return mesh;
            }
            var set = new MeshSet
            {
                disc = Get("Disc", () => Disc(96)),
                cylinder = Get("Cylinder", () => Cylinder(96)),
                ring = Get("Ring", () => Ring(0.985f, 1f, 128)),
                thinRing = Get("ThinRing", () => Ring(0.99f, 1f, 128)),
                cyclorama = Get("Cyclorama", () => Cyclorama(64, 12)),
                quad = Get("Quad", Quad),
                cube = Get("Cube", () => Resources.GetBuiltinResource<Mesh>("Cube.fbx") is Mesh c ? Object.Instantiate(c) : Quad())
            };
            AssetDatabase.SaveAssets();
            return set;
        }

        private static Mesh Disc(int seg)
        {
            var v = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
                uv.Add(new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f));
                if (i > 0) tri.AddRange(new[] { 0, i + 1, i });
            }
            return Finish(v, uv, tri);
        }

        private static Mesh Ring(float inner, float outer, int seg)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * inner); v.Add(d * outer);
                uv.Add(new Vector2(i / (float)seg, 0)); uv.Add(new Vector2(i / (float)seg, 1));
                if (i > 0)
                {
                    int b = i * 2;
                    tri.AddRange(new[] { b - 2, b, b - 1, b - 1, b, b + 1 });
                }
            }
            return Finish(v, uv, tri);
        }

        /// <summary>Unit cylinder (radius 1, height 2) with a soft bevel on the top edge.</summary>
        private static Mesh Cylinder(int seg)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            float[] rings = { -1f, 0.85f, 1f };
            float[] radii = { 1f, 1f, 0.985f };
            for (int r = 0; r < rings.Length; r++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(a) * radii[r], rings[r], Mathf.Sin(a) * radii[r]));
                    uv.Add(new Vector2(i / (float)seg, r / 2f));
                }
            int row = seg + 1;
            for (int r = 0; r < rings.Length - 1; r++)
                for (int i = 0; i < seg; i++)
                {
                    int a = r * row + i, b = a + row;
                    tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            // top cap
            int center = v.Count;
            v.Add(new Vector3(0, 1, 0)); uv.Add(new Vector2(0.5f, 0.5f));
            int top = (rings.Length - 1) * row;
            for (int i = 0; i < seg; i++) tri.AddRange(new[] { center, top + i + 1, top + i });
            return Finish(v, uv, tri);
        }

        /// <summary>Half-cylinder wall that curves into the floor (an infinity cove), facing inward.</summary>
        private static Mesh Cyclorama(int seg, int curveSeg)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            // Profile: floor lip curving up into a vertical wall (radius 1 → wall at r=1, height 1).
            var profile = new List<Vector2>();
            const float cove = 0.22f;
            for (int i = 0; i <= curveSeg; i++)
            {
                float t = i / (float)curveSeg * Mathf.PI * 0.5f;
                profile.Add(new Vector2(1f - cove + Mathf.Sin(t) * cove, cove - Mathf.Cos(t) * cove));
            }
            profile.Add(new Vector2(1f, 1f));
            for (int s = 0; s <= seg; s++)
            {
                float a = Mathf.Lerp(-100f, 100f, s / (float)seg) * Mathf.Deg2Rad;
                for (int p = 0; p < profile.Count; p++)
                {
                    v.Add(new Vector3(Mathf.Sin(a) * profile[p].x, profile[p].y, Mathf.Cos(a) * profile[p].x));
                    uv.Add(new Vector2(s / (float)seg, p / (float)(profile.Count - 1)));
                }
            }
            int n = profile.Count;
            for (int s = 0; s < seg; s++)
                for (int p = 0; p < n - 1; p++)
                {
                    int a = s * n + p, b = a + n;
                    tri.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            return Finish(v, uv, tri);
        }

        private static Mesh Quad()
        {
            var v = new List<Vector3> { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
            var uv = new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            var tri = new List<int> { 0, 2, 1, 2, 3, 1, 0, 1, 2, 2, 1, 3 }; // double-sided
            return Finish(v, uv, tri);
        }

        private static Mesh Finish(List<Vector3> v, List<Vector2> uv, List<int> tri)
        {
            var m = new Mesh();
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        // ================================================================== Environment presets

        // Photographic skies (equirectangular, sun at longitude 0). Azimuth = where the sun appears around the vehicle
        // (degrees, atan2(z, x) in vehicle space; +Z = vehicle front).
        private const float RoadSunAzimuth = 55f, GoldenSunAzimuth = 125f, BlueSunAzimuth = -60f;

        private static Material HdriSky(string name, string texName, float sunAzimuth, float exposure, Color tint)
        {
            string texPath = $"{RenderingSetup.SettingsFolder}/Road/Sky/{texName}.png";
            var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti == null) return null;
            if (ti.mipmapEnabled || ti.maxTextureSize != 4096 || ti.wrapModeV != TextureWrapMode.Clamp)
            {
                ti.mipmapEnabled = false;          // no seam / blur on the panorama
                ti.maxTextureSize = 4096;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.sRGBTexture = true;
                WebGLSettings.ApplyWebTextureOverride(ti, false);
                ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            string path = $"{ShowroomFolder}/{name}.mat";
            var shader = Shader.Find("Skybox/Panoramic");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_Mapping", 1f);
            m.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
            m.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            m.SetFloat("_ImageType", 0f);
            m.SetFloat("_MirrorOnBack", 0f);
            m.SetFloat("_Layout", 0f);
            m.SetFloat("_Exposure", exposure);
            m.SetColor("_Tint", tint);
            // Skybox/Panoramic rotates the sky geometry by _Rotation about Y (atan2(z,x) grows by _Rotation); the photo's
            // sun sits at u = 0.5 = +X, so rotating by the azimuth puts it exactly where the directional light comes from.
            m.SetFloat("_Rotation", Mathf.Repeat(sunAzimuth, 360f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Directional-light rotation for a sun at the given azimuth/elevation (vehicle space).</summary>
        private static Vector3 SunEuler(float azimuth, float elevation)
        {
            float a = azimuth * Mathf.Deg2Rad, e = elevation * Mathf.Deg2Rad;
            var toSun = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e));
            return Quaternion.LookRotation(-toSun).eulerAngles;
        }

        private static List<EnvironmentPreset> CreatePresets(Mats m, bool garage = false)
        {
            string folder = RenderingSetup.SettingsFolder + "/Environments";
            RenderingSetup.EnsureFolder(folder);
            EnvironmentPreset P(string name)
            {
                string path = $"{folder}/{name}.asset";
                var p = AssetDatabase.LoadAssetAtPath<EnvironmentPreset>(path);
                if (p == null) { p = ScriptableObject.CreateInstance<EnvironmentPreset>(); AssetDatabase.CreateAsset(p, path); }
                p.displayName = name;
                return p;
            }

            var studio = P("Studio");
            studio.skybox = null;
            studio.cameraBackground = new Color(0.025f, 0.025f, 0.03f);
            studio.ambientMode = AmbientMode.Trilight;
            studio.ambientSky = new Color(0.42f, 0.43f, 0.47f);
            studio.ambientEquator = new Color(0.2f, 0.2f, 0.22f);
            studio.ambientGround = new Color(0.05f, 0.05f, 0.055f);
            studio.reflectionIntensity = 0.7f;
            studio.sunColor = new Color(1f, 0.97f, 0.93f);
            studio.sunIntensity = 1.25f;
            studio.sunEuler = new Vector3(62, -30, 0);
            studio.fillColor = new Color(0.7f, 0.8f, 1f);
            studio.fillIntensity = 0.45f;
            studio.exposure = 0f;
            studio.bloomIntensity = 0.2f;
            studio.activeObjectNames = new[] { "Studio" };

            var day = P("Daylight");
            day.displayName = "Open Road";
            day.skybox = m.skyHdriDay != null ? m.skyHdriDay : m.skyDay;
            day.ambientMode = AmbientMode.Skybox;   // light and reflections come from the real (photographed) sky
            day.ambientSky = new Color(0.62f, 0.7f, 0.85f);
            day.ambientEquator = new Color(0.45f, 0.45f, 0.43f);
            day.ambientGround = new Color(0.2f, 0.19f, 0.17f);
            day.reflectionIntensity = 0.8f;
            day.sunColor = new Color(1f, 0.93f, 0.84f);
            day.sunIntensity = 2.3f;
            day.sunEuler = SunEuler(RoadSunAzimuth, 24f);
            day.sunShadows = LightShadows.Soft;
            day.shadowStrength = 0.9f;
            day.fillColor = new Color(0.6f, 0.72f, 1f);
            day.fillIntensity = 0.15f;
            day.fog = true;
            day.fogColor = new Color(0.66f, 0.74f, 0.84f);
            day.fogStart = 60; day.fogEnd = 640;
            day.exposure = -0.15f;
            day.contrast = 4f;
            day.temperature = 0f;
            day.vignette = 0.18f;
            day.bloomIntensity = 0.15f;
            day.shadowDistance = 110f;
            day.activeObjectNames = new[] { "Outdoor" };

            var sunset = P("Golden Hour");
            sunset.displayName = "Golden Hour Road";
            sunset.skybox = m.skyHdriGolden != null ? m.skyHdriGolden : m.skySunset;
            sunset.ambientMode = AmbientMode.Skybox;
            sunset.ambientSky = new Color(0.55f, 0.45f, 0.45f);
            sunset.ambientEquator = new Color(0.45f, 0.3f, 0.22f);
            sunset.ambientGround = new Color(0.12f, 0.09f, 0.07f);
            sunset.reflectionIntensity = 0.8f;
            sunset.sunColor = new Color(1f, 0.66f, 0.38f);
            sunset.sunIntensity = 2.2f;
            sunset.sunEuler = SunEuler(GoldenSunAzimuth, 11f);
            sunset.sunShadows = LightShadows.Soft;
            sunset.shadowStrength = 0.85f;
            sunset.fillColor = new Color(0.45f, 0.55f, 0.9f);
            sunset.fillIntensity = 0.2f;
            sunset.fog = true;
            sunset.fogColor = new Color(0.78f, 0.66f, 0.56f);
            sunset.fogStart = 50; sunset.fogEnd = 600;
            sunset.saturation = 6f;
            sunset.contrast = 6f;
            sunset.temperature = 22f;
            sunset.vignette = 0.24f;
            sunset.bloomIntensity = 0.3f;
            sunset.shadowDistance = 110f;
            sunset.activeObjectNames = new[] { "Outdoor" };

            var blue = P("Blue Hour Road");
            blue.skybox = m.skyHdriBlue != null ? m.skyHdriBlue : m.skySunset;
            blue.ambientMode = AmbientMode.Skybox;
            blue.reflectionIntensity = 0.75f;
            blue.sunColor = new Color(1f, 0.78f, 0.6f);
            blue.sunIntensity = 1.1f;
            blue.sunEuler = SunEuler(BlueSunAzimuth, 8f);
            blue.sunShadows = LightShadows.Soft;
            blue.shadowStrength = 0.6f;
            blue.fillColor = new Color(0.55f, 0.65f, 1f);
            blue.fillIntensity = 0.25f;
            blue.fog = true;
            blue.fogColor = new Color(0.42f, 0.5f, 0.64f);
            blue.fogStart = 40; blue.fogEnd = 560;
            blue.exposure = 0.25f;
            blue.contrast = 6f;
            blue.temperature = -12f;
            blue.vignette = 0.26f;
            blue.bloomIntensity = 0.45f;
            blue.shadowDistance = 90f;
            blue.vehicleLightsOn = true;
            blue.activeObjectNames = new[] { "Outdoor", "Street Lights" };

            var night = P("Night");
            night.displayName = "Night Studio";
            night.skybox = m.skyNight;
            night.ambientMode = AmbientMode.Trilight;
            night.reflectionIntensity = 0.65f;
            night.ambientSky = new Color(0.08f, 0.1f, 0.18f);
            night.ambientEquator = new Color(0.05f, 0.05f, 0.08f);
            night.ambientGround = new Color(0.02f, 0.02f, 0.025f);
            night.sunColor = new Color(0.55f, 0.65f, 1f);
            night.sunIntensity = 0.35f;
            night.sunEuler = new Vector3(35, 120, 0);
            night.fillColor = new Color(1f, 0.6f, 0.3f);
            night.fillIntensity = 0.12f;
            night.exposure = 0.4f;
            night.bloomIntensity = 0.55f;
            night.vehicleLightsOn = true;
            night.activeObjectNames = new[] { "Studio" };

            var nightRoad = P("Night Road");
            nightRoad.skybox = m.skyNight;
            nightRoad.ambientMode = AmbientMode.Trilight;
            nightRoad.ambientSky = new Color(0.07f, 0.09f, 0.16f);
            nightRoad.ambientEquator = new Color(0.05f, 0.05f, 0.07f);
            nightRoad.ambientGround = new Color(0.02f, 0.02f, 0.02f);
            nightRoad.reflectionIntensity = 0.6f;
            nightRoad.sunColor = new Color(0.5f, 0.6f, 1f);   // moonlight
            nightRoad.sunIntensity = 0.28f;
            nightRoad.sunEuler = new Vector3(40, 140, 0);
            nightRoad.fillColor = new Color(1f, 0.65f, 0.35f);
            nightRoad.fillIntensity = 0.08f;
            nightRoad.fog = true;
            nightRoad.fogColor = new Color(0.04f, 0.05f, 0.08f);
            nightRoad.fogStart = 40; nightRoad.fogEnd = 420;
            nightRoad.exposure = 0.45f;
            nightRoad.bloomIntensity = 0.6f;
            nightRoad.vehicleLightsOn = true;
            nightRoad.shadowDistance = 60f;
            nightRoad.vignette = 0.3f;
            nightRoad.activeObjectNames = new[] { "Outdoor", "Street Lights", "Mountains" };

            var list = new List<EnvironmentPreset> { studio, day, sunset, blue, nightRoad, night };
            if (garage)
            {
                // The project's original garage set, relit with the AAA pipeline.
                var g = P("Garage");
                g.skybox = null;
                g.cameraBackground = new Color(0.02f, 0.02f, 0.025f);
                g.ambientMode = AmbientMode.Trilight;
                g.ambientSky = new Color(0.5f, 0.5f, 0.53f);
                g.ambientEquator = new Color(0.28f, 0.27f, 0.26f);
                g.ambientGround = new Color(0.08f, 0.08f, 0.08f);
                g.reflectionIntensity = 0.75f;
                g.sunColor = new Color(1f, 0.95f, 0.88f);
                g.sunIntensity = 1.3f;
                g.sunEuler = new Vector3(55, -25, 0);
                g.fillColor = new Color(0.7f, 0.8f, 1f);
                g.fillIntensity = 0.4f;
                g.bloomIntensity = 0.2f;
                g.activeObjectNames = new[] { "Garage" };
                list.Insert(0, g);
            }
            foreach (var p in list) EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return list;
        }

        // ================================================================== Theme, lighting, build

        public static ConfiguratorTheme CreateTheme()
        {
            string path = RenderingSetup.SettingsFolder + "/SHYENBOX_Theme.asset";
            var theme = AssetDatabase.LoadAssetAtPath<ConfiguratorTheme>(path);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<ConfiguratorTheme>();
                AssetDatabase.CreateAsset(theme, path);
            }
            if (theme.font == null) theme.font = BrandFont.GetOrCreate();
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            return theme;
        }

        private static void ConfigureLighting()
        {
            string path = RenderingSetup.SettingsFolder + "/SHYENBOX_Lighting.lighting";
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (ls == null)
            {
                ls = new LightingSettings { name = "SHYENBOX_Lighting" };
                AssetDatabase.CreateAsset(ls, path);
            }
            // Fully real-time: every environment switch is instant, nothing to bake, small download.
            ls.bakedGI = false;
            ls.realtimeGI = false;
            ls.autoGenerate = false;
            Lightmapping.lightingSettings = ls;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = 256;
        }

        private static void AddToBuild(string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).Select(s => new EditorBuildSettingsScene(s.path, false)).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureLayerName(int layer, string name)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            if (layers == null || layer >= layers.arraySize) return;
            var p = layers.GetArrayElementAtIndex(layer);
            if (string.IsNullOrEmpty(p.stringValue)) { p.stringValue = name; tagManager.ApplyModifiedPropertiesWithoutUndo(); }
        }
    }
}
