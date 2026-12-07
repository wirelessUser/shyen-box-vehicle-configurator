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
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>
    /// Fast-loading WebGL: Brotli compression, engine + managed code stripping, size-optimised IL2CPP,
    /// browser data caching, compressed (crunched) textures, compressed meshes, the SHYEN BOX loading page,
    /// and a one-click release build.
    /// </summary>
    public static class WebGLSettings
    {
        public const string TemplateName = "PROJECT:VehicleConfigurator";
        public const string BuildFolder = "Builds/WebGL";

        [MenuItem("SHYEN BOX/4. Apply WebGL Release Settings", priority = 20)]
        public static void ApplyMenu()
        {
            Apply();
            EditorUtility.DisplayDialog("SHYEN BOX — WebGL", Report(), "OK");
        }

        public static void Apply()
        {
            var target = NamedBuildTarget.WebGL;

            // Compression: Brotli is smallest. Decompression fallback keeps the build working on hosts that
            // don't send Content-Encoding headers (GitHub Pages, simple file hosts). If your server is
            // configured for .br files you can turn the fallback off for a slightly faster start.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;                     // repeat visits load from browser cache
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.nameFilesAsHashes = true;               // safe long-term CDN caching
            PlayerSettings.WebGL.template = TemplateName;
            PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
            PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
            PlayerSettings.WebGL.threadsSupport = false;

            PlayerSettings.WebGL.memorySize = 512; // initial heap (MB); grows on demand

            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            PlayerSettings.SetApiCompatibilityLevel(target, ApiCompatibilityLevel.NET_Standard_2_0);
            PlayerSettings.stripUnusedMeshComponents = true;
            PlayerSettings.mipStripping = false;
            PlayerSettings.bakeCollisionMeshes = false;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = false;
            EditorUserBuildSettings.il2CppCodeGeneration = UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize;

            SetWasmOptimization("DiskSizeLTO", "DiskSize", "Size");
            EnsureLinkXml();
            PlayerSettings.SplashScreen.show = false; // our own branded loader replaces Unity's splash where the license allows

            AssetDatabase.SaveAssets();
        }

        /// <summary>UnityEditor.WebGL.UserBuildSettings only exists when WebGL Build Support is installed, so use reflection.</summary>
        private static void SetWasmOptimization(params string[] preferred)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.WebGL.UserBuildSettings", false))
                .FirstOrDefault(t => t != null);
            var prop = type?.GetProperty("codeOptimization");
            if (prop == null)
            {
                Debug.LogWarning("[SHYEN BOX] WebGL Build Support is not installed for this Editor. Install it from Unity Hub (Installs > 2021.3.45f2 > Add modules > WebGL Build Support).");
                return;
            }
            foreach (var name in preferred)
            {
                if (!Enum.GetNames(prop.PropertyType).Contains(name)) continue;
                prop.SetValue(null, Enum.Parse(prop.PropertyType, name));
                return;
            }
        }

        private static void EnsureLinkXml()
        {
            const string path = RenderingSetup.Root + "/link.xml";
            if (File.Exists(path)) return;
            File.WriteAllText(path,
@"<linker>
  <!-- Keep the configurator: types are referenced from serialized scenes, JsonUtility and the web page. -->
  <assembly fullname=""VehicleConfigurator.Runtime"" preserve=""all""/>
  <assembly fullname=""Unity.RenderPipelines.Universal.Runtime"">
    <type fullname=""UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion"" preserve=""all""/>
  </assembly>
</linker>
");
            AssetDatabase.ImportAsset(path);
        }

        public static string Report()
        {
            return "WebGL release settings applied:\n" +
                   $"• Compression: {PlayerSettings.WebGL.compressionFormat} (fallback {PlayerSettings.WebGL.decompressionFallback})\n" +
                   $"• Data caching: {PlayerSettings.WebGL.dataCaching}\n" +
                   $"• Strip engine code: {PlayerSettings.stripEngineCode}, managed stripping: {PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.WebGL)}\n" +
                   $"• IL2CPP: {EditorUserBuildSettings.il2CppCodeGeneration}\n" +
                   $"• Initial memory: {PlayerSettings.WebGL.memorySize} MB\n" +
                   $"• Template: {PlayerSettings.WebGL.template}\n" +
                   $"• Product: {PlayerSettings.productName}";
        }

        // ------------------------------------------------------------------ Textures

        /// <summary>WebGL override: crunched DXT keeps downloads small; huge maps are capped.</summary>
        public static void ApplyWebTextureOverride(TextureImporter ti, bool normalMap)
        {
            var s = ti.GetPlatformTextureSettings("WebGL");
            s.overridden = true;
            s.maxTextureSize = Mathf.Min(ti.maxTextureSize, normalMap ? 2048 : 2048);
            s.format = TextureImporterFormat.Automatic;
            s.textureCompression = TextureImporterCompression.CompressedHQ;
            s.crunchedCompression = true;
            s.compressionQuality = normalMap ? 80 : 60;
            ti.SetPlatformTextureSettings(s);
        }

        [MenuItem("SHYEN BOX/5. Optimise Textures In Build Scenes", priority = 21)]
        public static void OptimiseSceneTextures() => OptimiseSceneTextures(false);

        public static int OptimiseSceneTextures(bool silent)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) { if (!silent) EditorUtility.DisplayDialog("SHYEN BOX", "No scenes are enabled in Build Settings.", "OK"); return 0; }
            var deps = AssetDatabase.GetDependencies(scenes, true);
            int changed = 0;
            try
            {
                AssetDatabase.StartAssetEditing();
                for (int i = 0; i < deps.Length; i++)
                {
                    var ti = AssetImporter.GetAtPath(deps[i]) as TextureImporter;
                    if (ti == null || deps[i].StartsWith("Packages/")) continue;
                    EditorUtility.DisplayProgressBar("SHYEN BOX", "Compressing " + Path.GetFileName(deps[i]), i / (float)deps.Length);
                    bool normal = ti.textureType == TextureImporterType.NormalMap;
                    var before = ti.GetPlatformTextureSettings("WebGL");
                    if (ti.textureType == TextureImporterType.Sprite || ti.textureType == TextureImporterType.GUI) continue;
                    if (before.overridden && before.crunchedCompression) continue;
                    if (ti.isReadable) ti.isReadable = false;
                    ApplyWebTextureOverride(ti, normal);
                    ti.SaveAndReimport();
                    changed++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
            }
            if (!silent) EditorUtility.DisplayDialog("SHYEN BOX — Textures", $"{changed} textures now use crunched compression for WebGL.", "OK");
            return changed;
        }

        // ------------------------------------------------------------------ Build

        [MenuItem("SHYEN BOX/6. Build WebGL (Release)", priority = 40)]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("SHYEN BOX — WebGL",
                    "WebGL Build Support is not installed for this Unity version.\n\nUnity Hub > Installs > 2021.3.45f2 > (gear) Add modules > WebGL Build Support.", "OK");
                return;
            }
            Apply();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) { EditorUtility.DisplayDialog("SHYEN BOX", "No scenes enabled in Build Settings. Run 3. Build Showroom Scene first.", "OK"); return; }

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = BuildFolder,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None
            });

            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                long bytes = 0;
                foreach (var f in Directory.GetFiles(BuildFolder, "*", SearchOption.AllDirectories)) bytes += new FileInfo(f).Length;
                string msg = $"Build succeeded in {summary.totalTime.TotalSeconds:0}s.\nDownload size: {bytes / 1048576f:0.0} MB\nFolder: {Path.GetFullPath(BuildFolder)}\n\n" +
                             "Test locally with:  python -m http.server 8080  (inside the folder) then open http://localhost:8080";
                Debug.Log("[SHYEN BOX] " + msg.Replace("\n", " "));
                if (EditorUtility.DisplayDialog("SHYEN BOX — Build", msg, "Open folder", "Close"))
                    EditorUtility.RevealInFinder(BuildFolder);
            }
            else
            {
                EditorUtility.DisplayDialog("SHYEN BOX — Build", $"Build {summary.result}. {summary.totalErrors} errors — see the Console.", "OK");
            }
        }
    }
}
