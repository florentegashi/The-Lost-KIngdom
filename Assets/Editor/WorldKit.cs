using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace LostKingdom.EditorTools
{
    /// <summary>
    /// Shared tools for the level builders: PBR materials from the CC0 Poly Haven textures, procedural meshes
    /// (bevelled stone blocks, rocks, columns, roots), terrain creation, lighting/fog/post-processing, particle
    /// presets, the player rig, and saving scenes into the build list.
    /// </summary>
    public static class WorldKit
    {
        public const string Gen = "Assets/LostKingdomGenerated/";
        const string PH = "Assets/ExternalAssets/Textures/PolyHaven/";

        public static void EnsureFolders()
        {
            foreach (var f in new[] { "Materials", "Meshes", "Terrain", "Textures", "Maps", "Profiles", "Prefabs" }) Directory.CreateDirectory(Gen + f);
        }

        // =====================================================================
        // Materials
        // =====================================================================
        static Material GetOrCreate(string name, string shader = "Universal Render Pipeline/Lit")
        {
            string path = Gen + "Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader.name != shader) mat.shader = Shader.Find(shader);
            return mat;
        }

        /// <summary>PBR surface from a Poly Haven texture set. metresPerTile maps world-scale UVs to texture repeats.</summary>
        public static Material Surface(string polyHaven, float metresPerTile = 2f, Color? tint = null, string name = null, float normalStrength = 1f)
        {
            var mat = GetOrCreate(name ?? "PH " + polyHaven);
            string dir = PH + polyHaven + "/" + polyHaven;
            mat.SetTexture("_BaseMap", Load<Texture2D>(dir + "_albedo.jpg"));
            mat.SetColor("_BaseColor", tint ?? Color.white);
            var n = Load<Texture2D>(dir + "_normal.jpg");
            if (n) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", normalStrength); }
            string packed = PackArm(dir + "_arm.jpg", polyHaven);
            if (packed != null)
            {
                mat.SetTexture("_MetallicGlossMap", Load<Texture2D>(packed)); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Smoothness", .85f);
                var ao = Load<Texture2D>(Gen + "Textures/" + polyHaven + "_AO.png");
                if (ao) { mat.SetTexture("_OcclusionMap", ao); mat.EnableKeyword("_OCCLUSIONMAP"); mat.SetFloat("_OcclusionStrength", 1); }
            }
            Vector2 scale = Vector2.one / Mathf.Max(.01f, metresPerTile);
            mat.SetTextureScale("_BaseMap", scale);
            EnableEmission(mat, Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material Plain(string name, Color color, float smoothness = .3f, float metallic = 0)
        {
            var mat = GetOrCreate(name);
            mat.SetColor("_BaseColor", color); mat.SetFloat("_Smoothness", smoothness); mat.SetFloat("_Metallic", metallic);
            EnableEmission(mat, Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }

/// <summary>Lit material from generated textures (UVs in metres).</summary>
        public static Material Textured(string name, Texture2D albedo, Texture2D normal, float metresPerTile, Color tint, float smoothness = .2f, float normalStrength = 1f)
        {
            var mat = GetOrCreate(name);
            mat.SetTexture("_BaseMap", albedo); mat.SetColor("_BaseColor", tint);
            if (normal) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", normalStrength); }
            mat.SetFloat("_Smoothness", smoothness); mat.SetFloat("_Metallic", 0);
            mat.SetTextureScale("_BaseMap", Vector2.one / Mathf.Max(.01f, metresPerTile));
            EnableEmission(mat, Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material Glowing(string name, Color color, float intensity)
        {
            var mat = GetOrCreate(name);
            mat.SetColor("_BaseColor", color * .6f); mat.SetFloat("_Smoothness", .8f);
            EnableEmission(mat, color * intensity);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Glyph carved into stone: albedo is the stone, emission mask is the glyph texture.</summary>
        public static Material RuneCarving(string name, Glyph glyph, Material stone)
        {
            var mat = GetOrCreate(name);
            mat.CopyPropertiesFromMaterial(stone);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            string texPath = Gen + "Textures/Glyph_" + glyph + ".png";
            if (!File.Exists(texPath))
            {
                var tex = Glyphs.Texture(glyph, 256);
                var px = tex.GetPixels(); var outPx = new Color[px.Length];
                for (int i = 0; i < px.Length; i++) outPx[i] = new Color(px[i].a, px[i].a, px[i].a, 1);
                var o = new Texture2D(256, 256, TextureFormat.RGBA32, true); o.SetPixels(outPx); o.Apply();
                File.WriteAllBytes(texPath, o.EncodeToPNG());
                AssetDatabase.ImportAsset(texPath);
            }
            mat.SetTexture("_EmissionMap", Load<Texture2D>(texPath));
            EnableEmission(mat, new Color(.5f, .9f, 1f) * .15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material Water(string name, Color deep, float smoothness = .93f)
        {
            var mat = GetOrCreate(name);
            mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); mat.SetFloat("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", deep); mat.SetFloat("_Smoothness", smoothness); mat.SetFloat("_Metallic", .1f);
            var n = Load<Texture2D>(PH + "dark_rock/dark_rock_normal.jpg");
            mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", .25f);
            mat.SetTextureScale("_BaseMap", Vector2.one / 6f);
            BaseShaderGUI.SetupMaterialBlendMode(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Prefix for particle material names, so one level can tint its particles without touching other levels.</summary>
        public static string ParticlePrefix = "";

        public static Material Particle(string name, Color color, bool additive)
        {
            name = ParticlePrefix + name;
            var mat = GetOrCreate(name, "Universal Render Pipeline/Particles/Unlit");
            mat.shaderKeywords = new string[0];
            mat.SetFloat("_Surface", 1);
            mat.SetFloat("_Blend", additive ? 2 : 0);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", SoftDot());
            mat.SetColor("_BaseColor", color);
                        EditorUtility.SetDirty(mat);
            return mat;
        }

        static void EnableEmission(Material mat, Color c)
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetColor("_EmissionColor", c);
        }

        static Texture2D softDot;
        public static Texture2D SoftDot()
        {
            if (softDot) return softDot;
            string path = Gen + "Textures/SoftDot.png";
            if (!File.Exists(path))
            {
                const int s = 64; var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(32, 32)) / 32f;
                        t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 2)));
                    }
                t.Apply(); File.WriteAllBytes(path, t.EncodeToPNG()); AssetDatabase.ImportAsset(path);
            }
            return softDot = Load<Texture2D>(path);
        }

        static string PackArm(string armPath, string key)
        {
            if (!File.Exists(armPath)) return null;
            string mg = Gen + "Textures/" + key + "_MetalGloss.png", ao = Gen + "Textures/" + key + "_AO.png";
            if (File.Exists(mg) && File.Exists(ao)) return mg;
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); src.LoadImage(File.ReadAllBytes(armPath));
            var px = src.GetPixels(); var g = new Color[px.Length]; var o = new Color[px.Length];
            // Poly Haven ARM: R = ambient occlusion, G = roughness, B = metal.
            for (int i = 0; i < px.Length; i++) { g[i] = new Color(px[i].b, 0, 0, 1 - px[i].g); o[i] = new Color(px[i].r, px[i].r, px[i].r, 1); }
            WriteLinear(mg, src.width, src.height, g); WriteLinear(ao, src.width, src.height, o);
            return mg;
        }

        static void WriteLinear(string path, int w, int h, Color[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true); tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG()); AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path); imp.sRGBTexture = false; imp.maxTextureSize = 1024; imp.SaveAndReimport();
        }

        public static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

        // =====================================================================
        // Noise
        // =====================================================================
        public static float Noise3(Vector3 p)
        {
            float a = Mathf.PerlinNoise(p.x, p.y), b = Mathf.PerlinNoise(p.y + 31.4f, p.z), c = Mathf.PerlinNoise(p.z + 17.1f, p.x + 9.2f);
            return (a + b + c) / 3f * 2 - 1;
        }

        public static float Fbm3(Vector3 p, int octaves = 4)
        {
            float sum = 0, amp = .5f, freq = 1;
            for (int i = 0; i < octaves; i++) { sum += Noise3(p * freq) * amp; amp *= .5f; freq *= 2.03f; }
            return sum;
        }

        public static float Fbm2(float x, float z, int octaves = 5, float lacunarity = 2f)
        {
            float sum = 0, amp = .5f, freq = 1, norm = 0;
            for (int i = 0; i < octaves; i++) { sum += Mathf.PerlinNoise(x * freq + i * 13.7f, z * freq - i * 7.3f) * amp; norm += amp; amp *= .5f; freq *= lacunarity; }
            return sum / norm;
        }

        // =====================================================================
        // Meshes
        // =====================================================================
        public static Mesh SaveMesh(Mesh mesh, string key)
        {
            mesh.name = key;
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            string path = Gen + "Meshes/" + key + ".asset";
            var existing = Load<Mesh>(path);
            if (existing) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); return existing; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        /// <summary>Stone block with rounded, slightly irregular edges and world-scale box UVs.</summary>
        public static Mesh Block(Vector3 size, float bevel = .06f, float roughness = .02f, int seed = 0)
        {
            string key = $"Block_{size.x:0.##}x{size.y:0.##}x{size.z:0.##}_b{bevel:0.###}_r{roughness:0.###}_s{seed}";
            if (MeshCache.TryGetValue(key, out var cached) && cached) return cached;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Vector3 half = size * .5f, inner = half - Vector3.one * bevel;
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            float seedOff = seed * 7.13f;
            foreach (var n in normals)
            {
                Vector3 u = Mathf.Abs(n.y) > .5f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
                if (u == Vector3.zero) u = Vector3.right;
                Vector3 v = Vector3.Cross(n, u);
                float du = Mathf.Abs(Vector3.Dot(size, u)), dv = Mathf.Abs(Vector3.Dot(size, v));
                int nu = Mathf.Clamp(Mathf.CeilToInt(du / .35f), 2, 24), nv = Mathf.Clamp(Mathf.CeilToInt(dv / .35f), 2, 24);
                int start = verts.Count;
                for (int j = 0; j <= nv; j++)
                    for (int i = 0; i <= nu; i++)
                    {
                        // Cluster rows near the edges so the bevel stays smooth.
                        float a = Cluster(i / (float)nu), b = Cluster(j / (float)nv);
                        Vector3 p = Vector3.Scale(n, half) + u * (a - .5f) * du + v * (b - .5f) * dv;
                        Vector3 c = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                        Vector3 dir = (p - c); dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : n;
                        Vector3 q = c + dir * bevel;
                        q += dir * (Fbm3(q * 1.7f + Vector3.one * seedOff, 3) * roughness * 2.2f);
                        verts.Add(q);
                        uvs.Add(new Vector2(Vector3.Dot(q, u), Vector3.Dot(q, v)));
                    }
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int a0 = start + j * (nu + 1) + i, a1 = a0 + 1, b0 = a0 + nu + 1, b1 = b0 + 1;
                        tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                    }
            }
            var mesh = new Mesh { indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            FixWinding(mesh);
            SmoothNormalsByPosition(mesh);
            return MeshCache[key] = SaveMesh(mesh, key);
        }

        static float Cluster(float t) { float s = t * 2 - 1; s = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), .8f); return s * .5f + .5f; }

        /// <summary>Makes every triangle face away from the mesh centre (works for convex-ish generated shapes).</summary>
        static void FixWinding(Mesh mesh)
        {
            var v = mesh.vertices; var t = mesh.triangles; Vector3 center = mesh.bounds.center;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, (a + b + c) / 3 - center) < 0) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; }
            }
            mesh.triangles = t;
        }

        /// <summary>Recalculates normals, then averages them across vertices that share a position (UV seams stay sharp-free).</summary>
        public static void SmoothNormalsByPosition(Mesh mesh)
        {
            mesh.RecalculateNormals();
            var v = mesh.vertices; var n = mesh.normals;
            var groups = new Dictionary<Vector3Int, Vector3>();
            Vector3Int K(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1000), Mathf.RoundToInt(p.y * 1000), Mathf.RoundToInt(p.z * 1000));
            for (int i = 0; i < v.Length; i++) { var k = K(v[i]); groups[k] = (groups.TryGetValue(k, out var s) ? s : Vector3.zero) + n[i]; }
            for (int i = 0; i < v.Length; i++) n[i] = groups[K(v[i])].normalized;
            mesh.normals = n;
        }

        /// <summary>Weathered boulder: noise-displaced icosphere with a flattened base.</summary>
        public static Mesh Rock(int seed, float jagged = .35f, float flatten = .25f)
        {
            string key = $"Rock_{seed}_{jagged:0.##}_{flatten:0.##}";
            if (MeshCache.TryGetValue(key, out var cached) && cached) return cached;
            var (verts, tris) = Icosphere(4);
            var rng = new Random(seed);
            Vector3 off = new Vector3(rng.Next(1000), rng.Next(1000), rng.Next(1000)) * .1f;
            Vector3 stretch = new Vector3(1 + (float)rng.NextDouble() * .5f, .7f + (float)rng.NextDouble() * .4f, 1 + (float)rng.NextDouble() * .4f);
            var uvs = new List<Vector2>();
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 p = verts[i];
                float d = 1 + Fbm3(p * 1.6f + off, 5) * jagged;
                // Faceted planes: rocks fracture along planes.
                float facet = Mathf.Abs(Noise3(p * .9f + off * 2)) * .18f;
                p = Vector3.Scale(p * (d - facet), stretch);
                if (p.y < -flatten) p.y = -flatten + (p.y + flatten) * .15f;
                verts[i] = p;
            }
            foreach (var p in verts)
            {
                Vector3 a = new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z));
                uvs.Add(a.y > a.x && a.y > a.z ? new Vector2(p.x, p.z) : a.x > a.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
            }
            var mesh = new Mesh();
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            return MeshCache[key] = SaveMesh(mesh, key);
        }

        static (List<Vector3>, List<int>) Icosphere(int subdivisions)
        {
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var v = new List<Vector3> {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < subdivisions; s++)
            {
                var cache = new Dictionary<long, int>(); var nf = new List<int>();
                int Mid(int a, int b)
                {
                    long k = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                    if (cache.TryGetValue(k, out int idx)) return idx;
                    v.Add(((v[a] + v[b]) * .5f).normalized); return cache[k] = v.Count - 1;
                }
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = nf;
            }
            return (v, f);
        }

        /// <summary>Fluted stone column; broken columns get a jagged top.</summary>
        public static Mesh Column(float radius, float height, int flutes = 12, bool broken = false, int seed = 0)
        {
            string key = $"Column_{radius:0.##}_{height:0.##}_{flutes}_{broken}_{seed}";
            if (MeshCache.TryGetValue(key, out var cached) && cached) return cached;
            int sides = flutes * 4, rings = Mathf.Max(2, Mathf.CeilToInt(height / .4f));
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var rng = new Random(seed);
            float[] topCut = new float[sides + 1];
            for (int i = 0; i <= sides; i++) topCut[i] = broken ? height - (float)(Mathf.PerlinNoise(i * .35f + seed, seed * .3f) * height * .35f) : height;
            for (int r = 0; r <= rings; r++)
                for (int i = 0; i <= sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2;
                    float y = Mathf.Min(r / (float)rings * height, topCut[i]);
                    float flute = 1 - .06f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * flutes * .5f)), .5f);
                    float wear = 1 + Fbm3(new Vector3(Mathf.Cos(a), y * .7f, Mathf.Sin(a)) * 2 + Vector3.one * seed, 3) * .06f;
                    float rr = radius * flute * wear * (1 - .06f * y / height);
                    verts.Add(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr));
                    uvs.Add(new Vector2(a * radius, y));
                }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a0 = r * (sides + 1) + i, a1 = a0 + 1, b0 = a0 + sides + 1, b1 = b0 + 1;
                    tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
            // Cap
            int center = verts.Count; float capY = broken ? height * .7f : height;
            verts.Add(new Vector3(0, capY, 0)); uvs.Add(Vector2.zero);
            int ringStart = rings * (sides + 1);
            for (int i = 0; i < sides; i++) tris.AddRange(new[] { center, ringStart + i + 1, ringStart + i });
            var mesh = new Mesh(); mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            FlipIfInward(mesh);
            return MeshCache[key] = SaveMesh(mesh, key);
        }

        static void FlipIfInward(Mesh mesh)
        {
            var n = mesh.normals; var v = mesh.vertices; float dot = 0;
            for (int i = 0; i < v.Length; i++) dot += Vector3.Dot(n[i], new Vector3(v[i].x, 0, v[i].z));
            if (dot >= 0) return;
            var t = mesh.triangles; for (int i = 0; i < t.Length; i += 3) { int tmp = t[i]; t[i] = t[i + 1]; t[i + 1] = tmp; }
            mesh.triangles = t; mesh.RecalculateNormals();
        }

        /// <summary>Tapered tube along a smooth path (tree roots, fallen branches, vines).</summary>
        public static Mesh Tube(string key, Vector3[] path, float startRadius, float endRadius, int sides = 10, int samplesPerSegment = 8)
        {
            key = "Tube_" + key;
            if (MeshCache.TryGetValue(key, out var cached) && cached) return cached;
            var pts = new List<Vector3>();
            for (int s = 0; s < path.Length - 1; s++)
                for (int k = 0; k < samplesPerSegment; k++)
                {
                    Vector3 p0 = path[Mathf.Max(0, s - 1)], p1 = path[s], p2 = path[s + 1], p3 = path[Mathf.Min(path.Length - 1, s + 2)];
                    float t = k / (float)samplesPerSegment;
                    pts.Add(.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t));
                }
            pts.Add(path[path.Length - 1]);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Vector3 up = Vector3.up; float along = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 fwd = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(fwd, Mathf.Abs(Vector3.Dot(fwd, up)) > .95f ? Vector3.right : up).normalized;
                Vector3 nrm = Vector3.Cross(side, fwd);
                float t = i / (float)(pts.Count - 1);
                float radius = Mathf.Lerp(startRadius, endRadius, Mathf.Pow(t, .8f));
                if (i > 0) along += (pts[i] - pts[i - 1]).magnitude;
                for (int j = 0; j <= sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2;
                    float bump = 1 + .12f * Mathf.PerlinNoise(along * 1.3f, j * .7f);
                    verts.Add(pts[i] + (side * Mathf.Cos(a) + nrm * Mathf.Sin(a)) * radius * bump);
                    uvs.Add(new Vector2(j / (float)sides * radius * 6.28f, along));
                }
            }
            for (int i = 0; i < pts.Count - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a0 = i * (sides + 1) + j, a1 = a0 + 1, b0 = a0 + sides + 1, b1 = b0 + 1;
                    tris.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                }
            var mesh = new Mesh(); mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            // Ensure outward normals.
            var n = mesh.normals; if (Vector3.Dot(n[1], verts[1] - pts[0]) < 0) { var t2 = mesh.triangles; for (int i = 0; i < t2.Length; i += 3) { int tmp = t2[i]; t2[i] = t2[i + 1]; t2[i + 1] = tmp; } mesh.triangles = t2; mesh.RecalculateNormals(); }
            return MeshCache[key] = SaveMesh(mesh, key);
        }

