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
using UnityEngine;
using UnityEngine.Rendering;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>
    /// Realistic procedural "open road" location, laid out in vehicle space (vehicle at the origin facing +Z,
    /// standing in the right-hand lane):
    ///  • rolling terrain with grass verges, drainage ditches and hills (macro colour + close-up detail texture),
    ///  • asphalt with aggregate grain, tyre-polished wheel tracks, cracks, repair patches and worn painted markings
    ///    (with a matching normal map and glossier wear/markings),
    ///  • gravel shoulders, guard rail, reflector posts, power-line poles with sagging wires, speed-limit and
    ///    SHYEN BOX direction signs, street lamps (lit at night),
    ///  • forests, bushes, grass clumps, two mountain ranges with snow and a cloud layer.
    /// Repeated geometry is merged into spatial chunks so the whole location is a few dozen draw calls on WebGL.
    /// </summary>
    public static class RoadEnvironment
    {
        private const string Folder = RenderingSetup.SettingsFolder + "/Road";
        private const string MeshAsset = Folder + "/SB_RoadMeshes_v2.asset";
        private const float RoadWidth = 7.4f;
        private const float RoadCenterX = -1.85f;   // vehicle in the right lane
        private const float RoadHalfLength = 520f;
        private const float ShoulderWidth = 1.8f;
        private const float TerrainHalf = 520f;
        private const float TextureLength = 24f;    // the road texture repeats every 24 m (two dash cycles)

        private class Mats
        {
            public Material road, shoulder, terrain, rail, postWhite, postBlack, reflector, wood, wire, lampHead, lampGlow,
                bark, pineA, pineB, pineC, leafA, leafB, bush, foliageLeaf, foliagePine, grass, mountainNear, mountainFar, snow, clouds,
                signMetal, signSpeed, signGreen;
        }

        // ------------------------------------------------------------------ height field

        private static float Fbm(float x, float z, int oct)
        {
            float n = 0, a = 0.5f, f = 1f, s = 0;
            for (int i = 0; i < oct; i++) { n += a * Mathf.PerlinNoise(x * f + 31.7f * i, z * f + 17.3f * i); s += a; a *= 0.5f; f *= 2f; }
            return n / s;
        }

        /// <summary>Terrain height: flat road bed, a drainage ditch, then rolling hills further out.</summary>
        public static float Height(float x, float z)
        {
            float d = Mathf.Abs(x - RoadCenterX) - (RoadWidth * 0.5f + ShoulderWidth);
            if (d <= 0f) return -0.03f;
            float h = 0f;
            if (d < 4f) h -= 0.42f * Mathf.Sin(Mathf.PI * d / 4f);               // ditch
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 70f, d));
            float hills = 2f + 26f * Fbm(x * 0.0045f + 10f, z * 0.0045f + 4f, 4) + 5f * Fbm(x * 0.02f, z * 0.02f, 3);
            h += rise * hills + Mathf.InverseLerp(4f, 12f, d) * 0.35f * (Fbm(x * 0.12f, z * 0.12f, 2) - 0.5f);
            return h - 0.03f;
        }

        // ------------------------------------------------------------------ build

        public static void Build(Transform outdoor, Transform streetLights, Transform clouds = null, Transform mountains = null)
        {
            RenderingSetup.EnsureFolder(Folder);
            if (File.Exists(Folder + "/SB_RoadMeshes.asset")) AssetDatabase.DeleteAsset(Folder + "/SB_RoadMeshes.asset");
            if (File.Exists(MeshAsset)) AssetDatabase.DeleteAsset(MeshAsset);
            var m = Materials();
            var rnd = new System.Random(20240830);
            var merge = new Merger();
            var cube = Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
            var cyl = Lathe(new[] { new Vector2(1, -1), new Vector2(1, 1) }, 10, true);
            var cone = Lathe(new[] { new Vector2(1, -0.5f), new Vector2(0, 0.5f) }, 9, true);
            var sphere = Lathe(Enumerable.Range(0, 7).Select(i => { float a = Mathf.Lerp(-90, 90, i / 6f) * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f); }).ToArray(), 9, false);
            var clump = GrassClump();

            // ---- Terrain, road, shoulders
            Single("Terrain", outdoor, Save(TerrainMesh(), "Terrain"), m.terrain, false, true);
            Single("Road", outdoor, Save(Strip(RoadCenterX, RoadWidth, 0.004f, TextureLength, true), "Road"), m.road, false, true);
            for (int s = -1; s <= 1; s += 2)
                Single(s < 0 ? "Shoulder L" : "Shoulder R", outdoor,
                    Save(Strip(RoadCenterX + s * (RoadWidth * 0.5f + ShoulderWidth * 0.5f), ShoulderWidth, -0.012f, 4f, false), "Shoulder" + s), m.shoulder, false, true);

            float leftEdge = RoadCenterX - RoadWidth * 0.5f - ShoulderWidth;
            float rightEdge = RoadCenterX + RoadWidth * 0.5f + ShoulderWidth;

            // ---- Guard rail (left) with posts
            for (float z = -RoadHalfLength; z < RoadHalfLength; z += 4f)
            {
                merge.Add(cube, m.rail, TRS(new Vector3(leftEdge + 0.25f, 0.62f, z + 2f), Quaternion.identity, new Vector3(0.05f, 0.34f, 4.02f)), "rail");
                merge.Add(cube, m.rail, TRS(new Vector3(leftEdge + 0.32f, 0.38f, z), Quaternion.identity, new Vector3(0.1f, 0.78f, 0.12f)), "rail");
            }

            // ---- Reflector posts (right) every 50 m
            for (float z = -RoadHalfLength; z < RoadHalfLength; z += 50f)
            {
                var p = new Vector3(rightEdge - 0.2f, 0, z);
                merge.Add(cube, m.postWhite, TRS(p + new Vector3(0, 0.5f, 0), Quaternion.identity, new Vector3(0.1f, 1f, 0.12f)), "posts");
                merge.Add(cube, m.postBlack, TRS(p + new Vector3(0, 0.82f, 0), Quaternion.identity, new Vector3(0.102f, 0.22f, 0.122f)), "posts");
                merge.Add(cube, m.reflector, TRS(p + new Vector3(0, 0.85f, -0.062f), Quaternion.identity, new Vector3(0.05f, 0.1f, 0.005f)), "posts");
            }

            // ---- Power line: wooden poles with three sagging wires (right side, behind the ditch)
            float poleX = rightEdge + 7.5f;
            var poles = new List<Vector3>();
            for (float z = -RoadHalfLength; z <= RoadHalfLength; z += 42f) poles.Add(new Vector3(poleX, Height(poleX, z), z));
            foreach (var p in poles)
            {
                merge.Add(cyl, m.wood, TRS(p + new Vector3(0, 4.6f, 0), Quaternion.identity, new Vector3(0.13f, 4.8f, 0.13f)), "power");
                merge.Add(cube, m.wood, TRS(p + new Vector3(0, 8.8f, 0), Quaternion.identity, new Vector3(1.9f, 0.12f, 0.12f)), "power");
                for (int k = -1; k <= 1; k++)
                    merge.Add(cyl, m.postWhite, TRS(p + new Vector3(k * 0.8f, 8.95f, 0), Quaternion.identity, new Vector3(0.04f, 0.08f, 0.04f)), "power");
            }
            for (int i = 0; i < poles.Count - 1; i++)
                for (int k = -1; k <= 1; k++)
                {
                    var a = poles[i] + new Vector3(k * 0.8f, 9.0f, 0);
                    var b = poles[i + 1] + new Vector3(k * 0.8f, 9.0f, 0);
                    const int seg = 8;
                    for (int s = 0; s < seg; s++)
                    {
                        var p0 = Sag(a, b, s / (float)seg);
                        var p1 = Sag(a, b, (s + 1) / (float)seg);
                        var d = p1 - p0;
                        merge.Add(cube, m.wire, TRS((p0 + p1) * 0.5f, Quaternion.LookRotation(d), new Vector3(0.018f, 0.018f, d.magnitude)), "wires", false);
                    }
                }

            // ---- Street lamps (right verge), real lights only near the vehicle
            float lampX = rightEdge + 0.6f;
            for (float z = -RoadHalfLength + 16f; z < RoadHalfLength; z += 36f)
            {
                var p = new Vector3(lampX, 0, z);
                merge.Add(cyl, m.rail, TRS(p + new Vector3(0, 3.6f, 0), Quaternion.identity, new Vector3(0.08f, 3.6f, 0.08f)), "lamps");
                merge.Add(cube, m.rail, TRS(p + new Vector3(-0.95f, 7.15f, 0), Quaternion.identity, new Vector3(1.9f, 0.07f, 0.07f)), "lamps");
                merge.Add(cube, m.lampHead, TRS(p + new Vector3(-1.8f, 7.05f, 0), Quaternion.identity, new Vector3(0.6f, 0.12f, 0.26f)), "lamps");
                merge.Add(cube, m.lampGlow, TRS(p + new Vector3(-1.8f, 6.985f, 0), Quaternion.identity, new Vector3(0.5f, 0.01f, 0.18f)), "lamps", false);
                if (Mathf.Abs(z) < 70f)
                {
                    var lgo = new GameObject("Lamp Light");
                    lgo.transform.SetParent(streetLights, false);
                    lgo.transform.localPosition = p + new Vector3(-1.8f, 6.85f, 0);
                    lgo.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    var l = lgo.AddComponent<Light>();
                    l.type = LightType.Spot;
                    l.spotAngle = 125f;
                    l.innerSpotAngle = 60f;
                    l.range = 15f;
                    l.intensity = 6f;
                    l.color = new Color(1f, 0.8f, 0.55f);
                    l.shadows = LightShadows.None;
                }
            }

            // ---- Signs
            BuildSigns(outdoor, m, rightEdge);

            // ---- Vegetation: card-based trees (realistic silhouettes, soft spherical lighting), bushes, grass
            var broad = Enumerable.Range(0, 3).Select(v => BroadleafCrown(new System.Random(100 + v))).ToArray();
            var pines = Enumerable.Range(0, 3).Select(v => PineCrown(new System.Random(200 + v))).ToArray();
            for (int i = 0; i < 760; i++)
            {
                float z = (float)(rnd.NextDouble() * 2 - 1) * (TerrainHalf - 30);
                float side = rnd.NextDouble() < 0.5 ? -1f : 1f;
                // Lone trees near the road, denser forest further out.
                float dist = 13f + (float)System.Math.Pow(rnd.NextDouble(), 0.75) * 280f;
                if (side > 0 && Mathf.Abs(dist - 9f) < 3f) continue; // keep the power line clear
                float x = RoadCenterX + side * (RoadWidth * 0.5f + dist);
                if (Mathf.Abs(x) > TerrainHalf - 20) continue;
                var p = new Vector3(x, Height(x, z) - 0.1f, z);
                float s = 0.75f + (float)rnd.NextDouble() * 0.8f;
                var rot = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0);
                // Slight per-tree size jitter in height vs width for variety.
                var scale = new Vector3(s, s * (0.9f + (float)rnd.NextDouble() * 0.25f), s);
                if (rnd.NextDouble() < 0.55)
                {
                    merge.Add(cyl, m.bark, TRS(p + Vector3.up * 1.6f * scale.y, rot, new Vector3(0.16f * s, 1.6f * scale.y, 0.16f * s)), "trees");
                    merge.Add(pines[rnd.Next(3)], m.foliagePine, TRS(p, rot, scale), "trees");
                }
                else
                {
                    merge.Add(cyl, m.bark, TRS(p + Vector3.up * 1.7f * scale.y, rot, new Vector3(0.2f * s, 1.7f * scale.y, 0.2f * s)), "trees");
                    merge.Add(broad[rnd.Next(3)], m.foliageLeaf, TRS(p, rot, scale), "trees");
                }
            }
            for (int i = 0; i < 500; i++)
            {
                float z = (float)(rnd.NextDouble() * 2 - 1) * 260f;
                float side = rnd.NextDouble() < 0.5 ? -1f : 1f;
                float x = RoadCenterX + side * (RoadWidth * 0.5f + ShoulderWidth + 4.5f + (float)rnd.NextDouble() * 40f);
                var p = new Vector3(x, Height(x, z) - 0.15f, z);
                float r = 0.7f + (float)rnd.NextDouble() * 1.2f;
                merge.Add(broad[rnd.Next(3)], m.foliageLeaf, TRS(p + Vector3.down * r * 1.3f, Quaternion.Euler(0, (float)rnd.NextDouble() * 360, 0), new Vector3(r * 0.42f, r * 0.3f, r * 0.42f)), "bushes");
            }
            for (int i = 0; i < 6000; i++)
            {
                float z = (float)(rnd.NextDouble() * 2 - 1) * 150f;
                float side = rnd.NextDouble() < 0.5 ? -1f : 1f;
                float d = (float)System.Math.Pow(rnd.NextDouble(), 1.4) * 34f;
                float x = RoadCenterX + side * (RoadWidth * 0.5f + ShoulderWidth + 0.15f + d);
                var p = new Vector3(x, Height(x, z) - 0.02f, z);
                float s = 0.6f + (float)rnd.NextDouble() * 0.9f;
                merge.Add(clump, m.grass, TRS(p, Quaternion.Euler(0, (float)rnd.NextDouble() * 180, 0), new Vector3(s, s * (0.8f + (float)rnd.NextDouble() * 0.6f), s)), "grass", false);
            }

            // ---- Distant mountains (two layers for aerial perspective) and snow caps
            var mParent = mountains != null ? mountains : outdoor;
            Single("Mountains Near", mParent, Save(MountainRing(430f, 22f, 70f, 1.3f, false), "MountainsNear"), m.mountainNear, false, false);
            Single("Mountains Far", mParent, Save(MountainRing(490f, 50f, 120f, 0.7f, false), "MountainsFar"), m.mountainFar, false, false);
            Single("Snow Caps", mParent, Save(MountainRing(489f, 50f, 120f, 0.7f, true), "SnowCaps"), m.snow, false, false);

            merge.Build(outdoor);

            // ---- Clouds (own environment object so night presets can hide them)
            if (clouds != null)
                Single("Cloud Layer", clouds, Save(CloudDome(), "CloudDome"), m.clouds, false, false);

            AssetDatabase.SaveAssets();
        }

        private static Vector3 Sag(Vector3 a, Vector3 b, float t)
        {
            var p = Vector3.Lerp(a, b, t);
            p.y -= 4f * 0.9f * t * (1f - t); // ~0.9 m sag at mid-span
            return p;
        }

        private static void BuildSigns(Transform outdoor, Mats m, float rightEdge)
        {
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var theme = ShowroomBuilder.CreateTheme();

            // Speed limit, facing traffic in our lane (traffic drives towards +Z).
            var speed = new GameObject("Sign Speed Limit").transform;
            speed.SetParent(outdoor, false);
            speed.localPosition = new Vector3(rightEdge + 0.4f, 0, 34f);
            Single("Post", speed, cube, m.signMetal, true, false, new Vector3(0, 1.2f, 0.04f), new Vector3(0.07f, 2.4f, 0.07f));
            Single("Back", speed, Lathe(new[] { new Vector2(0.38f, -0.012f), new Vector2(0.38f, 0.012f) }, 32, true), m.signMetal, true, false, new Vector3(0, 2.25f, 0.015f), Vector3.one, Quaternion.Euler(90, 0, 0));
            Single("Face", speed, quad, m.signSpeed, true, false, new Vector3(0, 2.25f, -0.002f), new Vector3(0.76f, 0.76f, 1));
            var t = Text(speed, "80", new Vector3(0, 2.25f, -0.006f), new Vector2(0.5f, 0.36f), new Color(0.05f, 0.05f, 0.05f));
            t.fontStyle = FontStyles.Bold;

            // Green direction sign with the brand.
            var dir = new GameObject("Sign Direction").transform;
            dir.SetParent(outdoor, false);
            dir.localPosition = new Vector3(rightEdge + 1.2f, 0, 95f);
            for (int s = -1; s <= 1; s += 2)
                Single("Post", dir, cube, m.signMetal, true, false, new Vector3(s * 1.1f, 1.6f, 0.06f), new Vector3(0.09f, 3.2f, 0.09f));
            Single("Back", dir, cube, m.signMetal, true, false, new Vector3(0, 2.75f, 0.03f), new Vector3(3.0f, 1.3f, 0.04f));
            Single("Face", dir, quad, m.signGreen, true, false, new Vector3(0, 2.75f, 0.005f), new Vector3(3.0f, 1.3f, 1));
            var brand = Text(dir, "SHYEN BOX", new Vector3(-0.2f, 3.0f, 0f), new Vector2(2.3f, 0.42f), Color.white);
            ShowroomBuilder.AddBrand(brand.gameObject, BrandText.Role.BrandName);
            brand.GetComponent<BrandText>().accentLastWord = false;
            brand.GetComponent<BrandText>().Refresh();
            var sub = Text(dir, "Vehicle Studio", new Vector3(-0.2f, 2.5f, 0f), new Vector2(2.3f, 0.3f), Color.white);
            ShowroomBuilder.AddBrand(sub.gameObject, BrandText.Role.Subtitle);
            sub.GetComponent<BrandText>().upperCase = false;
            var km = Text(dir, "2 km", new Vector3(1.15f, 2.5f, 0f), new Vector2(0.55f, 0.3f), Color.white);
            km.fontStyle = FontStyles.Bold;
        }

        private static TextMeshPro Text(Transform parent, string text, Vector3 pos, Vector2 size, Color color)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var t = go.AddComponent<TextMeshPro>();
            var theme = ShowroomBuilder.CreateTheme();
            if (theme.font != null) t.font = theme.font;
            t.text = text;
            t.rectTransform.sizeDelta = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.05f;
            t.fontSizeMax = 40f;
            t.enableWordWrapping = false;
            t.alignment = TextAlignmentOptions.Center;
            t.color = color;
            return t;
        }

        private static GameObject Single(string name, Transform parent, Mesh mesh, Material mat, bool shadows, bool receive,
            Vector3? pos = null, Vector3? scale = null, Quaternion? rot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos ?? Vector3.zero;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale ?? Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = receive || shadows;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static Matrix4x4 TRS(Vector3 p, Quaternion r, Vector3 s) => Matrix4x4.TRS(p, r, s);

        // ------------------------------------------------------------------ merging

        private class Merger
        {
            private readonly Dictionary<(Material, string, int, int), List<CombineInstance>> parts = new Dictionary<(Material, string, int, int), List<CombineInstance>>();
            private readonly Dictionary<string, bool> shadows = new Dictionary<string, bool>();

            public void Add(Mesh mesh, Material mat, Matrix4x4 m, string group, bool castShadows = true)
            {
                var p = m.GetColumn(3);
                var key = (mat, group, Mathf.FloorToInt(p.x / 120f), Mathf.FloorToInt(p.z / 120f));
                if (!parts.TryGetValue(key, out var list)) parts[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, transform = m });
                shadows[group] = castShadows;
            }

            public void Build(Transform parent)
            {
                var roots = new Dictionary<string, Transform>();
                int n = 0;
                foreach (var kv in parts)
                {
                    var (mat, group, cx, cz) = kv.Key;
                    if (!roots.TryGetValue(group, out var root))
                    {
                        root = new GameObject(Pretty(group)).transform;
                        root.SetParent(parent, false);
                        roots[group] = root;
                    }
                    var list = kv.Value;
                    // Keep each mesh comfortably sized.
                    for (int start = 0; start < list.Count; start += 1500)
                    {
                        var slice = list.Skip(start).Take(1500).ToArray();
                        var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                        mesh.CombineMeshes(slice, true, true);
                        mesh.RecalculateBounds();
                        Save(mesh, $"{group}_{cx}_{cz}_{mat.name}_{start}_{n++}");
                        Single($"{Pretty(group)} {cx},{cz}", root, mesh, mat, shadows[group], true);
                    }
                }
            }

            private static string Pretty(string g) => char.ToUpper(g[0]) + g.Substring(1);
        }

        private static Mesh Save(Mesh mesh, string name)
        {
            mesh.name = name;
            if (!File.Exists(MeshAsset)) AssetDatabase.CreateAsset(mesh, MeshAsset);
            else AssetDatabase.AddObjectToAsset(mesh, MeshAsset);
            return mesh;
        }

        // ------------------------------------------------------------------ meshes

        private static List<float> Axis(float center, float half, float[] bands, float[] steps)
        {
            var list = new SortedSet<float>();
            foreach (var sgn in new[] { -1f, 1f })
            {
                float d = 0;
                int b = 0;
                while (d < half)
                {
                    list.Add(center + sgn * d);
                    while (b < bands.Length - 1 && d >= bands[b]) b++;
                    d += steps[b];
                }
                list.Add(center + sgn * half);
            }
            return list.Where(v => v >= center - half && v <= center + half).ToList();
        }

        private static Mesh TerrainMesh()
        {
            // Fine near the road (ditch, verge), coarse in the distance.
            var xs = Axis(RoadCenterX, TerrainHalf, new[] { 4f, 12f, 24f, 70f, 200f, 9999f }, new[] { 1.85f, 0.6f, 1.5f, 4f, 12f, 40f })
                .Where(x => x <= TerrainHalf && x >= -TerrainHalf).ToList();
            var zs = Axis(0, TerrainHalf, new[] { 60f, 200f, 9999f }, new[] { 2.5f, 8f, 30f });
            var v = new Vector3[xs.Count * zs.Count];
            var uv = new Vector2[v.Length];
            for (int j = 0; j < zs.Count; j++)
                for (int i = 0; i < xs.Count; i++)
                {
                    float x = xs[i], z = zs[j];
                    v[j * xs.Count + i] = new Vector3(x, Height(x, z), z);
                    uv[j * xs.Count + i] = new Vector2(x / (TerrainHalf * 2) + 0.5f, z / (TerrainHalf * 2) + 0.5f);
                }
            var tri = new List<int>();
            for (int j = 0; j < zs.Count - 1; j++)
                for (int i = 0; i < xs.Count - 1; i++)
                {
                    int a = j * xs.Count + i, b = a + 1, c = a + xs.Count, d = c + 1;
                    tri.AddRange(new[] { a, c, b, b, c, d });
                }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 };
            m.vertices = v; m.uv = uv; m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Flat strip along Z; UV u across (0..1), v along (metres / repeat).</summary>
        private static Mesh Strip(float cx, float width, float y, float repeat, bool fineAcross)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            int across = fineAcross ? 4 : 1;
            const float step = 20f;
            int rows = Mathf.CeilToInt(RoadHalfLength * 2 / step);
            for (int j = 0; j <= rows; j++)
            {
                float z = -RoadHalfLength + j * step;
                for (int i = 0; i <= across; i++)
                {
                    float u = i / (float)across;
                    v.Add(new Vector3(cx - width * 0.5f + u * width, y, z));
                    uv.Add(new Vector2(u, z / repeat));
                }
            }
            int w = across + 1;
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < across; i++)
                {
                    int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
                    tri.AddRange(new[] { a, c, b, b, c, d });
                }
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        private static Mesh Lathe(Vector2[] profile, int seg, bool caps)
        {
            var v = new List<Vector3>(); var tri = new List<int>(); var uv = new List<Vector2>();
            for (int s = 0; s <= seg; s++)
            {
                float a = s / (float)seg * Mathf.PI * 2;
                for (int p = 0; p < profile.Length; p++)
                {
                    v.Add(new Vector3(Mathf.Cos(a) * profile[p].x, profile[p].y, Mathf.Sin(a) * profile[p].x));
                    uv.Add(new Vector2(s / (float)seg, p / (float)(profile.Length - 1)));
                }
            }
            int n = profile.Length;
            for (int s = 0; s < seg; s++)
                for (int p = 0; p < n - 1; p++)
                {
                    int a = s * n + p, b = a + n;
                    tri.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            if (caps)
            {
                if (profile[0].x > 0)
                {
                    int c = v.Count; v.Add(new Vector3(0, profile[0].y, 0)); uv.Add(new Vector2(0.5f, 0));
                    for (int s = 0; s < seg; s++) tri.AddRange(new[] { c, s * n, (s + 1) * n });
                }
                var last = profile[n - 1];
                if (last.x > 0)
                {
                    int c = v.Count; v.Add(new Vector3(0, last.y, 0)); uv.Add(new Vector2(0.5f, 1));
                    for (int s = 0; s < seg; s++) tri.AddRange(new[] { c, (s + 1) * n + n - 1, s * n + n - 1 });
                }
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Adds a camera-independent foliage card; normals point away from the crown centre (soft, volumetric shading).</summary>
        private static void Card(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri, Vector3 c, Quaternion r, float w, float h, Vector3 crown, Vector2 uv0, Vector2 uvSize, float normalUp = 0.35f)
        {
            int b = v.Count;
            var corners = new[] { new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0), new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0) };
            var uvs = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            for (int i = 0; i < 4; i++)
            {
                var p = c + r * corners[i];
                v.Add(p);
                n.Add(((p - crown).normalized + Vector3.up * normalUp).normalized);
                uv.Add(uv0 + Vector2.Scale(uvs[i], uvSize));
            }
            tri.AddRange(new[] { b, b + 2, b + 1, b + 2, b + 3, b + 1 });
        }

        private static Mesh FinishCards(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri)
        {
            var m = new Mesh();
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Leafy crown: ~26 randomly oriented leaf-cluster cards on an ellipsoid (origin = tree base).</summary>
        private static Mesh BroadleafCrown(System.Random r)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            var crown = new Vector3(0, 5.6f, 0);
            var radii = new Vector3(2.9f, 2.5f, 2.9f);
            for (int i = 0; i < 26; i++)
            {
                var d = RandDir(r).normalized;
                float k = 0.45f + 0.55f * (float)r.NextDouble();
                var c = crown + Vector3.Scale(d, radii) * k;
                var rot = Quaternion.LookRotation(RandDir(r).normalized + d * 0.5f);
                float size = 2.2f + (float)r.NextDouble() * 1.4f;
                Card(v, n, uv, tri, c, rot, size, size, crown + Vector3.down * 0.6f, new Vector2(r.Next(2) * 0.5f, 0), new Vector2(0.5f, 1f));
            }
            return FinishCards(v, n, uv, tri);
        }

        /// <summary>Conifer: whorls of drooping branch cards that shrink towards the top.</summary>
        private static Mesh PineCrown(System.Random r)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            const int tiers = 9;
            for (int t = 0; t < tiers; t++)
            {
                float k = t / (tiers - 1f);
                float y = 1.8f + k * 8.4f;
                float len = Mathf.Lerp(2.9f, 0.7f, k) * (0.9f + 0.2f * (float)r.NextDouble());
                int arms = t == tiers - 1 ? 4 : t > tiers - 4 ? 6 : 8;
                float phase = (float)r.NextDouble() * 360f;
                for (int a = 0; a < arms; a++)
                {
                    float ang = phase + a * 360f / arms;
                    var dir = Quaternion.Euler(0, ang, 0) * Vector3.forward;
                    float droop = 22f + 14f * (float)r.NextDouble();
                    float dr = droop * Mathf.Deg2Rad;
                    var b = (dir * Mathf.Cos(dr) + Vector3.down * Mathf.Sin(dr)).normalized;   // along the branch
                    var side = Vector3.Cross(Vector3.up, dir).normalized;
                    var c = new Vector3(0, y, 0) + b * (len * 0.5f);
                    var axis = new Vector3(0, y + 1.2f, 0);
                    // Flat card (seen from below/above) and a vertical card along the same branch.
                    // LookRotation(f, u) has local X = u × f; choosing u = f × b makes X = b (texture base at the trunk).
                    var f1 = Vector3.Cross(b, side).normalized;
                    Card(v, n, uv, tri, c, Quaternion.LookRotation(f1, Vector3.Cross(f1, b)), len, len * 0.55f, axis, Vector2.zero, Vector2.one, 0.5f);
                    var f2 = side;
                    Card(v, n, uv, tri, c + Vector3.up * 0.12f, Quaternion.LookRotation(f2, Vector3.Cross(f2, b)), len * 0.9f, len * 0.45f, axis, Vector2.zero, Vector2.one, 0.5f);
                }
            }
            // Leader at the top.
            for (int k = 0; k < 2; k++)
                Card(v, n, uv, tri, new Vector3(0, 10.6f, 0), Quaternion.Euler(0, k * 90f, 90), 1.6f, 0.7f, new Vector3(0, 9.6f, 0), Vector2.zero, Vector2.one, 0.5f);
            return FinishCards(v, n, uv, tri);
        }

        private static Vector3 RandDir(System.Random r) => new Vector3((float)r.NextDouble() * 2 - 1, (float)r.NextDouble() * 2 - 1, (float)r.NextDouble() * 2 - 1) + new Vector3(0, 0, 0.0001f);

        /// <summary>Three crossed quads with an alpha-cut grass texture.</summary>
        private static Mesh GrassClump()
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var n = new List<Vector3>();
            for (int k = 0; k < 3; k++)
            {
                var rot = Quaternion.Euler(0, k * 60f, 0);
                int b = v.Count;
                v.Add(rot * new Vector3(-0.35f, 0, 0)); v.Add(rot * new Vector3(0.35f, 0, 0));
                v.Add(rot * new Vector3(-0.35f, 0.55f, 0)); v.Add(rot * new Vector3(0.35f, 0.55f, 0));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
                for (int i = 0; i < 4; i++) n.Add(Vector3.up); // up-facing normals: soft, even grass lighting
                tri.AddRange(new[] { b, b + 2, b + 1, b + 2, b + 3, b + 1 });
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh MountainRing(float r, float minH, float maxH, float freq, bool caps)
        {
            const int seg = 220;
            var v = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2;
                float h = minH + (maxH - minH) * Mathf.Pow(Fbm(i * 0.05f * freq + r, 3.1f, 3), 1.7f) * 1.6f;
                h = Mathf.Min(h, maxH);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                if (caps)
                {
                    float start = Mathf.Max(h * 0.8f, minH + (maxH - minH) * 0.55f);
                    v.Add(dir * r + Vector3.up * Mathf.Min(start, h));
                    v.Add(dir * r + Vector3.up * h);
                }
                else
                {
                    v.Add(dir * (r + 60f) + Vector3.down * 6f);
                    v.Add(dir * r + Vector3.up * h);
                }
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = a + 2;
                tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Inward-facing sky dome band carrying the cloud texture (fades out at the horizon).</summary>
        private static Mesh CloudDome()
        {
            const int seg = 64, rings = 10;
            const float r = 900f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int j = 0; j <= rings; j++)
            {
                float el = Mathf.Lerp(1f, 70f, j / (float)rings) * Mathf.Deg2Rad;
                for (int i = 0; i <= seg; i++)
                {
                    float az = i / (float)seg * Mathf.PI * 2;
                    v.Add(new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el) * 0.35f, Mathf.Cos(el) * Mathf.Sin(az)) * r);
                    uv.Add(new Vector2(i / (float)seg * 4f, j / (float)rings));
                }
            }
            int w = seg + 1;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
                    tri.AddRange(new[] { a, b, c, b, d, c });
                }
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ materials

        private static Mats Materials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Material M(string name, Shader sh, Color c, float smooth, float metal = 0f)
            {
                string path = $"{Folder}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
                mat.shader = sh;
                mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                return mat;
            }
            void Keywords(Material mat) => BaseShaderGUI.SetMaterialKeywords(mat, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);

            var m = new Mats();

            // Road: albedo with smoothness in alpha + normal map.
            m.road = M("SB_Road_Asphalt_v2", lit, Color.white, 0.62f);
            m.road.SetTexture("_BaseMap", RoadAlbedo());
            m.road.SetFloat("_SmoothnessTextureChannel", 1f);
            m.road.SetTexture("_BumpMap", RoadNormal());
            m.road.SetFloat("_BumpScale", 0.7f);
            Keywords(m.road);

            m.shoulder = M("SB_Road_Gravel_v2", lit, Color.white, 0.12f);
            m.shoulder.SetTexture("_BaseMap", Tex("SB_Gravel_v2", 256, 256, true, (x, y) =>
            {
                float n = Fbm(x * 0.05f, y * 0.05f, 3);
                float stone = Mathf.PerlinNoise(x * 0.35f, y * 0.35f);
                float g = 0.3f + 0.12f * n + (stone > 0.62f ? 0.1f : 0f) - (stone < 0.3f ? 0.06f : 0f);
                return new Color(g * 1.02f, g, g * 0.94f);
            }));
            Keywords(m.shoulder);

            // Terrain: macro colour (meadow, dry patches, dirt near the verge) + close-up detail.
            m.terrain = M("SB_Terrain_v2", lit, Color.white, 0.1f);
            m.terrain.SetTexture("_BaseMap", Tex("SB_TerrainMacro_v2", 1024, 1024, false, (x, y) =>
            {
                float wx = (x / 1023f - 0.5f) * TerrainHalf * 2, wz = (y / 1023f - 0.5f) * TerrainHalf * 2;
                float n = Fbm(wx * 0.01f, wz * 0.01f, 4), dry = Fbm(wx * 0.004f + 7, wz * 0.004f + 3, 3);
                var grass = Color.Lerp(new Color(0.2f, 0.32f, 0.11f), new Color(0.34f, 0.44f, 0.17f), n);
                grass = Color.Lerp(grass, new Color(0.5f, 0.47f, 0.25f), Mathf.SmoothStep(0.55f, 0.75f, dry));
                float d = Mathf.Abs(wx - RoadCenterX) - (RoadWidth * 0.5f + ShoulderWidth);
                var verge = new Color(0.27f, 0.3f, 0.15f);
                return Color.Lerp(verge, grass, Mathf.InverseLerp(0.5f, 5f, d));
            }));
            m.terrain.SetTexture("_DetailAlbedoMap", Tex("SB_TerrainDetail_v2", 256, 256, true, (x, y) =>
            {
                float n = Fbm(x * 0.09f, y * 0.09f, 3) * 0.6f + Mathf.PerlinNoise(x * 0.6f, y * 0.25f) * 0.4f;
                float g = Mathf.Lerp(0.34f, 0.66f, n);
                return new Color(g, g, g);
            }));
            m.terrain.SetTextureScale("_DetailAlbedoMap", new Vector2(450f, 450f));
            m.terrain.SetFloat("_DetailAlbedoMapScale", 1f);
            Keywords(m.terrain);
            m.terrain.EnableKeyword("_DETAIL_MULX2");

            m.rail = M("SB_Road_Steel", lit, new Color(0.6f, 0.62f, 0.64f), 0.5f, 0.85f);
            m.postWhite = M("SB_Post_White", lit, new Color(0.88f, 0.88f, 0.86f), 0.35f);
            m.postBlack = M("SB_Post_Black", lit, new Color(0.03f, 0.03f, 0.03f), 0.3f);
            m.reflector = M("SB_Post_Reflector", lit, new Color(1f, 0.5f, 0.05f), 0.8f);
            m.reflector.EnableKeyword("_EMISSION");
            m.reflector.SetColor("_EmissionColor", new Color(0.5f, 0.22f, 0.02f));
            m.wood = M("SB_Pole_Wood", lit, new Color(0.3f, 0.23f, 0.17f), 0.12f);
            m.wire = M("SB_Wire", lit, new Color(0.05f, 0.05f, 0.05f), 0.4f, 0.5f);
            m.lampHead = M("SB_Lamp_Head", lit, new Color(0.15f, 0.15f, 0.16f), 0.5f, 0.6f);
            m.lampGlow = M("SB_Lamp_Glow", unlit, new Color(2.6f, 2.1f, 1.4f), 0f);
            m.bark = M("SB_Tree_Bark", lit, new Color(0.22f, 0.16f, 0.11f), 0.08f);
            m.pineA = M("SB_Tree_Pine", lit, new Color(0.07f, 0.17f, 0.09f), 0.1f);
            m.pineB = M("SB_Tree_Pine_B", lit, new Color(0.09f, 0.2f, 0.1f), 0.1f);
            m.pineC = M("SB_Tree_Pine_C", lit, new Color(0.11f, 0.19f, 0.08f), 0.1f);
            m.leafA = M("SB_Tree_Leaf", lit, new Color(0.18f, 0.32f, 0.11f), 0.15f);
            m.leafB = M("SB_Tree_Leaf_Warm", lit, new Color(0.3f, 0.36f, 0.12f), 0.15f);
            m.bush = M("SB_Bush", lit, new Color(0.15f, 0.26f, 0.09f), 0.12f);
            m.mountainNear = M("SB_Mountain", lit, new Color(0.3f, 0.36f, 0.33f), 0.05f);
            m.mountainFar = M("SB_Mountain_Far", lit, new Color(0.42f, 0.47f, 0.55f), 0.05f);
            m.snow = M("SB_Mountain_Snow", lit, new Color(0.92f, 0.94f, 0.97f), 0.3f);
            m.signMetal = M("SB_Sign_Metal", lit, new Color(0.55f, 0.57f, 0.6f), 0.45f, 0.8f);

            // Tree foliage cards: alpha-cut, double sided, cast alpha-tested shadows.
            Material Foliage(string name, Texture2D tex, Color tint)
            {
                var f = M(name, lit, tint, 0.18f);
                f.SetTexture("_BaseMap", tex);
                f.SetFloat("_AlphaClip", 1f);
                f.SetFloat("_Cutoff", 0.45f);
                f.SetFloat("_Cull", 0f);
                f.SetFloat("_SpecularHighlights", 0f);
                f.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                Keywords(f);
                return f;
            }
            m.foliageLeaf = Foliage("SB_Tree_LeafCards", LeafClusterTexture(), new Color(0.78f, 0.86f, 0.7f));
            m.foliagePine = Foliage("SB_Tree_PineCards", PineBranchTexture(), new Color(0.72f, 0.82f, 0.72f));

            // Grass clumps: alpha-cut blades, double sided.
            m.grass = M("SB_Grass_Clump", lit, new Color(0.62f, 0.78f, 0.4f), 0.15f);
            m.grass.SetTexture("_BaseMap", GrassTexture());
            m.grass.SetFloat("_AlphaClip", 1f);
            m.grass.SetFloat("_Cutoff", 0.4f);
            m.grass.SetFloat("_Cull", 0f);
            Keywords(m.grass);

            m.signSpeed = M("SB_Sign_Speed", lit, Color.white, 0.5f);
            m.signSpeed.SetTexture("_BaseMap", Tex("SB_Sign_Speed", 256, 256, true, (x, y) =>
            {
                float d = new Vector2(x - 127.5f, y - 127.5f).magnitude / 127.5f;
                if (d > 1f) return new Color(0, 0, 0, 0);
                return d > 0.8f ? new Color(0.78f, 0.06f, 0.06f, 1) : new Color(0.96f, 0.96f, 0.95f, 1);
            }, alpha: true));
            m.signSpeed.SetFloat("_AlphaClip", 1f);
            m.signSpeed.SetFloat("_Cutoff", 0.5f);
            Keywords(m.signSpeed);

            m.signGreen = M("SB_Sign_Green", lit, Color.white, 0.5f);
            m.signGreen.SetTexture("_BaseMap", Tex("SB_Sign_Green", 512, 224, true, (x, y) =>
            {
                bool border = x < 10 || x > 501 || y < 10 || y > 213;
                bool inner = x < 14 || x > 497 || y < 14 || y > 209;
                return border ? new Color(0.02f, 0.25f, 0.13f) : inner ? Color.white : new Color(0.03f, 0.36f, 0.19f);
            }));
            Keywords(m.signGreen);

            m.clouds = M("SB_Clouds", unlit, new Color(1f, 1f, 1f, 0.95f), 0f);
            m.clouds.SetTexture("_BaseMap", CloudTexture());
            m.clouds.SetFloat("_Surface", 1f);
            m.clouds.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.clouds.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.clouds.SetFloat("_ZWrite", 0f);
            m.clouds.SetFloat("_Cull", 0f);
            m.clouds.SetOverrideTag("RenderType", "Transparent");
            m.clouds.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.clouds.renderQueue = (int)RenderQueue.Transparent - 100;

            foreach (var mat in new[] { m.reflector }) Keywords(mat);
            AssetDatabase.SaveAssets();
            return m;
        }

        // ------------------------------------------------------------------ textures

        private static Texture2D Tex(string name, int w, int h, bool repeat, System.Func<int, int, Color> f, bool alpha = false, bool normal = false)
        {
            string path = $"{Folder}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var tex = new Texture2D(w, h, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false, normal);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.anisoLevel = 8;
            ti.alphaIsTransparency = alpha && !normal;
            if (normal) ti.textureType = TextureImporterType.NormalMap;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.crunchedCompression = true;
            ti.compressionQuality = 70;
            WebGLSettings.ApplyWebTextureOverride(ti, normal);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private const int RoadW = 512, RoadH = 1664; // 7.4 m × 24 m ≈ 1.4 cm per pixel

        /// <summary>Asphalt height (aggregate) — shared by albedo and normal map.</summary>
        private static float AsphaltHeight(int x, int y)
        {
            float n = Fbm(x * 0.21f, y * 0.21f, 2);
            uint h = (uint)(x * 73856093 ^ y * 19349663);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            float grain = (h & 1023) / 1023f;
            return n * 0.6f + grain * 0.4f;
        }

        private static Texture2D RoadAlbedo()
        {
            float mPerPxU = RoadWidth / RoadW, mPerPxV = TextureLength / RoadH;
            var rnd = new System.Random(7);
            // Cracks: random walks (stored as a pixel mask).
            var crack = new bool[RoadW * RoadH];
            for (int c = 0; c < 9; c++)
            {
                float x = rnd.Next(RoadW), y = rnd.Next(RoadH), a = (float)rnd.NextDouble() * 6.28f;
                int len = 150 + rnd.Next(400);
                for (int i = 0; i < len; i++)
                {
                    a += ((float)rnd.NextDouble() - 0.5f) * 0.6f;
                    x += Mathf.Cos(a); y += Mathf.Sin(a) * 1.6f;
                    int ix = Mathf.RoundToInt(x), iy = ((Mathf.RoundToInt(y) % RoadH) + RoadH) % RoadH;
                    if (ix < 2 || ix >= RoadW - 2) break;
                    crack[iy * RoadW + ix] = true;
                    crack[iy * RoadW + ix + 1] = true;
                }
            }
            var patch = new RectInt(rnd.Next(60, 300), rnd.Next(100, 1200), 120 + rnd.Next(80), 160 + rnd.Next(160));

            return Tex("SB_Road_Albedo_v2", RoadW, RoadH, true, (x, y) =>
            {
                float u = x * mPerPxU, v = y * mPerPxV;
                float h = AsphaltHeight(x, y);
                float g = 0.13f + 0.09f * h + 0.035f * (Fbm(u * 0.6f, v * 0.25f, 3) - 0.5f);
                float smooth = 0.32f + 0.08f * h;

                // Tyre-polished wheel tracks in both lanes: darker and glossier.
                float lane = u < RoadWidth * 0.5f ? RoadWidth * 0.25f : RoadWidth * 0.75f;
                float tr = Mathf.Min(Mathf.Abs(u - (lane - 0.82f)), Mathf.Abs(u - (lane + 0.82f)));
                float track = 1f - Mathf.SmoothStep(0.12f, 0.42f, tr);
                g -= 0.03f * track; smooth += 0.16f * track;
                // Oil drip line in the middle of each lane.
                float oil = 1f - Mathf.SmoothStep(0.05f, 0.4f, Mathf.Abs(u - lane));
                g -= 0.025f * oil * Fbm(v * 0.8f, u, 2);

                if (patch.Contains(new Vector2Int(x, y))) { g = 0.1f + 0.06f * h; smooth = 0.3f; }
                if (crack[y * RoadW + x]) { g = 0.05f; smooth = 0.5f; }

                // Painted markings with wear.
                float wear = Fbm(u * 4f, v * 4f, 3);
                bool edge = (u > 0.15f && u < 0.3f) || (u > RoadWidth - 0.3f && u < RoadWidth - 0.15f);
                float vm = v % 12f;
                bool dash = Mathf.Abs(u - RoadWidth * 0.5f) < 0.075f && vm > 1f && vm < 4f;
                if ((edge || dash) && wear > 0.33f)
                {
                    float paint = Mathf.Lerp(0.62f, 0.86f, Mathf.InverseLerp(0.33f, 0.6f, wear)) - 0.05f * h;
                    return new Color(paint, paint, paint * 0.97f, 0.55f);
                }
                return new Color(g, g, g * 1.02f, Mathf.Clamp01(smooth));
            }, alpha: true);
        }

        private static Texture2D RoadNormal()
        {
            const float strength = 2.2f;
            return Tex("SB_Road_Normal_v2", RoadW, RoadH, true, (x, y) =>
            {
                float hl = AsphaltHeight((x - 1 + RoadW) % RoadW, y), hr = AsphaltHeight((x + 1) % RoadW, y);
                float hd = AsphaltHeight(x, (y - 1 + RoadH) % RoadH), hu = AsphaltHeight(x, (y + 1) % RoadH);
                var n = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }, normal: true);
        }

        /// <summary>Two leaf-cluster atlases side by side (512×256): hundreds of small leaves, denser in the middle.</summary>
        private static Texture2D LeafClusterTexture()
        {
            const int W = 512, H = 256;
            var px = new Color[W * H];
            var rnd = new System.Random(42);
            for (int half = 0; half < 2; half++)
            {
                var baseCol = half == 0 ? new Color(0.16f, 0.3f, 0.08f) : new Color(0.24f, 0.34f, 0.1f);
                for (int l = 0; l < 900; l++)
                {
                    // Radial distribution, more leaves near the centre, irregular outline.
                    double ang = rnd.NextDouble() * Mathf.PI * 2, rad = System.Math.Sqrt(rnd.NextDouble()) * 118;
                    float cx = half * 256 + 128 + (float)(System.Math.Cos(ang) * rad), cy = 128 + (float)(System.Math.Sin(ang) * rad);
                    float lw = 3.5f + (float)rnd.NextDouble() * 3f, lh = lw * 1.9f, la = (float)(rnd.NextDouble() * Mathf.PI);
                    float shade = 0.6f + 0.6f * (float)rnd.NextDouble() + (cy - 128) / 300f;
                    var col = new Color(baseCol.r * shade * (0.9f + 0.2f * (float)rnd.NextDouble()), baseCol.g * shade, baseCol.b * shade, 1);
                    int r0 = Mathf.CeilToInt(lh);
                    for (int dy = -r0; dy <= r0; dy++)
                        for (int dx = -r0; dx <= r0; dx++)
                        {
                            int x = Mathf.RoundToInt(cx) + dx, y = Mathf.RoundToInt(cy) + dy;
                            if (x < half * 256 + 1 || x >= half * 256 + 255 || y < 1 || y >= H - 1) continue;
                            float ux = dx * Mathf.Cos(la) + dy * Mathf.Sin(la), uy = -dx * Mathf.Sin(la) + dy * Mathf.Cos(la);
                            float e = (ux * ux) / (lw * lw) + (uy * uy) / (lh * lh);
                            if (e > 1f) continue;
                            // Midrib slightly lighter.
                            var c = Mathf.Abs(ux) < 0.6f ? col * 1.15f : col;
                            c.a = 1;
                            px[y * W + x] = c;
                        }
                }
                // Twigs.
                for (int t = 0; t < 7; t++)
                {
                    float a = (float)(rnd.NextDouble() * Mathf.PI * 2);
                    for (float d = 0; d < 100; d += 0.5f)
                    {
                        int x = half * 256 + 128 + Mathf.RoundToInt(Mathf.Cos(a) * d), y = 128 + Mathf.RoundToInt(Mathf.Sin(a) * d);
                        if (x <= half * 256 || x >= half * 256 + 255 || y <= 0 || y >= H) break;
                        if (px[y * W + x].a < 0.5f) px[y * W + x] = new Color(0.2f, 0.15f, 0.1f, 1);
                    }
                }
            }
            return TexFromPixels("SB_LeafCluster_v1", W, H, px);
        }

        /// <summary>Conifer branch: twig along U with dense angled needles (256×128).</summary>
        private static Texture2D PineBranchTexture()
        {
            const int W = 256, H = 128;
            var px = new Color[W * H];
            var rnd = new System.Random(7);
            void Line(float x0, float y0, float x1, float y1, Color c, float width)
            {
                int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 2) + 1;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps, x = Mathf.Lerp(x0, x1, t), y = Mathf.Lerp(y0, y1, t);
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                        {
                            int ix = Mathf.RoundToInt(x) + dx, iy = Mathf.RoundToInt(y) + dy;
                            if (ix < 1 || ix >= W - 1 || iy < 1 || iy >= H - 1) continue;
                            if (new Vector2(dx, dy).magnitude <= width) px[iy * W + ix] = c;
                        }
                }
            }
            // Side twigs, then needles all along main twig and side twigs.
            var twigs = new List<(Vector2 a, Vector2 b)> { (new Vector2(4, 64), new Vector2(250, 64)) };
            for (int i = 0; i < 9; i++)
            {
                float x = 30 + i * 24, s = i % 2 == 0 ? 1 : -1, len = Mathf.Lerp(52, 18, i / 8f);
                twigs.Add((new Vector2(x, 64), new Vector2(x + len * 0.7f, 64 + s * len * 0.75f)));
            }
            foreach (var (a, b) in twigs)
            {
                var dir = (b - a).normalized; var nrm = new Vector2(-dir.y, dir.x);
                float len = (b - a).magnitude;
                for (float d = 0; d < len; d += 1.6f)
                {
                    var p = a + dir * d;
                    float taper = 1f - d / len * 0.5f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float nl = (9f + (float)rnd.NextDouble() * 6f) * taper;
                        var tip = p + (nrm * s * 0.8f + dir * 0.6f).normalized * nl;
                        float g = 0.7f + 0.5f * (float)rnd.NextDouble();
                        Line(p.x, p.y, tip.x, tip.y, new Color(0.07f * g, 0.17f * g, 0.08f * g, 1), 0.5f);
                    }
                }
                Line(a.x, a.y, b.x, b.y, new Color(0.18f, 0.13f, 0.09f, 1), 1f);
            }
            return TexFromPixels("SB_PineBranch_v1", W, H, px);
        }

        private static Texture2D TexFromPixels(string name, int w, int h, Color[] px)
        {
            // Bleed colour into transparent pixels so mip-mapped edges stay green instead of black fringes.
            var bled = (Color[])px.Clone();
            for (int pass = 0; pass < 4; pass++)
            {
                var src = (Color[])bled.Clone();
                for (int y = 1; y < h - 1; y++)
                    for (int x = 1; x < w - 1; x++)
                    {
                        int i = y * w + x;
                        if (src[i].a > 0.5f || bled[i].r + bled[i].g > 0) continue;
                        foreach (int j in new[] { i - 1, i + 1, i - w, i + w })
                            if (src[j].a > 0.5f || src[j].g > 0) { bled[i] = new Color(src[j].r, src[j].g, src[j].b, 0); break; }
                    }
            }
            return Tex(name, w, h, false, (x, y) => bled[y * w + x], alpha: true);
        }

        private static Texture2D GrassTexture() => Tex("SB_GrassBlades_v2", 128, 128, false, (x, y) =>
        {
            float a = 0f;
            for (int b = 0; b < 14; b++)
            {
                float bx = 8 + b * 8.4f + Mathf.Sin(b * 12.9f) * 3f;
                float top = 60 + Mathf.Abs(Mathf.Sin(b * 7.3f)) * 64;
                float lean = Mathf.Sin(b * 3.1f) * 0.25f;
                float cx = bx + lean * y;
                float width = Mathf.Lerp(3.2f, 0.3f, y / top);
                if (y < top && Mathf.Abs(x - cx) < width) a = 1f;
            }
            float shade = Mathf.Lerp(0.45f, 1f, y / 127f);
            return new Color(shade * 0.85f, shade, shade * 0.7f, a);
        }, alpha: true);

        private static Texture2D CloudTexture() => Tex("SB_Clouds_v2", 1024, 256, true, (x, y) =>
        {
            // Tileable horizontally (wraps around the dome).
            float u = x / 1024f * Mathf.PI * 2;
            float cx = Mathf.Cos(u) * 4f, cz = Mathf.Sin(u) * 4f;
            float n = 0, a = 0.5f, f = 1f, s = 0;
            for (int o = 0; o < 5; o++) { n += a * Mathf.PerlinNoise(cx * f + 10 + y * 0.012f * f, cz * f + y * 0.03f * f); s += a; a *= 0.5f; f *= 2.1f; }
            n /= s;
            float cover = Mathf.SmoothStep(0.48f, 0.72f, n);
            float horizon = Mathf.SmoothStep(0f, 0.25f, y / 255f) * (1f - Mathf.SmoothStep(0.8f, 1f, y / 255f));
            float shade = Mathf.Lerp(0.78f, 1f, Mathf.SmoothStep(0.5f, 0.8f, n));
            return new Color(shade, shade, shade * 1.02f, cover * horizon);
        }, alpha: true);
    }
}
