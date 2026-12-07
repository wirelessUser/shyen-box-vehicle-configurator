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

using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>
    /// Template tools for reselling the configurator: swap in any vehicle model, and white-label the whole product
    /// (UI, 3D showroom, number plates, body decals, web loading page) for a client brand.
    /// </summary>
    public class ReplaceVehicleWindow : EditorWindow
    {
        private GameObject model;
        private string displayName = "My Vehicle";
        private string tagline = "Configure yours";
        private float price = 49900;
        private string currency = "$";
        private float length;
        private VehicleImportWizard.ForwardAxis forward = VehicleImportWizard.ForwardAxis.Auto;
        private bool turnAround;
        private bool accessories = true;
        private int mode; // 0 replace, 1 add

        [MenuItem("SHYEN BOX/Template/Replace Vehicle Model…", priority = 50)]
        public static void Open()
        {
            var w = GetWindow<ReplaceVehicleWindow>(true, "Replace Vehicle Model");
            w.minSize = new Vector2(460, 420);
            if (Selection.activeObject is GameObject go) w.model = go;
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            EditorGUILayout.LabelField("Put any car, van or truck into the configurator", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Drag a model (GLB / glTF / FBX / OBJ) from the Project window. It is converted with AAA materials, " +
                                    "openable doors, lights, hotspots, camera views, interior views and a priced option catalogue.", MessageType.Info);
            model = (GameObject)EditorGUILayout.ObjectField("Model", model, typeof(GameObject), true);
            displayName = EditorGUILayout.TextField("Name", displayName);
            tagline = EditorGUILayout.TextField("Tagline", tagline);
            using (new EditorGUILayout.HorizontalScope())
            {
                price = EditorGUILayout.FloatField("Base price", price);
                currency = EditorGUILayout.TextField(currency, GUILayout.Width(40));
            }
            forward = (VehicleImportWizard.ForwardAxis)EditorGUILayout.EnumPopup("Front of vehicle", forward);
            turnAround = EditorGUILayout.Toggle("Turn around 180°", turnAround);
            length = EditorGUILayout.FloatField(new GUIContent("Real length (m)", "0 = keep the model's scale. Car ≈ 4.5, van ≈ 5.5–6."), length);
            accessories = EditorGUILayout.Toggle("Brand plates + accessories", accessories);
            mode = GUILayout.Toolbar(mode, new[] { "Replace current vehicle", "Add as another model" });
            GUILayout.Space(10);
            using (new EditorGUI.DisabledScope(model == null))
                if (GUILayout.Button(mode == 0 ? "Replace vehicle" : "Add vehicle", GUILayout.Height(36))) Run();
        }

        private void Run()
        {
            var mgr = FindObjectOfType<ConfiguratorManager>();
            if (mgr == null)
            {
                EditorUtility.DisplayDialog("SHYEN BOX", "Open a configurator scene first (SampleScene or the SHYEN BOX Showroom).", "OK");
                return;
            }
            var result = VehicleImportWizard.Build(model, displayName, tagline, price, currency, length, forward, turnAround,
                true, true, true, true, true, true, accessories);
            if (result.definition == null) return;

            // The new vehicle stands where the current one stands.
            if (mgr.vehicleSpawnPoint == null)
            {
                var spawn = new GameObject("Vehicle Spawn").transform;
                var current = mgr.vehicles.Select(v => v.sceneRig).FirstOrDefault(r => r != null);
                if (current != null) spawn.SetPositionAndRotation(current.transform.position, current.transform.rotation);
                mgr.vehicleSpawnPoint = spawn;
            }
            var entry = new ConfiguratorManager.VehicleEntry { definition = result.definition };
            if (mode == 0)
            {
                foreach (var v in mgr.vehicles) if (v.sceneRig != null) v.sceneRig.gameObject.SetActive(false);
                mgr.vehicles.Clear();
                mgr.vehicles.Add(entry);
            }
            else mgr.vehicles.Add(entry);
            EditorUtility.SetDirty(mgr);
            EditorSceneManager.MarkSceneDirty(mgr.gameObject.scene);
            EditorSceneManager.SaveScene(mgr.gameObject.scene);
            EditorUtility.DisplayDialog("SHYEN BOX", $"'{displayName}' is now {(mode == 0 ? "the configurator's vehicle" : "available under Change model")}.\n\nPress Play. Options and prices: {AssetDatabase.GetAssetPath(result.definition)}", "OK");
            Close();
        }
    }

    public class BrandingWindow : EditorWindow
    {
        private ConfiguratorTheme theme;
        private string brand, subtitle;
        private Color accent;
        private Sprite logo;

        [MenuItem("SHYEN BOX/Template/White-label Branding…", priority = 51)]
        public static void Open()
        {
            var w = GetWindow<BrandingWindow>(true, "White-label Branding");
            w.minSize = new Vector2(440, 330);
            w.Load();
        }

        private void Load()
        {
            theme = ShowroomBuilder.CreateTheme();
            brand = theme.brandName;
            subtitle = theme.brandSubtitle;
            accent = theme.accent;
            logo = theme.logo;
        }

        private void OnGUI()
        {
            if (theme == null) Load();
            GUILayout.Space(8);
            EditorGUILayout.LabelField("Re-brand the configurator for a client", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Updates the UI, intro, 3D showroom titles, number plates, body decals, TV screen, web loading page, " +
                                    "screenshot names, quote messages and player settings.", MessageType.Info);
            brand = EditorGUILayout.TextField("Brand name", brand);
            subtitle = EditorGUILayout.TextField("Slogan / subtitle", subtitle);
            accent = EditorGUILayout.ColorField("Accent colour", accent);
            logo = (Sprite)EditorGUILayout.ObjectField("Logo (optional)", logo, typeof(Sprite), false);
            GUILayout.Space(10);
            if (GUILayout.Button("Apply branding everywhere", GUILayout.Height(36))) Apply();
        }

        private void Apply()
        {
            theme.brandName = brand;
            theme.brandSubtitle = subtitle;
            theme.accent = accent;
            theme.logo = logo;
            EditorUtility.SetDirty(theme);

            foreach (var g in AssetDatabase.FindAssets("t:VehicleDefinition"))
            {
                var d = AssetDatabase.LoadAssetAtPath<VehicleDefinition>(AssetDatabase.GUIDToAssetPath(g));
                if (d == null) continue;
                d.manufacturer = brand;
                EditorUtility.SetDirty(d);
            }

            // Plate band / glow materials follow the accent.
            foreach (var path in new[] { RenderingSetup.SettingsFolder + "/Makeover/SB_Plate_Band.mat", RenderingSetup.SettingsFolder + "/Showroom/SB_Ring_Glow.mat", RenderingSetup.SettingsFolder + "/Showroom/SB_LightBlade_Amber.mat" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) continue;
                float hdr = path.Contains("Glow") ? 3f : path.Contains("Blade") ? 2.2f : 1f;
                m.SetColor("_BaseColor", accent * hdr);
                EditorUtility.SetDirty(m);
            }

            // Every scene in the build: brand texts and screenshot prefix.
            var current = EditorSceneManager.GetActiveScene().path;
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            foreach (var s in EditorBuildSettings.scenes.Select(s => s.path).Where(File.Exists))
            {
                var scene = EditorSceneManager.OpenScene(s, OpenSceneMode.Single);
                foreach (var b in FindObjectsOfType<BrandText>(true)) { b.Refresh(); EditorUtility.SetDirty(b); }
                foreach (var sh in FindObjectsOfType<ScreenshotService>(true)) { sh.filePrefix = Regex.Replace(brand.ToUpperInvariant(), "[^A-Z0-9]+", "-"); EditorUtility.SetDirty(sh); }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            if (!string.IsNullOrEmpty(current) && File.Exists(current)) EditorSceneManager.OpenScene(current);

            // Web loading page.
            const string html = "Assets/WebGLTemplates/VehicleConfigurator/index.html";
            if (File.Exists(html))
            {
                var t = File.ReadAllText(html);
                var parts = brand.Trim().Split(' ');
                string word = parts.Length > 1 ? string.Join(" ", parts.Take(parts.Length - 1)) + " <span>" + parts.Last() + "</span>" : brand;
                t = Regex.Replace(t, "<div class=\"brand\">.*?</div>", "<div class=\"brand\">" + word.ToUpperInvariant() + "</div>");
                t = Regex.Replace(t, "<div class=\"sub\">.*?</div>", "<div class=\"sub\">" + subtitle.ToUpperInvariant() + "</div>");
                t = Regex.Replace(t, "--accent: #[0-9a-fA-F]{6}", "--accent: #" + ColorUtility.ToHtmlStringRGB(accent));
                t = Regex.Replace(t, "content=\"[^\"]*configure your vehicle", "content=\"" + brand + " — configure your vehicle");
                File.WriteAllText(html, t);
            }
            PlayerSettings.companyName = brand;
            PlayerSettings.productName = brand + " Configurator";
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Branding", $"Everything now says {brand}.", "OK");
        }
    }
}