/// <summary>Conical tower roof with a slight flare at the eaves.</summary>
        public static Mesh Cone(float radius, float height, int sides = 16)
        {
            string key = $"Cone_{radius:0.##}_{height:0.##}_{sides}";
            if (MeshCache.TryGetValue(key, out var cached) && cached) return cached;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            const int rings = 6;
            for (int r = 0; r <= rings; r++)
                for (int i = 0; i <= sides; i++)
                {
                    float k = r / (float)rings, a = i / (float)sides * Mathf.PI * 2;
                    float rad = radius * (1 - k) * (1 + .12f * Mathf.Pow(1 - k, 6));
                    float y = height * Mathf.Pow(k, .9f);
                    v.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad)); uv.Add(new Vector2(a * radius, y * 1.2f));
                }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a0 = r * (sides + 1) + i, a1 = a0 + 1, b0 = a0 + sides + 1, b1 = b0 + 1;
                    t.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); FlipIfInward(mesh);
            return MeshCache[key] = SaveMesh(mesh, key);
        }

        /// <summary>Gable roof prism (length along Z) with overhanging eaves.</summary>
        public static Mesh GableRoof(float width, float length, float height)
        {
            string key = $"Roof_{width:0.##}_{length:0.##}_{height:0.##}";
            if (MeshCache.TryGetValue(key, out var cached) && cached) return cached;
            float w = width * .5f, l = length * .5f;
            Vector3 a = new Vector3(-w, 0, -l), b = new Vector3(w, 0, -l), c = new Vector3(0, height, -l), d = new Vector3(-w, 0, l), e = new Vector3(w, 0, l), f = new Vector3(0, height, l);
            var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3) { int n = v.Count; v.AddRange(new[] { p0, p1, p2, p3 }); float s = (p1 - p0).magnitude, h = (p3 - p0).magnitude; uv.AddRange(new[] { Vector2.zero, new Vector2(s, 0), new Vector2(s, h), new Vector2(0, h) }); t.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 }); }
            void Tri(Vector3 p0, Vector3 p1, Vector3 p2) { int n = v.Count; v.AddRange(new[] { p0, p1, p2 }); uv.AddRange(new[] { new Vector2(p0.x, p0.y), new Vector2(p1.x, p1.y), new Vector2(p2.x, p2.y) }); t.AddRange(new[] { n, n + 1, n + 2 }); }
            Quad(a, d, f, c); Quad(e, b, c, f); Tri(a, c, b); Tri(e, f, d); Quad(a, b, e, d);
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            FixWinding(mesh); mesh.RecalculateNormals();
            return MeshCache[key] = SaveMesh(mesh, key);
        }

        /// <summary>Flat disc mesh (water surfaces, plates).</summary>
        public static Mesh Disc(float radius, int sides = 48)
        {
            string key = $"Disc_{radius:0.##}_{sides}";
            if (MeshCache.TryGetValue(key, out var cached) && cached) return cached;
            var verts = new List<Vector3> { Vector3.zero }; var uvs = new List<Vector2> { Vector2.zero }; var tris = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2;
                float r = radius * (1 + Mathf.PerlinNoise(i * .3f, 1.7f) * .12f);
                verts.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r)); uvs.Add(new Vector2(verts[verts.Count - 1].x, verts[verts.Count - 1].z));
                if (i > 0) tris.AddRange(new[] { 0, i + 1, i });
            }
            var mesh = new Mesh(); mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            return MeshCache[key] = SaveMesh(mesh, key);
        }

        /// <summary>Faceted crystal: hexagonal shaft with pointed ends, with UVs for emission.</summary>
        public static Mesh CrystalMesh(float radius = .32f, float height = 1.5f)
        {
            string key = $"Crystal_{radius:0.##}_{height:0.##}";
            if (MeshCache.TryGetValue(key, out var cached) && cached) return cached;
            var verts = new List<Vector3>(); var tris = new List<int>();
            const int sides = 6; float shaft = height * .55f, tip = height * .3f, foot = height * .15f;
            Vector3 top = new Vector3(0, shaft * .5f + tip, 0), bottom = new Vector3(0, -shaft * .5f - foot, 0);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius, d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                Vector3 u0 = d0 + Vector3.up * shaft * .5f, u1 = d1 + Vector3.up * shaft * .5f, l0 = d0 - Vector3.up * shaft * .5f, l1 = d1 - Vector3.up * shaft * .5f;
                void Tri(Vector3 a, Vector3 b, Vector3 c) { int n = verts.Count; verts.Add(a); verts.Add(b); verts.Add(c); tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); }
                Tri(l0, u0, u1); Tri(l0, u1, l1); Tri(u0, top, u1); Tri(l0, l1, bottom);
            }
            var mesh = new Mesh(); mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
            var uv = new Vector2[verts.Count]; for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(verts[i].x + verts[i].z, verts[i].y);
            mesh.uv = uv;
            FixWinding(mesh); mesh.RecalculateNormals();
            return MeshCache[key] = SaveMesh(mesh, key);
        }

        public static Material CrystalMaterial(string name, Color color)
        {
            var mat = GetOrCreate(name);
            mat.SetColor("_BaseColor", new Color(color.r * .5f, color.g * .5f, color.b * .5f, 1)); mat.SetFloat("_Smoothness", .96f); mat.SetFloat("_Metallic", .2f);
            EnableEmission(mat, color * 2.5f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Transparent glowing rune decal (quad). notches adds the order marks of a clue under the glyph.</summary>
        public static Material GlyphDecal(string name, Glyph glyph, Color color, int notches = 0, float darkness = .12f)
        {
            string texPath = Gen + "Textures/DecalMask_" + glyph + "_" + notches + ".png";
            if (!File.Exists(texPath))
            {
                const int s = 256; var g = Glyphs.Texture(glyph, 192); var px = new Color[s * s];
                int ox = 32, oy = notches > 0 ? 56 : 32;
                for (int y = 0; y < 192; y++) for (int x = 0; x < 192; x++) { float a = g.GetPixel(x, y).a; px[(y + oy) * s + x + ox] = new Color(a, a, a, a); }
                for (int n = 0; n < notches; n++)
                {
                    float cx = s * .5f + (n - (notches - 1) * .5f) * 30, cy = 28;
                    for (int y = 0; y < 56; y++) for (int x = 0; x < s; x++)
                        {
                            float d = Mathf.Abs(x + .5f - cx) + Mathf.Abs(y + .5f - cy);
                            if (d < 11) { float a = Mathf.Clamp01(11 - d); px[y * s + x] = new Color(a, a, a, a); }
                        }
                }
                
                var o = new Texture2D(s, s, TextureFormat.RGBA32, true); o.SetPixels(px); o.Apply();
                File.WriteAllBytes(texPath, o.EncodeToPNG()); AssetDatabase.ImportAsset(texPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(texPath); imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
            }
            var mat = GetOrCreate(name);
            var tex = Load<Texture2D>(texPath);
            mat.SetFloat("_Surface", 0); mat.SetFloat("_AlphaClip", 1); mat.SetFloat("_Cutoff", .35f); mat.EnableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 0);
            mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", new Color(darkness, darkness * .9f, darkness * .8f, .92f)); mat.SetFloat("_Smoothness", .2f);
            mat.SetTexture("_EmissionMap", tex);
            EnableEmission(mat, color);
            BaseShaderGUI.SetupMaterialBlendMode(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static GameObject Decal(string name, Material mat, Transform parent, Vector3 pos, Quaternion facing, float size)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = name;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent, true);
            q.transform.SetPositionAndRotation(pos, facing); q.transform.localScale = Vector3.one * size;
            var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            return q;
        }

        // =====================================================================
        // Scene objects
        // =====================================================================
        public static GameObject Mesh(string name, Mesh mesh, Material mat, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, bool collider = true, bool convex = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            if (collider) { var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = convex; }
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        public static GameObject StoneBlock(string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 size, Material mat, int seed = 0, bool boxCollider = true, float bevel = .07f, float rough = .025f)
        {
            var go = Mesh(name, Block(size, Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * .3f), rough, seed % 4), mat, parent, pos, rot, Vector3.one, false);
            if (boxCollider) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

/// <summary>A run of masonry wall following the ground, split into chunks with weathered, uneven tops.</summary>
        public static void WallRun(string name, Transform parent, Vector3 from, Vector3 to, float height, float thickness, Material mat, Func<float, float, float> ground, int seed, float decay = .5f, float chunk = 2.4f)
        {
            Vector3 d = to - from; d.y = 0; float len = d.magnitude; Vector3 dir = d / len;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / chunk)); float w = len / n;
            for (int i = 0; i < n; i++)
            {
                float t = (i + .5f) / n;
                float k = Mathf.PerlinNoise(seed * .37f + i * .45f, seed * .11f);
                float h = height * Mathf.Clamp(1 - decay * k * 1.4f, .15f, 1);
                if (h < .4f) continue;
                Vector3 c = from + dir * (t * len);
                float g = Mathf.Min(ground(c.x - dir.x * w * .5f, c.z - dir.z * w * .5f), ground(c.x + dir.x * w * .5f, c.z + dir.z * w * .5f), ground(c.x, c.z)) - .3f;
                var size = new Vector3(thickness, h + .3f, w + .04f);
                StoneBlock(name, parent, new Vector3(c.x, g + size.y * .5f, c.z), Quaternion.LookRotation(dir), size, mat, seed + i, true, .08f, .045f);
            }
        }

        public static GameObject Prefab(string path, Transform parent, Vector3 pos, Quaternion rot, float scale = 1)
        {
            var prefab = Load<GameObject>(path);
            if (!prefab) { Debug.LogWarning("LKTEST missing prefab " + path); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(pos, rot); go.transform.localScale = Vector3.one * scale;
            return go;
        }

        public static Transform Group(string name, Transform parent = null)
        {
            var go = new GameObject(name); if (parent) go.transform.SetParent(parent, false); return go.transform;
        }

        public static Light PointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range, bool shadows = false)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        // =====================================================================
        // Particles
        // =====================================================================
        public static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Material mat, Action<ParticleSystem> configure)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.playOnAwake = true; main.loop = true;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat;
            configure(ps);
            return ps;
        }

        public static ParticleSystem Fireflies(Transform parent, Vector3 pos, Vector3 area, Color color, int count = 40)
        {
            return Particles("Fireflies", parent, pos, Particle("Firefly", color, true), ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(4, 8); m.startSpeed = .15f; m.startSize = new ParticleSystem.MinMaxCurve(.05f, .11f); m.maxParticles = count * 2;
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                var e = ps.emission; e.rateOverTime = count / 6f;
                var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = area;
                var n = ps.noise; n.enabled = true; n.strength = .5f; n.frequency = .3f;
                var c = ps.colorOverLifetime; c.enabled = true;
                c.color = new Gradient { colorKeys = new[] { new GradientColorKey(color, 0), new GradientColorKey(color, 1) }, alphaKeys = new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .2f), new GradientAlphaKey(.2f, .5f), new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) } };
            });
        }

        public static ParticleSystem Mist(Transform parent, Vector3 pos, Vector3 area, Color color, float size = 6, int count = 30)
        {
            return Particles("Mist", parent, pos, Particle("Mist", color, false), ps =>
            {
                var m = ps.main; m.startLifetime = 14; m.startSpeed = .2f; m.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size); m.maxParticles = count * 3;
                m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.simulationSpace = ParticleSystemSimulationSpace.World;
                var e = ps.emission; e.rateOverTime = count / 14f;
                var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = area;
                var c = ps.colorOverLifetime; c.enabled = true;
                c.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, alphaKeys = new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .35f), new GradientAlphaKey(1, .65f), new GradientAlphaKey(0, 1) } };
                ps.Simulate(14, true, true); ps.Play();
            });
        }

        public static ParticleSystem FallingLeaves(Transform parent, Vector3 pos, Vector3 area, Color color, int count = 30)
        {
            return Particles("Falling leaves", parent, pos, Particle("Leaf", color, false), ps =>
            {
                var m = ps.main; m.startLifetime = 9; m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(.08f, .16f); m.gravityModifier = .02f; m.maxParticles = count * 3;
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                var e = ps.emission; e.rateOverTime = count / 9f;
                var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = area;
                var n = ps.noise; n.enabled = true; n.strength = .8f; n.frequency = .4f;
                var v = ps.velocityOverLifetime; v.enabled = true; v.x = .3f; v.y = -.35f; v.z = .1f;
            });
        }

        public static ParticleSystem Spray(Transform parent, Vector3 pos, Vector3 area, int rate = 40)
        {
            return Particles("Spray", parent, pos, Particle("Spray", new Color(.85f, .92f, .95f, .35f), false), ps =>
            {
                var m = ps.main; m.startLifetime = 2.5f; m.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 2.5f); m.startSize = new ParticleSystem.MinMaxCurve(1.5f, 4); m.maxParticles = rate * 4;
                m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.gravityModifier = -.05f;
                var e = ps.emission; e.rateOverTime = rate;
                var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = area;
                var c = ps.colorOverLifetime; c.enabled = true;
                c.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, alphaKeys = new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.9f, .2f), new GradientAlphaKey(0, 1) } };
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 1.4f));
            });
        }

        public static ParticleSystem Fire(Transform parent, Vector3 pos, float scale = 1)
        {
            var ps = Particles("Flames", parent, pos, Particle("Flame", new Color(1f, .55f, .2f, .9f), true), p =>
            {
                var m = p.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.5f, .9f); m.startSpeed = new ParticleSystem.MinMaxCurve(.6f * scale, 1.4f * scale); m.startSize = new ParticleSystem.MinMaxCurve(.25f * scale, .5f * scale); m.maxParticles = 120;
                var e = p.emission; e.rateOverTime = 45;
                var s = p.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 8; s.radius = .15f * scale; s.rotation = new Vector3(-90, 0, 0);
                var c = p.colorOverLifetime; c.enabled = true;
                c.color = new Gradient { colorKeys = new[] { new GradientColorKey(new Color(1, .85f, .5f), 0), new GradientColorKey(new Color(1, .35f, .1f), .5f), new GradientColorKey(new Color(.3f, .1f, .05f), 1) }, alphaKeys = new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(0, 1) } };
                var sz = p.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .2f));
            });
            return ps;
        }

        public static ParticleSystem DustMotes(Transform parent, Vector3 pos, Vector3 area, Color color, int count = 60)
        {
            return Particles("Dust motes", parent, pos, Particle("Mote", color, true), ps =>
            {
                var m = ps.main; m.startLifetime = 10; m.startSpeed = .03f; m.startSize = new ParticleSystem.MinMaxCurve(.02f, .05f); m.maxParticles = count * 2; m.simulationSpace = ParticleSystemSimulationSpace.World;
                var e = ps.emission; e.rateOverTime = count / 10f;
                var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = area;
                var n = ps.noise; n.enabled = true; n.strength = .1f; n.frequency = .2f;
                var c = ps.colorOverLifetime; c.enabled = true;
                c.color = new Gradient { colorKeys = new[] { new GradientColorKey(color, 0), new GradientColorKey(color, 1) }, alphaKeys = new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .3f), new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) } };
            });
        }

        // =====================================================================
        // Terrain
        // =====================================================================
        public static TerrainLayer TerrainLayerFor(string polyHaven, float tile)
        {
            string path = Gen + "Terrain/" + polyHaven + ".terrainlayer";
            var layer = Load<TerrainLayer>(path);
            if (!layer) { layer = new TerrainLayer(); AssetDatabase.CreateAsset(layer, path); }
            string dir = PH + polyHaven + "/" + polyHaven;
            layer.diffuseTexture = Load<Texture2D>(dir + "_albedo.jpg");
            layer.normalMapTexture = Load<Texture2D>(dir + "_normal.jpg");
            layer.normalScale = 1;
            layer.tileSize = new Vector2(tile, tile);
            layer.smoothness = .05f; layer.metallic = 0;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        public sealed class TerrainSpec
        {
            public string name; public Vector3 size; public int resolution = 513; public Vector3 position;
            public Func<float, float, float> height;                 // world x,z → metres
            public TerrainLayer[] layers;
            public Func<float, float, float, float, float[]> splat;  // world x, z, height, slope(deg) → weights
            public int alphaResolution = 512;
        }

        public static Terrain CreateTerrain(TerrainSpec spec)
        {
            string path = Gen + "Terrain/" + spec.name + ".asset";
            AssetDatabase.DeleteAsset(path);
            var data = new TerrainData { heightmapResolution = spec.resolution };
            data.size = spec.size;
            int res = data.heightmapResolution;
            var h = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = spec.position.x + x / (float)(res - 1) * spec.size.x, wz = spec.position.z + z / (float)(res - 1) * spec.size.z;
                    h[z, x] = Mathf.Clamp01((spec.height(wx, wz) - spec.position.y) / spec.size.y);
                }
            data.SetHeights(0, 0, h);
            data.terrainLayers = spec.layers;
            data.alphamapResolution = spec.alphaResolution;
            int ar = data.alphamapResolution;
            var maps = new float[ar, ar, spec.layers.Length];
            for (int z = 0; z < ar; z++)
                for (int x = 0; x < ar; x++)
                {
                    float u = x / (float)(ar - 1), v = z / (float)(ar - 1);
                    float wx = spec.position.x + u * spec.size.x, wz = spec.position.z + v * spec.size.z;
                    float height = data.GetInterpolatedHeight(u, v) + spec.position.y;
                    float slope = data.GetSteepness(u, v);
                    var w = spec.splat(wx, wz, height, slope); float sum = 0;
                    for (int i = 0; i < w.Length; i++) sum += w[i];
                    for (int i = 0; i < spec.layers.Length; i++) maps[z, x, i] = sum > 0 ? w[i] / sum : (i == 0 ? 1 : 0);
                }
            data.SetAlphamaps(0, 0, maps);
            AssetDatabase.CreateAsset(data, path);
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = spec.name;
            go.transform.position = spec.position;
            var t = go.GetComponent<Terrain>();
            t.materialTemplate = Load<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/TerrainLit.mat");
            t.heightmapPixelError = 4; t.basemapDistance = 220; t.drawInstanced = true;
            t.treeDistance = 600; t.treeBillboardDistance = 140; t.treeCrossFadeLength = 20; t.treeMaximumFullLODCount = 400;
            t.detailObjectDistance = 90; t.detailObjectDensity = 1;
            return t;
        }

