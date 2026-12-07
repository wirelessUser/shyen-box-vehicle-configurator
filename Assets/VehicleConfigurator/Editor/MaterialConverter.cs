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
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>Extra material data recovered from a glTF file that Unity importers drop (clear coat, glass, emissive strength).</summary>
    public class GltfMaterialInfo
    {
        public string alphaMode = "OPAQUE";
        public bool doubleSided;
        public float clearcoat;
        public float clearcoatRoughness;
        public float transmission;
        public float emissiveStrength = 1f;
        public Color emissive = Color.black;
        public Color baseColor = Color.white;
        public float metallic = 1f;
        public float roughness = 1f;

        public static Dictionary<string, GltfMaterialInfo> Read(string assetPath)
        {
            var result = new Dictionary<string, GltfMaterialInfo>();
            if (string.IsNullOrEmpty(assetPath)) return result;
            string ext = Path.GetExtension(assetPath).ToLowerInvariant();
            string json = null;
            try
            {
                if (ext == ".gltf") json = File.ReadAllText(assetPath);
                else if (ext == ".glb")
                {
                    using (var fs = File.OpenRead(assetPath))
                    using (var br = new BinaryReader(fs))
                    {
                        br.ReadUInt32(); br.ReadUInt32(); br.ReadUInt32(); // magic, version, length
                        uint chunkLength = br.ReadUInt32();
                        br.ReadUInt32(); // JSON chunk type
                        json = System.Text.Encoding.UTF8.GetString(br.ReadBytes((int)chunkLength));
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[SHYEN BOX] Could not read glTF header: " + e.Message);
            }
            if (json == null) return result;

            var root = MiniJson.Parse(json);
            var mats = MiniJson.Arr(root, "materials");
            if (mats == null) return result;
            foreach (var m in mats)
            {
                var info = new GltfMaterialInfo
                {
                    alphaMode = MiniJson.Str(m, "alphaMode", "OPAQUE"),
                    doubleSided = MiniJson.Bool(m, "doubleSided", false)
                };
                var pbr = MiniJson.Obj(m, "pbrMetallicRoughness");
                var bc = MiniJson.Floats(pbr, "baseColorFactor");
                if (bc != null && bc.Length >= 4) info.baseColor = new Color(bc[0], bc[1], bc[2], bc[3]); // linear in glTF
                info.metallic = MiniJson.Num(pbr, "metallicFactor", 1f);
                info.roughness = MiniJson.Num(pbr, "roughnessFactor", 1f);
                var em = MiniJson.Floats(m, "emissiveFactor");
                if (em != null && em.Length >= 3) info.emissive = new Color(em[0], em[1], em[2], 1);
                var exts = MiniJson.Obj(m, "extensions");
                var cc = MiniJson.Obj(exts, "KHR_materials_clearcoat");
                if (cc != null)
                {
                    info.clearcoat = MiniJson.Num(cc, "clearcoatFactor", 0f);
                    info.clearcoatRoughness = MiniJson.Num(cc, "clearcoatRoughnessFactor", 0f);
                }
                var tr = MiniJson.Obj(exts, "KHR_materials_transmission");
                if (tr != null) info.transmission = MiniJson.Num(tr, "transmissionFactor", 0f);
                var es = MiniJson.Obj(exts, "KHR_materials_emissive_strength");
                if (es != null) info.emissiveStrength = MiniJson.Num(es, "emissiveStrength", 1f);

                string name = MiniJson.Str(m, "name", "");
                if (!result.ContainsKey(name)) result.Add(name, info);
            }
            return result;
        }
    }

    /// <summary>
    /// Converts any imported material (glTF, FBX, Built-in Standard, URP) into an editable URP Lit / Complex Lit
    /// material tuned for automotive rendering, and exports embedded textures as compressed, editable assets.
    /// </summary>
    public class MaterialConverter
    {
        public string materialFolder;
        public string textureFolder;
        public int maxTextureSize = 2048;
        public bool respectDoubleSided = true;
        /// <summary>Rewrite standalone .mat assets themselves (keeps every reference to them working) instead of making copies.</summary>
        public bool upgradeInPlace;
        public Dictionary<string, GltfMaterialInfo> gltf = new Dictionary<string, GltfMaterialInfo>();

        private readonly Dictionary<Material, Material> converted = new Dictionary<Material, Material>();
        private readonly Dictionary<string, Texture2D> exported = new Dictionary<string, Texture2D>();
        public readonly Dictionary<Material, SlotKind> kinds = new Dictionary<Material, SlotKind>();

        private static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");
        private static Shader ComplexLit => Shader.Find("Universal Render Pipeline/Complex Lit") ?? Lit;

        // ------------------------------------------------------------------ Classification

        public static SlotKind Classify(string materialName, string objectName, GltfMaterialInfo info, Material src)
        {
            string n = (materialName + " " + objectName).ToLowerInvariant();
            string m = (materialName ?? "").ToLowerInvariant();
            bool transparent = info != null ? info.alphaMode == "BLEND" || info.transmission > 0.01f : src != null && src.renderQueue >= 3000;

            if (Has(m, "carpaint", "car_paint", "car paint", "bodypaint", "body_paint", "paint", "lacquer", "body color", "bodycolor")) return SlotKind.Paint;
            if (Has(m, "glass", "window", "windshield", "windscreen", "acrylic") || (transparent && !Has(m, "light", "lamp", "led"))) return SlotKind.Glass;
            if (Has(m, "tire", "tyre", "rubber")) return SlotKind.Tire;
            if (Has(m, "rim", "wheel", "alloy", "hubcap")) return SlotKind.Rim;
            if (Has(m, "chrome", "mirror", "aluminum", "aluminium") && !Has(m, "white", "wood", "lacquer", "paint")) return SlotKind.Chrome; // "white polish" = lacquer, not chrome
            if (Has(m, "headlight", "taillight", "tail light", "head light", "lamp", "strip light", "led", "light", "brake light", "indicator")) return SlotKind.Light;
            if (info != null && info.emissive.maxColorComponent * info.emissiveStrength > 0.5f) return SlotKind.Light;
            if (Has(m, "birch", "wood", "oak", "walnut", "veneer", "timber", "plywood")) return SlotKind.Wood;
            if (Has(m, "velvet", "fabric", "cloth", "leather", "linen", "upholstery", "seat", "cushion", "alcantara", "textile")) return SlotKind.Fabric;
            if (Has(m, "interior", "dash", "carpet", "headliner", "ceiling", "trim_in")) return SlotKind.Interior;
            if (Has(m, "plastic", "black", "trim", "grill", "grille", "matte")) return SlotKind.Trim;
            return SlotKind.Generic;
        }

        private static bool Has(string s, params string[] keys)
        {
            foreach (var k in keys) if (s.Contains(k)) return true;
            return false;
        }

        // ------------------------------------------------------------------ Conversion

        public Material Convert(Material src, string objectName)
        {
            if (src == null) return null;
            if (converted.TryGetValue(src, out var done)) return done;

            string baseName = Slug.BaseName(src.name);
            gltf.TryGetValue(src.name, out var info);
            if (info == null) gltf.TryGetValue(baseName, out info);
            var kind = Classify(src.name, objectName, info, src);

            var mat = new Material(kind == SlotKind.Paint ? ComplexLit : Lit) { name = src.name };

            // ---- read the source in a shader-agnostic way
            Color baseColor = Read(src, Color.white, "_BaseColor", "_Color");
            // glTF stores linear colours; GLTFUtility passed them to SetColor as if they were sRGB, which
            // darkens everything. Use the file's value, converted properly, when we have it.
            if (info != null)
            {
                var g = info.baseColor.gamma;
                baseColor = new Color(g.r, g.g, g.b, info.baseColor.a);
            }
            var baseMap = ReadTex(src, "_BaseMap", "_MainTex");
            var normalMap = ReadTex(src, "_BumpMap", "_NormalMap");
            float normalScale = ReadF(src, 1f, "_BumpScale");
            var emissionMap = ReadTex(src, "_EmissionMap");
            Color emission = Read(src, Color.black, "_EmissionColor");
            var occlusion = ReadTex(src, "_OcclusionMap");
            var metalMap = ReadTex(src, "_MetallicGlossMap");
            bool gltfStyle = src.HasProperty("_Roughness") || (src.shader != null && src.shader.name.Contains("GLTF"));
            float metallic = ReadF(src, info != null ? info.metallic : 0f, "_Metallic");
            float smoothness = gltfStyle ? 1f - ReadF(src, info != null ? info.roughness : 0.5f, "_Roughness")
                                         : ReadF(src, 0.5f, "_Smoothness", "_Glossiness");
            if (info != null) emission = info.emissive.maxColorComponent > 0.001f ? info.emissive.gamma : Color.black;
            if (info != null && info.emissiveStrength > 1f) emission *= info.emissiveStrength;

            // ---- textures
            if (baseMap != null) mat.SetTexture("_BaseMap", ExportTexture(baseMap, TexKind.Color));
            if (normalMap != null)
            {
                mat.SetTexture("_BumpMap", ExportTexture(normalMap, TexKind.Normal));
                mat.SetFloat("_BumpScale", normalScale);
            }
            if (metalMap != null)
            {
                if (gltfStyle)
                {
                    // glTF packs roughness in G and metal in B. URP wants metal in R and smoothness in A.
                    mat.SetTexture("_MetallicGlossMap", ExportPacked(metalMap, metallic, 1f - smoothness, PackMode.GltfToUrpMetallic));
                    metallic = 1f;
                    smoothness = 1f;
                }
                else mat.SetTexture("_MetallicGlossMap", ExportTexture(metalMap, TexKind.Data));
            }
            if (occlusion != null)
            {
                mat.SetTexture("_OcclusionMap", gltfStyle ? ExportPacked(occlusion, 1f, 0f, PackMode.GltfOcclusion) : ExportTexture(occlusion, TexKind.Data));
                mat.SetFloat("_OcclusionStrength", 1f);
            }
            if (emissionMap != null) mat.SetTexture("_EmissionMap", ExportTexture(emissionMap, TexKind.Color));
            var st = src.HasProperty("_MainTex") ? src.GetTextureScale("_MainTex") : Vector2.one;
            var so = src.HasProperty("_MainTex") ? src.GetTextureOffset("_MainTex") : Vector2.zero;
            mat.SetTextureScale("_BaseMap", st);
            mat.SetTextureOffset("_BaseMap", so);

            // ---- surface
            bool doubleSided = respectDoubleSided && info != null && info.doubleSided;
            bool transparent = info != null ? info.alphaMode == "BLEND" || info.transmission > 0.01f : src.renderQueue >= 3000;
            bool cutout = info != null && info.alphaMode == "MASK";

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            mat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0f, 0.8f)); // mirror-smooth surfaces blow out highlights
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_ReceiveShadows", 1f);
            mat.SetFloat("_Cull", doubleSided ? 0f : 2f);

            switch (kind)
            {
                case SlotKind.Paint:
                    // Two-layer car paint: metallic base + glossy clear coat for crisp reflections.
                    mat.SetFloat("_Metallic", Mathf.Clamp(metallic, 0.2f, 0.5f));
                    mat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0.45f, 0.65f));
                    mat.SetFloat("_ClearCoat", 1f);
                    mat.SetFloat("_ClearCoatMask", Mathf.Min(info != null && info.clearcoat > 0 ? info.clearcoat : 0.8f, 0.85f));
                    mat.SetFloat("_ClearCoatSmoothness", Mathf.Min(info != null && info.clearcoat > 0 ? 1f - info.clearcoatRoughness : 0.86f, 0.88f));
                    mat.SetFloat("_Cull", 2f);
                    break;
                case SlotKind.Glass:
                    transparent = true;
                    float alpha = Mathf.Clamp(baseColor.a < 0.99f ? baseColor.a : 0.2f, 0.08f, 0.6f);
                    mat.SetColor("_BaseColor", new Color(baseColor.r, baseColor.g, baseColor.b, alpha));
                    mat.SetFloat("_Metallic", 0f);
                    mat.SetFloat("_Smoothness", 0.88f);
                    mat.SetFloat("_Cull", 0f);
                    mat.SetFloat("_ReceiveShadows", 0f); // shadow acne on glass reads as scratches
                    break;
                case SlotKind.Chrome:
                    mat.SetColor("_BaseColor", new Color(0.86f, 0.87f, 0.88f, 1f) * (baseColor.maxColorComponent > 0.3f ? 1f : 0.6f));
                    mat.SetFloat("_Metallic", 1f);
                    mat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0.78f, 0.86f)); // glossy but no pin-point glare
                    break;
                case SlotKind.Rim:
                    mat.SetFloat("_Metallic", Mathf.Max(metallic, 0.9f));
                    mat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0.6f, 0.75f));
                    break;
                case SlotKind.Tire:
                    mat.SetColor("_BaseColor", new Color(0.035f, 0.035f, 0.037f, 1f) + baseColor * 0.03f);
                    mat.SetFloat("_Metallic", 0f);
                    mat.SetFloat("_Smoothness", 0.26f);
                    break;
                case SlotKind.Trim:
                    mat.SetFloat("_Metallic", Mathf.Min(metallic, 0.1f));
                    mat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0.25f, 0.55f));
                    break;
                case SlotKind.Fabric:
                    mat.SetFloat("_Metallic", 0f);
                    mat.SetFloat("_Smoothness", Mathf.Min(smoothness, 0.28f));
                    break;
                case SlotKind.Wood:
                    mat.SetFloat("_Metallic", 0f);
                    break;
                case SlotKind.Light:
                    // Keep emission permanently enabled (near-black) so the variant survives build stripping;
                    // the configurator turns the glow up when lights are switched on.
                    if (transparent)
                    {
                        mat.SetFloat("_Metallic", 0f);
                        mat.SetFloat("_Smoothness", 0.85f);
                    }
                    break;
            }

            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 1f); // premultiplied: keeps strong reflections on clear glass
                mat.SetFloat("_ZWrite", 0f);
            }
            else if (cutout)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", ReadF(src, 0.5f, "_AlphaCutoff", "_Cutoff"));
            }

            bool emissive = emission.maxColorComponent > 0.001f || emissionMap != null || kind == SlotKind.Light;
            if (emissive)
            {
                var e = emission.maxColorComponent > 0.001f ? emission : new Color(0.0005f, 0.0005f, 0.0005f, 1f);
                if (kind == SlotKind.Light) e = new Color(0.0005f, 0.0005f, 0.0005f, 1f); // off by default, glow controlled at runtime
                mat.SetColor("_EmissionColor", e);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            SanitizePbr(mat, src.name, kind);
            // Let URP compute keywords, blend states and render queue exactly like its own inspector does.
            BaseShaderGUI.SetMaterialKeywords(mat, LitGUI.SetMaterialKeywords, null);
            if (transparent) mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.enableInstancing = true;

            string srcPath = AssetDatabase.GetAssetPath(src);
            if (upgradeInPlace && srcPath.EndsWith(".mat") && AssetDatabase.IsMainAsset(src))
            {
                src.shader = mat.shader;
                src.CopyPropertiesFromMaterial(mat);
                src.shaderKeywords = mat.shaderKeywords;
                src.renderQueue = mat.renderQueue;
                src.globalIlluminationFlags = mat.globalIlluminationFlags;
                src.enableInstancing = true;
                EditorUtility.SetDirty(src);
                Object.DestroyImmediate(mat);
                converted[src] = src;
                kinds[src] = kind;
                return src;
            }
            string path = AssetDatabase.GenerateUniqueAssetPath($"{materialFolder}/{SafeFile(src.name)}.mat");
            AssetDatabase.CreateAsset(mat, path);
            converted[src] = mat;
            kinds[mat] = kind;
            return mat;
        }

        private static readonly System.Text.RegularExpressions.Regex MetalWords = new System.Text.RegularExpressions.Regex(
            @"metal|steel|chrome|alumin|alu|rim|brake|disk|disc|faucet|tap|sink|mirror|rod|handle|hinge|iron|silver|gold|copper|brass|stainless|corrog");
        private static readonly System.Text.RegularExpressions.Regex GlassWords = new System.Text.RegularExpressions.Regex(@"glass|window|acrylic|lens|screen|clear");

        /// <summary>
        /// Repairs physically wrong materials that many downloaded models ship with: wood, plastic, fabric and paint
        /// exported as 100% metal render almost black (metal has no diffuse colour); "transparent" materials that are
        /// fully opaque sort wrongly; and "white" surfaces that are mid-grey. Real metals and car paint are left alone.
        /// </summary>
        public static bool SanitizePbr(Material mat, string name, SlotKind kind)
        {
            if (mat == null) return false;
            string n = (name ?? mat.name).ToLowerInvariant();
            bool metal = MetalWords.IsMatch(n) || kind == SlotKind.Chrome || kind == SlotKind.Rim;
            bool glassy = kind == SlotKind.Glass || GlassWords.IsMatch(n);
            bool changed = false;

            if (!metal && kind != SlotKind.Paint && mat.HasProperty("_Metallic"))
            {
                if (mat.GetFloat("_Metallic") > 0.01f) { mat.SetFloat("_Metallic", 0f); changed = true; }
                if (mat.HasProperty("_MetallicGlossMap") && mat.GetTexture("_MetallicGlossMap") != null)
                {
                    mat.SetTexture("_MetallicGlossMap", null);
                    mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetFloat("_Smoothness", Mathf.Min(mat.GetFloat("_Smoothness"), 0.42f));
                    changed = true;
                }
            }
            if (!metal && !glassy && kind != SlotKind.Light && kind != SlotKind.Paint && mat.HasProperty("_Smoothness") && mat.GetFloat("_Smoothness") > 0.6f)
            {
                mat.SetFloat("_Smoothness", 0.6f);
                changed = true;
            }
            // Opaque-in-practice materials flagged as transparent (draw-order glitches, see-through benches).
            if (!glassy && kind != SlotKind.Glass && mat.HasProperty("_Surface") && mat.GetFloat("_Surface") > 0.5f)
            {
                var c = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
                if (c.a >= 0.98f)
                {
                    mat.SetFloat("_Surface", 0f);
                    mat.SetFloat("_Blend", 0f);
                    mat.SetFloat("_SrcBlend", 1f);
                    mat.SetFloat("_DstBlend", 0f);
                    mat.SetFloat("_ZWrite", 1f);
                    mat.SetOverrideTag("RenderType", "Opaque");
                    mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = -1;
                    changed = true;
                }
            }
            if (!metal && n.Contains("white") && mat.HasProperty("_BaseColor"))
            {
                var c = mat.GetColor("_BaseColor");
                if (c.maxColorComponent < 0.8f && c.maxColorComponent > 0.2f && mat.GetTexture("_BaseMap") == null)
                {
                    float k = 0.82f / c.maxColorComponent;
                    mat.SetColor("_BaseColor", new Color(c.r * k, c.g * k, c.b * k, c.a));
                    changed = true;
                }
            }
            return changed;
        }

        public SlotKind KindOf(Material converted) => kinds.TryGetValue(converted, out var k) ? k : SlotKind.Generic;

        // ------------------------------------------------------------------ Source readers

        private static Color Read(Material m, Color fallback, params string[] props)
        {
            foreach (var p in props) if (m.HasProperty(p)) return m.GetColor(p);
            return fallback;
        }

        private static float ReadF(Material m, float fallback, params string[] props)
        {
            foreach (var p in props) if (m.HasProperty(p)) return m.GetFloat(p);
            return fallback;
        }

        private static Texture ReadTex(Material m, params string[] props)
        {
            foreach (var p in props) if (m.HasProperty(p) && m.GetTexture(p) != null) return m.GetTexture(p);
            return null;
        }

        // ------------------------------------------------------------------ Textures

        private enum TexKind { Color, Normal, Data }
        private enum PackMode { GltfToUrpMetallic, GltfOcclusion }

        /// <summary>
        /// Textures that are already standalone assets are reused (only their import settings are tuned).
        /// Embedded textures (inside a .glb / created by an importer) are written out as PNG files so they can
        /// be compressed for the web and edited.
        /// </summary>
        private Texture2D ExportTexture(Texture src, TexKind kind)
        {
            string key = src.GetInstanceID() + "_" + kind;
            if (exported.TryGetValue(key, out var done)) return done;

            string srcPath = AssetDatabase.GetAssetPath(src);
            bool standalone = !string.IsNullOrEmpty(srcPath) && AssetImporter.GetAtPath(srcPath) is TextureImporter && AssetDatabase.IsMainAsset(src);
            Texture2D result;
            if (standalone)
            {
                ConfigureImporter(srcPath, kind);
                result = AssetDatabase.LoadAssetAtPath<Texture2D>(srcPath);
            }
            else
            {
                bool linear = kind != TexKind.Color || !GraphicsFormatUtility.IsSRGBFormat(src.graphicsFormat);
                var pixels = ReadPixels(src, linear || kind != TexKind.Color, out int w, out int h);
                result = WritePng(pixels, w, h, src.name + (kind == TexKind.Normal ? "_Normal" : ""), kind);
            }
            exported[key] = result;
            return result;
        }

        private Texture2D ExportPacked(Texture src, float metallicFactor, float roughnessFactor, PackMode mode)
        {
            string key = src.GetInstanceID() + "_" + mode + "_" + metallicFactor.ToString("0.00") + "_" + roughnessFactor.ToString("0.00");
            if (exported.TryGetValue(key, out var done)) return done;
            var px = ReadPixels(src, true, out int w, out int h);
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (mode == PackMode.GltfToUrpMetallic)
                {
                    byte metal = (byte)Mathf.Clamp(c.b * metallicFactor, 0, 255);
                    byte smooth = (byte)Mathf.Clamp(255 - c.g * roughnessFactor, 0, 255);
                    px[i] = new Color32(metal, metal, metal, smooth);
                }
                else
                {
                    px[i] = new Color32(c.r, c.r, c.r, 255); // URP reads occlusion from G
                }
            }
            var result = WritePng(px, w, h, src.name + (mode == PackMode.GltfToUrpMetallic ? "_MetalSmooth" : "_AO"), TexKind.Data);
            exported[key] = result;
            return result;
        }

        private static Color32[] ReadPixels(Texture src, bool linear, out int w, out int h)
        {
            w = src.width;
            h = src.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, linear);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = tex.GetPixels32();
            Object.DestroyImmediate(tex);
            return px;
        }

        private Texture2D WritePng(Color32[] px, int w, int h, string name, TexKind kind)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, kind != TexKind.Color);
            tex.SetPixels32(px);
            tex.Apply();
            string path = AssetDatabase.GenerateUniqueAssetPath($"{textureFolder}/{SafeFile(name)}.png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            ConfigureImporter(path, kind);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private void ConfigureImporter(string path, TexKind kind)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            ti.textureType = kind == TexKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = kind == TexKind.Color;
            ti.mipmapEnabled = true;
            ti.isReadable = false;                       // keeps a copy out of the WebGL heap
            ti.anisoLevel = 4;
            ti.maxTextureSize = maxTextureSize;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.crunchedCompression = true;              // much smaller downloads
            ti.compressionQuality = kind == TexKind.Normal ? 80 : 60;
            ti.alphaSource = kind == TexKind.Color ? TextureImporterAlphaSource.FromInput : ti.alphaSource;
            WebGLSettings.ApplyWebTextureOverride(ti, kind == TexKind.Normal);
            ti.SaveAndReimport();
        }

        public static string SafeFile(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Replace('[', '(').Replace(']', ')').Trim();
            return string.IsNullOrEmpty(name) ? "Material" : name;
        }
    }
}
