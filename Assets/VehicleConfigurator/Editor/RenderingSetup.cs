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
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>
    /// One-click render setup for a premium look: URP with HDR, MSAA, soft shadows, SSAO, ACES tonemapping,
    /// bloom and colour grading, three valid quality levels, and SHYEN BOX product branding.
    /// </summary>
    public static class RenderingSetup
    {
        public const string Root = "Assets/VehicleConfigurator";
        public const string SettingsFolder = Root + "/Settings";
        public const string RendererPath = SettingsFolder + "/SHYENBOX_Renderer.asset";
        public const string VolumePath = SettingsFolder + "/SHYENBOX_PostFX.asset";

        [MenuItem("SHYEN BOX/1. Setup AAA Rendering (URP)", priority = 1)]
        public static void Run()
        {
            Run(true);
        }

        public static void Run(bool showDialog)
        {
            EnsureFolder(SettingsFolder);
            var renderer = CreateRenderer();
            var low = CreatePipeline("SHYENBOX_URP_Low", renderer, hdr: false, msaa: 2, scale: 0.85f, shadowRes: 1024, soft: false, shadowDistance: 15f, cascades: 1, lights: 4);
            var med = CreatePipeline("SHYENBOX_URP_Medium", renderer, hdr: true, msaa: 2, scale: 1f, shadowRes: 2048, soft: true, shadowDistance: 20f, cascades: 3, lights: 6);
            var high = CreatePipeline("SHYENBOX_URP_High", renderer, hdr: true, msaa: 4, scale: 1f, shadowRes: 4096, soft: true, shadowDistance: 25f, cascades: 4, lights: 8);

            GraphicsSettings.renderPipelineAsset = high;
            ConfigureQualityLevels(low, med, high);
            CreateVolumeProfile();

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "SHYEN BOX";
            PlayerSettings.productName = "SHYEN BOX Configurator";

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string msg = "URP pipeline assets, SSAO, post-processing and quality levels are set up.\n\n" +
                         $"Default pipeline: {high.name}\nQuality levels: Low / Medium / High (High is default on desktop and WebGL).\n" +
                         "Product renamed to 'SHYEN BOX Configurator'.";
            Debug.Log("[SHYEN BOX] " + msg.Replace("\n", " "));
            if (showDialog) EditorUtility.DisplayDialog("SHYEN BOX — Rendering", msg, "Great");
        }

        // ------------------------------------------------------------------ Renderer

        private static UniversalRendererData CreateRenderer()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<UniversalRendererData>();
                // Post-processing resources ship with the URP package.
                var ppd = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                data.postProcessData = ppd;
                AssetDatabase.CreateAsset(data, RendererPath);
            }

            var so = new SerializedObject(data);
            Set(so, "m_RenderingMode", 0); // Forward
            Set(so, "m_DepthPrimingMode", 0);
            so.ApplyModifiedPropertiesWithoutUndo();

            AddSsao(data);
            EditorUtility.SetDirty(data);
            return data;
        }

        private static void AddSsao(UniversalRendererData data)
        {
            if (data.rendererFeatures.Any(f => f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion")) return;
            var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
            if (type == null) { Debug.LogWarning("[SHYEN BOX] SSAO renderer feature not found in this URP version."); return; }

            var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
            feature.name = "ScreenSpaceAmbientOcclusion";
            AssetDatabase.AddObjectToAsset(feature, data);

            var fso = new SerializedObject(feature);
            Set(fso, "m_Settings.Downsample", true);
            Set(fso, "m_Settings.AfterOpaque", false);
            Set(fso, "m_Settings.Source", 1);        // DepthNormals: crisper contact shadows on body panels
            Set(fso, "m_Settings.NormalSamples", 1);  // Medium
            Set(fso, "m_Settings.Intensity", 0.9f);
            Set(fso, "m_Settings.DirectLightingStrength", 0.2f);
            Set(fso, "m_Settings.Radius", 0.3f);
            Set(fso, "m_Settings.SampleCount", 4);
            fso.ApplyModifiedPropertiesWithoutUndo();

            data.rendererFeatures.Add(feature);
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId))
            {
                var dso = new SerializedObject(data);
                var map = dso.FindProperty("m_RendererFeatureMap");
                map.arraySize = data.rendererFeatures.Count;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                dso.ApplyModifiedPropertiesWithoutUndo();
            }
            data.SetDirty();
        }

        // ------------------------------------------------------------------ Pipeline assets

        private static UniversalRenderPipelineAsset CreatePipeline(string name, UniversalRendererData renderer, bool hdr, int msaa, float scale,
            int shadowRes, bool soft, float shadowDistance, int cascades, int lights)
        {
            string path = $"{SettingsFolder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, path);
            }

            var so = new SerializedObject(asset);
            var list = so.FindProperty("m_RendererDataList");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            Set(so, "m_DefaultRendererIndex", 0);
            Set(so, "m_RequireDepthTexture", true);
            Set(so, "m_RequireOpaqueTexture", false);
            Set(so, "m_SupportsHDR", hdr);
            Set(so, "m_MSAA", msaa);
            Set(so, "m_RenderScale", scale);
            Set(so, "m_MainLightRenderingMode", 1);          // per pixel
            Set(so, "m_MainLightShadowsSupported", true);
            Set(so, "m_MainLightShadowmapResolution", shadowRes);
            Set(so, "m_AdditionalLightsRenderingMode", 1);   // per pixel
            Set(so, "m_AdditionalLightsPerObjectLimit", lights);
            Set(so, "m_AdditionalLightShadowsSupported", false);
            Set(so, "m_ReflectionProbeBlending", true);
            Set(so, "m_ReflectionProbeBoxProjection", true);
            Set(so, "m_ShadowDistance", shadowDistance);
            Set(so, "m_ShadowCascadeCount", cascades);
            Set(so, "m_Cascade2Split", 0.2f);
            // Tight first cascade keeps the vehicle's own shadow crisp when outdoor presets stretch the distance.
            so.FindProperty("m_Cascade3Split").vector2Value = new Vector2(0.08f, 0.3f);
            so.FindProperty("m_Cascade4Split").vector3Value = new Vector3(0.06f, 0.18f, 0.45f);
            Set(so, "m_ShadowDepthBias", 0.6f);
            Set(so, "m_ShadowNormalBias", 0.6f);
            Set(so, "m_SoftShadowsSupported", soft);
            Set(so, "m_UseSRPBatcher", true);
            Set(so, "m_SupportsDynamicBatching", false);
            Set(so, "m_MixedLightingSupported", true);
            Set(so, "m_ColorGradingMode", hdr ? 1 : 0);      // HDR grading when HDR is on
            Set(so, "m_ColorGradingLutSize", hdr ? 32 : 16);
            Set(so, "m_UseFastSRGBLinearConversion", false);
            Set(so, "m_ShaderVariantLogLevel", 0);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        // ------------------------------------------------------------------ Quality levels

        private static void ConfigureQualityLevels(params UniversalRenderPipelineAsset[] pipelines)
        {
            var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset").FirstOrDefault();
            if (qs == null) { Debug.LogWarning("[SHYEN BOX] QualitySettings asset not found."); return; }
            var so = new SerializedObject(qs);
            var levels = so.FindProperty("m_QualitySettings");
            string[] names = { "Low", "Medium", "High" };

            // Make exactly three levels: duplicate the last if there are fewer.
            while (levels.arraySize < 3) levels.InsertArrayElementAtIndex(levels.arraySize - 1);
            while (levels.arraySize > 3) levels.DeleteArrayElementAtIndex(levels.arraySize - 1);

            for (int i = 0; i < 3; i++)
            {
                var l = levels.GetArrayElementAtIndex(i);
                l.FindPropertyRelative("name").stringValue = names[i];
                l.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipelines[i];
                SetRel(l, "vSyncCount", 0);          // browsers and the QualityManager pace frames
                SetRel(l, "lodBias", i == 0 ? 1f : 2f);
                SetRel(l, "anisotropicTextures", i == 0 ? 1 : 2);
                SetRel(l, "textureQuality", 0);      // full-resolution mips
                SetRel(l, "realtimeReflectionProbes", true);
                SetRel(l, "billboardsFaceCameraPosition", true);
                SetRel(l, "softParticles", false);
                SetRel(l, "skinWeights", 4);
            }

            var perPlatform = so.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < perPlatform.arraySize; i++)
            {
                var e = perPlatform.GetArrayElementAtIndex(i);
                string platform = e.FindPropertyRelative("first").stringValue;
                int value = platform == "Android" || platform == "iPhone" || platform == "tvOS" ? 1 : 2;
                e.FindPropertyRelative("second").intValue = value;
            }
            Set(so, "m_CurrentQuality", 2);
            so.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(2, true);
        }

        // ------------------------------------------------------------------ Post processing

        public static VolumeProfile CreateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumePath);
            }

            var tone = GetOrAdd<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = GetOrAdd<Bloom>(profile);
            bloom.threshold.Override(1.35f);   // only genuinely bright lights glow, not every reflection
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.68f);
            bloom.highQualityFiltering.Override(false);
            bloom.tint.Override(new Color(1f, 0.93f, 0.85f));

            var color = GetOrAdd<ColorAdjustments>(profile);
            color.postExposure.Override(0f);
            color.contrast.Override(8f);
            color.saturation.Override(6f);

            var vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.42f);
            vignette.rounded.Override(false);

            var wb = GetOrAdd<WhiteBalance>(profile);
            wb.temperature.Override(2f);

            var lgg = GetOrAdd<LiftGammaGain>(profile);
            lgg.lift.Override(new Vector4(1f, 1f, 1.02f, -0.02f));  // cool, slightly deeper shadows
            lgg.gain.Override(new Vector4(1.02f, 1f, 0.98f, 0.02f)); // warm highlights

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var c)) return c;
            c = profile.Add<T>(false);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ------------------------------------------------------------------ Helpers

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void Set(SerializedObject so, string prop, object value)
        {
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogWarning($"[SHYEN BOX] Property {prop} not found on {so.targetObject.GetType().Name}."); return; }
            Assign(p, value);
        }

        private static void SetRel(SerializedProperty parent, string prop, object value)
        {
            var p = parent.FindPropertyRelative(prop);
            if (p != null) Assign(p, value);
        }

        private static void Assign(SerializedProperty p, object value)
        {
            switch (value)
            {
                case bool b: p.boolValue = b; break;
                case int i: p.intValue = i; break; // for enums intValue is the raw value (e.g. MSAA 4, shadow map 2048)
                case float f: p.floatValue = f; break;
                case string s: p.stringValue = s; break;
            }
        }
    }
}