/// <summary>
        /// Instanced mesh grass (three crossed, slightly bent cards with an alpha-clipped Lit material).
        /// Used instead of terrain billboard grass, whose legacy shader is not available in every URP setup.
        /// </summary>
        public static DetailPrototype GrassDetail(string name, Texture2D tex, float minH, float maxH, float minW, float maxW, Color healthy, Color dry)
        {
            var mat = GetOrCreate(name + " grass");
            mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_AlphaClip", 1); mat.SetFloat("_Cutoff", .45f); mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0); mat.SetFloat("_Smoothness", .05f); mat.SetFloat("_SpecularHighlights", 0); mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.SetFloat("_EnvironmentReflections", 0); mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.enableInstancing = true; mat.renderQueue = (int)RenderQueue.AlphaTest; mat.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(mat);

            string key = "GrassClump";
            Mesh mesh = null;
            if (!MeshCache.TryGetValue(key, out mesh) || !mesh)
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                for (int k = 0; k < 3; k++)
                {
                    float a = k * Mathf.PI / 3f; Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .5f; Vector3 bend = new Vector3(-d.z, 0, d.x) * .25f;
                    int b = v.Count;
                    v.AddRange(new[] { -d, d, d + Vector3.up * .5f + bend * .3f, -d + Vector3.up * .5f + bend * .3f, d + Vector3.up + bend, -d + Vector3.up + bend });
                    for (int q = 0; q < 6; q++) n.Add(Vector3.up);
                    uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, .5f), new Vector2(0, .5f), new Vector2(1, 1), new Vector2(0, 1) });
                    t.AddRange(new[] { b, b + 3, b + 2, b, b + 2, b + 1, b + 3, b + 5, b + 4, b + 3, b + 4, b + 2 });
                }
                mesh = new Mesh(); mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
                mesh = MeshCache[key] = SaveMesh(mesh, key);
            }
            string prefabPath = Gen + "Prefabs/" + name + " grass.prefab";
            var go = new GameObject(name + " grass");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath); Object.DestroyImmediate(go);
            return new DetailPrototype
            {
                usePrototypeMesh = true, prototype = prefab, renderMode = DetailRenderMode.VertexLit, useInstancing = true,
                minHeight = minH, maxHeight = maxH, minWidth = minW, maxWidth = maxW, healthyColor = healthy, dryColor = dry, noiseSpread = .4f,
            };
        }

        public static Texture2D GrassTexture(string name, Color baseCol, Color tipCol, int seed, bool flowers = false, Color flowerCol = default)
        {
            string path = Gen + "Textures/" + name + ".png";
            if (!File.Exists(path))
            {
                const int w = 128, h = 128; var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var px = new Color[w * h];
                var rng = new Random(seed);
                for (int b = 0; b < 22; b++)
                {
                    float x0 = 10 + (float)rng.NextDouble() * (w - 20), lean = ((float)rng.NextDouble() - .5f) * 40, hh = h * (.5f + (float)rng.NextDouble() * .48f), width = 2.2f + (float)rng.NextDouble() * 2.5f;
                    for (int y = 0; y < hh; y++)
                    {
                        float t = y / hh; float cx = x0 + lean * t * t; float wdt = width * (1 - t * .9f);
                        for (int x = Mathf.FloorToInt(cx - wdt - 1); x <= cx + wdt + 1; x++)
                        {
                            if (x < 0 || x >= w) continue;
                            float a = Mathf.Clamp01(wdt + .5f - Mathf.Abs(x - cx));
                            Color c = Color.Lerp(baseCol, tipCol, t) * (.85f + (float)rng.NextDouble() * .15f); c.a = Mathf.Max(px[y * w + x].a, a);
                            px[y * w + x] = c;
                        }
                    }
                    if (flowers && b % 4 == 0)
                    {
                        float fx = x0 + lean, fy = hh - 2;
                        for (int y = (int)fy - 5; y <= fy + 5; y++) for (int x = (int)fx - 5; x <= fx + 5; x++)
                            {
                                if (x < 0 || x >= w || y < 0 || y >= h) continue;
                                float d = Vector2.Distance(new Vector2(x, y), new Vector2(fx, fy));
                                if (d < 4.5f) { var c = Color.Lerp(flowerCol, Color.white, d < 1.5f ? .5f : 0); c.a = 1; px[y * w + x] = c; }
                            }
                    }
                }
                tex.SetPixels(px); tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = true; imp.SaveAndReimport();
            }
            return Load<Texture2D>(path);
        }

        // =====================================================================
        // Lighting, sky, post-processing
        // =====================================================================
        public static Light Sun(Vector3 euler, Color color, float intensity)
        {
            var go = new GameObject("Sun"); var l = go.AddComponent<Light>();
            l.type = LightType.Directional; l.color = color; l.intensity = intensity; l.shadows = LightShadows.Soft; l.shadowStrength = .85f;
            go.transform.rotation = Quaternion.Euler(euler);
            RenderSettings.sun = l;
            return l;
        }

        public static Material Sky(string name, Color tint, Color ground, float exposure, float atmosphere = 1.1f, float sunSize = .04f)
        {
            var mat = GetOrCreate(name, "Skybox/Procedural");
            mat.SetColor("_SkyTint", tint); mat.SetColor("_GroundColor", ground);
            mat.SetFloat("_Exposure", exposure); mat.SetFloat("_AtmosphereThickness", atmosphere); mat.SetFloat("_SunSize", sunSize); mat.SetFloat("_SunSizeConvergence", 6);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static void Atmosphere(Material sky, Color fog, float density, Color skyAmbient, Color equator, Color groundAmbient)
        {
            RenderSettings.skybox = sky;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = fog; RenderSettings.fogDensity = density;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyAmbient; RenderSettings.ambientEquatorColor = equator; RenderSettings.ambientGroundColor = groundAmbient;
            RenderSettings.reflectionIntensity = .7f;
        }

        public sealed class Grade
        {
            public float exposure, contrast = 10, saturation = 5, bloom = .6f, bloomThreshold = 1f, vignette = .3f, temperature, tint;
            public Color filter = Color.white, shadows = Color.white, highlights = Color.white;
            public bool depthOfField; public float focusDistance = 10, aperture = 5.6f;
        }

        public static VolumeProfile Profile(string name, Grade g)
        {
            string path = Gen + "Profiles/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            T Add<T>() where T : VolumeComponent { var c = p.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c; }
            var tm = Add<Tonemapping>(); tm.mode.Override(TonemappingMode.ACES);
            var bloom = Add<Bloom>(); bloom.intensity.Override(g.bloom); bloom.threshold.Override(g.bloomThreshold); bloom.scatter.Override(.65f);
            var ca = Add<ColorAdjustments>(); ca.postExposure.Override(g.exposure); ca.contrast.Override(g.contrast); ca.saturation.Override(g.saturation); ca.colorFilter.Override(g.filter);
            var wb = Add<WhiteBalance>(); wb.temperature.Override(g.temperature); wb.tint.Override(g.tint);
            var smh = Add<ShadowsMidtonesHighlights>();
            smh.shadows.Override(new Vector4(g.shadows.r, g.shadows.g, g.shadows.b, 0)); smh.highlights.Override(new Vector4(g.highlights.r, g.highlights.g, g.highlights.b, 0));
            var vg = Add<Vignette>(); vg.intensity.Override(g.vignette); vg.smoothness.Override(.45f);
            if (g.depthOfField) { var dof = Add<DepthOfField>(); dof.mode.Override(DepthOfFieldMode.Bokeh); dof.focusDistance.Override(g.focusDistance); dof.aperture.Override(g.aperture); }
            EditorUtility.SetDirty(p);
            return p;
        }

        public static Volume GlobalVolume(string name, VolumeProfile profile, float weight = 1)
        {
            var go = new GameObject(name); var v = go.AddComponent<Volume>();
            v.isGlobal = true; v.sharedProfile = profile; v.weight = weight; v.priority = 1;
            return v;
        }

        // =====================================================================
        // Player rig
        // =====================================================================
        public static GameManager PlayerRig(Transform spawn, Music music, Ambience ambience, string objective)
        {
            var player = new GameObject("Adventurer");
            player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = .32f; cc.center = new Vector3(0, .92f, 0); cc.slopeLimit = 46; cc.stepOffset = .4f; cc.skinWidth = .05f;
            var move = player.AddComponent<PlayerMovement>();
            player.AddComponent<PlayerInteraction>();
            player.AddComponent<PlayerCombat>();
            var model = Prefab(AdventurerBuilder.PrefabPath, player.transform, spawn.position, spawn.rotation);
            var anim = model.GetComponent<Animator>(); anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            move.animator = anim;
            foreach (var t in player.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            foreach (var r in player.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;

            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 55; cam.nearClipPlane = .1f; cam.farClipPlane = 1500;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.AddComponent<AudioListener>();
            var rig = camGo.AddComponent<ThirdPersonCamera>(); rig.target = player.transform;
            camGo.transform.position = spawn.position - spawn.forward * 5 + Vector3.up * 2.5f; camGo.transform.LookAt(spawn.position + Vector3.up * 1.5f);
            move.cameraTransform = camGo.transform;

            var gm = new GameObject("Game").AddComponent<GameManager>();
            gm.player = move; gm.cameraRig = rig; gm.spawnPoint = spawn; gm.music = music; gm.ambience = ambience; gm.openingObjective = objective;
            rig.autoFollow = false; // the camera turns only with the mouse in every level
            return gm;
        }

        public static T Marker<T>(string name, Transform parent, Vector3 pos) where T : Component
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            return go.AddComponent<T>();
        }

        public static MapRegion Region(Transform parent, string id, string display, Vector3 center, Vector3 size, bool atStart = false)
        {
            var r = Marker<BoxCollider>("Region " + display, parent, center);
            r.size = size; r.isTrigger = true;
            var region = r.gameObject.AddComponent<MapRegion>(); region.regionId = id; region.displayName = display; region.discoveredAtStart = atStart;
            return region;
        }

        public static MapMarker MapMark(Transform parent, MapMarkerKind kind, string label, Vector3 pos, float radius = 0, MapRegion requires = null, string hideFlag = null, string showFlag = null)
        {
            var m = Marker<MapMarker>("Map " + kind + " " + label, parent, pos);
            m.kind = kind; m.label = label; m.areaRadius = radius; m.requiresRegion = requires; m.hideWhenFlag = hideFlag; m.showWhenFlag = showFlag;
            return m;
        }

        // =====================================================================
        // Map illustration
        // =====================================================================
        /// <summary>Renders the level from above and turns it into an inked, sepia parchment drawing with contour lines.</summary>
        public static Texture2D BakeMap(string scene, Vector2 min, Vector2 max, Terrain terrain, float waterLevel = -100, int width = 2048)
        {
            Vector2 extent = max - min; int height = Mathf.RoundToInt(width * extent.y / extent.x);
            var camGo = new GameObject("Map camera"); var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = extent.y * .5f; cam.aspect = extent.x / extent.y;
            camGo.transform.SetPositionAndRotation(new Vector3((min.x + max.x) * .5f, 400, (min.y + max.y) * .5f), Quaternion.Euler(90, 0, 0));
            cam.nearClipPlane = 1; cam.farClipPlane = 800; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.gray;
            bool fog = RenderSettings.fog; RenderSettings.fog = false;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt; cam.Render();
            RenderSettings.fog = fog;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var shot = new Texture2D(width, height, TextureFormat.RGB24, false); shot.ReadPixels(new Rect(0, 0, width, height), 0, 0); shot.Apply();
            RenderTexture.active = prev; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo);

            var src = shot.GetPixels(); var lum = new float[src.Length];
            for (int i = 0; i < src.Length; i++) lum[i] = src[i].grayscale;
            var outPx = new Color[src.Length];
            Color paper = new Color(.88f, .79f, .62f), ink = new Color(.26f, .16f, .08f), waterInk = new Color(.22f, .33f, .36f);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    float wx = Mathf.Lerp(min.x, max.x, x / (float)(width - 1)), wz = Mathf.Lerp(min.y, max.y, y / (float)(height - 1));
                    float h = terrain ? terrain.SampleHeight(new Vector3(wx, 0, wz)) + terrain.transform.position.y : 0;
                    // Sobel edges for an inked look.
                    float gx = 0, gy = 0;
                    if (x > 0 && y > 0 && x < width - 1 && y < height - 1)
                    {
                        gx = -lum[i - width - 1] - 2 * lum[i - 1] - lum[i + width - 1] + lum[i - width + 1] + 2 * lum[i + 1] + lum[i + width + 1];
                        gy = -lum[i - width - 1] - 2 * lum[i - width] - lum[i - width + 1] + lum[i + width - 1] + 2 * lum[i + width] + lum[i + width + 1];
                    }
                    float edge = Mathf.Clamp01(Mathf.Sqrt(gx * gx + gy * gy) * 2.2f - .15f);
                    float shade = Mathf.Clamp01(1 - lum[i] * 1.6f) * .55f;
                    Color c = Color.Lerp(paper, ink, shade * .7f + edge * .6f);
                    // Contour lines every 5 m, heavier every 25 m.
                    if (terrain)
                    {
                        float px = extent.x / width;
                        float hx = terrain.SampleHeight(new Vector3(wx + px, 0, wz)), hz = terrain.SampleHeight(new Vector3(wx, 0, wz + px)), h0 = h - terrain.transform.position.y;
                        bool minor = Mathf.FloorToInt(h0 / 5f) != Mathf.FloorToInt(hx / 5f) || Mathf.FloorToInt(h0 / 5f) != Mathf.FloorToInt(hz / 5f);
                        bool major = Mathf.FloorToInt(h0 / 25f) != Mathf.FloorToInt(hx / 25f) || Mathf.FloorToInt(h0 / 25f) != Mathf.FloorToInt(hz / 25f);
                        if (major) c = Color.Lerp(c, ink, .55f); else if (minor) c = Color.Lerp(c, ink, .22f);
                        if (h < waterLevel) c = Color.Lerp(c, waterInk, .45f);
                    }
                    outPx[i] = new Color(c.r, c.g, c.b, 1);
                }
            var tex = new Texture2D(width, height, TextureFormat.RGB24, true); tex.SetPixels(outPx); tex.Apply();
            string path = Gen + "Maps/" + scene + "_Map.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path); imp.maxTextureSize = 2048; imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.SaveAndReimport();
            return Load<Texture2D>(path);
        }

        // =====================================================================
        // Scenes
        // =====================================================================
        public static void NewScene() { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }

/// <summary>
        /// Static batching bakes a static mesh into place at load, so a moving object marked static keeps its picture still
        /// while its collider moves (gates that do not open, blocks you sink into, platforms that drift away from their
        /// stone). Everything under Gameplay and every object with one of the game's own behaviours is made non-static.
        /// </summary>
        static void UnfreezeMovingParts()
        {
            var roots = new List<GameObject>();
            foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects()) if (go.name == "Gameplay") roots.Add(go);
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                // Scene-root managers (the title diorama, menus) hold whole static worlds: skip them.
                if (mb && mb.GetType().Namespace == "LostKingdom" && mb.transform.parent != null) roots.Add(mb.gameObject);
            int n = 0;
            foreach (var root in roots)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.GetStaticEditorFlags(t.gameObject) != 0) { GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); n++; }
            Debug.Log("LKTEST unfroze " + n + " moving or interactive parts");
        }

        public static void SaveScene(string name)
        {
            string path = "Assets/Scenes/" + name + ".unity";
            UnfreezeMovingParts();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == path || !File.Exists(s.path) || s.path.Contains("SampleScene") || s.path.Contains("_Recovery") || s.path.Contains("Legacy"));
            list.Add(new EditorBuildSettingsScene(path, true));
            string[] order = { "MainMenu", "MysticForest", "AncientCave", "LostTemple" };
            list.Sort((a, b) => Array.IndexOf(order, Path.GetFileNameWithoutExtension(a.path)).CompareTo(Array.IndexOf(order, Path.GetFileNameWithoutExtension(b.path))));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("LKTEST saved scene " + path);
        }
    }
}
