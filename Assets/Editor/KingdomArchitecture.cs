using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace LostKingdom.EditorTools
{
    /// <summary>
    /// Buildings for the title vista: a stone castle (battered curtain walls with a wall-walk parapet, round towers with
    /// slate cones, a gatehouse with a portcullis, a square keep, great hall and chapel) and a market town of stone and
    /// timber-framed houses on stone plinths that follow the slope. Everything uses textures measured in metres.
    /// </summary>
    public static class KingdomArchitecture
    {
        public sealed class Palette
        {
            public Material stone, trim, plaster, timber, door, slate, clay, shingle, dark, iron, glow, flagRed, flagGold;
            public Material[] shutters;
        }

        // ------------------------------------------------------------------ materials

        public static Palette Materials()
        {
            var (shAlb, shNrm) = ShingleTextures();
            var (plAlb, plNrm) = PlasterTextures();
            return new Palette
            {
                stone = WorldKit.Surface("castle_wall_slates", 2.6f, new Color(.8f, .81f, .84f), "Castle stone v2"),
                trim = WorldKit.Surface("castle_wall_slates", 1.5f, new Color(.95f, .95f, .96f), "Castle trim"),
                plaster = WorldKit.Textured("House plaster", plAlb, plNrm, 3f, new Color(.93f, .88f, .78f), .08f, .6f),
                timber = WorldKit.Surface("medieval_wood", 1.6f, new Color(.42f, .3f, .22f), "House timber"),
                door = WorldKit.Surface("medieval_wood", 1.2f, new Color(.5f, .36f, .25f), "House door"),
                slate = WorldKit.Textured("Roof slate", shAlb, shNrm, 2f, new Color(.37f, .41f, .47f), .32f, 1.2f),
                clay = WorldKit.Textured("Roof clay", shAlb, shNrm, 2f, new Color(.66f, .34f, .23f), .18f, 1.2f),
                shingle = WorldKit.Textured("Roof shingle", shAlb, shNrm, 1.6f, new Color(.46f, .35f, .26f), .12f, 1.4f),
                dark = WorldKit.Plain("Opening dark", new Color(.025f, .022f, .02f), .5f),
                iron = WorldKit.Plain("Portcullis iron", new Color(.09f, .085f, .08f), .45f, .6f),
                glow = WorldKit.Glowing("Window warm glow", new Color(1f, .64f, .32f), .9f),
                flagRed = WorldKit.Plain("Banner red", new Color(.45f, .06f, .07f), .15f),
                flagGold = WorldKit.Plain("Banner gold", new Color(.78f, .58f, .2f), .3f, .3f),
                shutters = new[]
                {
                    WorldKit.Plain("Shutter green", new Color(.2f, .3f, .22f), .2f), WorldKit.Plain("Shutter blue", new Color(.2f, .27f, .36f), .2f),
                    WorldKit.Plain("Shutter red", new Color(.42f, .17f, .13f), .2f), WorldKit.Plain("Shutter brown", new Color(.33f, .23f, .16f), .2f),
                },
            };
        }

        static void ImportAs(string path, bool normal)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.wrapMode = TextureWrapMode.Repeat; imp.mipmapEnabled = true; imp.anisoLevel = 8; imp.sRGBTexture = !normal;
            imp.SaveAndReimport();
        }

        static Texture2D Save(string name, Color[] px, int n, bool normal)
        {
            string path = WorldKit.Gen + "Textures/" + name + ".png";
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false); tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            ImportAs(path, normal);
            return WorldKit.Load<Texture2D>(path);
        }

        static Color[] NormalsFrom(float[] h, int n, float strength)
        {
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = h[y * n + (x + 1) % n] - h[y * n + (x - 1 + n) % n];
                    float dy = h[((y + 1) % n) * n + x] - h[((y - 1 + n) % n) * n + x];
                    var v = new Vector3(-dx * strength, -dy * strength, 1).normalized;
                    px[y * n + x] = new Color(v.x * .5f + .5f, v.y * .5f + .5f, v.z * .5f + .5f, 1);
                }
            return px;
        }

        /// <summary>Overlapping roof tiles: 8 staggered rows of 6 per tile, each tile its own shade, thick lower edge, shadowed top.</summary>
        static (Texture2D, Texture2D) ShingleTextures()
        {
            const int n = 512, rows = 8, cols = 6;
            var rng = new Random(5); var shade = new float[rows * cols * 2]; var hue = new float[rows * cols * 2];
            for (int i = 0; i < shade.Length; i++) { shade[i] = .72f + (float)rng.NextDouble() * .34f; hue[i] = ((float)rng.NextDouble() - .5f) * .08f; }
            var alb = new Color[n * n]; var h = new float[n * n];
            float rowH = n / (float)rows, colW = n / (float)cols;
            for (int y = 0; y < n; y++)
            {
                int r = (int)(y / rowH); float t = (y - r * rowH) / rowH;        // t: 0 at the tile's lower edge, 1 under the next row
                float off = (r % 2) * colW * .5f;
                for (int x = 0; x < n; x++)
                {
                    float xs = (x + off) % n; int c = (int)(xs / colW); float u = (xs - c * colW) / colW;
                    int id = r * cols + c;
                    float edgeGap = Mathf.Min(u, 1 - u) * colW;
                    float gap = Mathf.Clamp01(edgeGap / 2.2f);
                    float grain = WorldKit.Fbm2(x / 9f + r * 3, y / 9f + c * 5, 3);
                    float speck = WorldKit.Fbm2(x / 2.5f, y / 2.5f, 2);
                    float v = shade[id] * (.86f + grain * .2f + speck * .06f);
                    // Shadow cast by the row above, and the dark slit between tiles.
                    v *= Mathf.Lerp(1, .45f, Mathf.SmoothStep(.78f, 1f, t));
                    v *= Mathf.Lerp(.35f, 1, gap);
                    // A little lichen on some tiles.
                    float lichen = Mathf.Clamp01((WorldKit.Fbm2(x / 30f + 40, y / 30f + 9, 3) - .62f) * 5) * .5f;
                    var col = new Color(v * (1 + hue[id]), v, v * (1 - hue[id]));
                    col = Color.Lerp(col, new Color(.72f, .7f, .5f) * v * 1.1f, lichen);
                    col.a = 1; alb[y * n + x] = col;
                    h[y * n + x] = (1 - t) * .6f * gap + grain * .15f + (t > .9f ? -.3f : 0);
                }
            }
            return (Save("RoofTiles_albedo", alb, n, false), Save("RoofTiles_normal", NormalsFrom(h, n, 9), n, true));
        }

        /// <summary>Lime plaster: soft clouds of tone, faint cracks and patches.</summary>
        static (Texture2D, Texture2D) PlasterTextures()
        {
            const int n = 256;
            var alb = new Color[n * n]; var h = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float a = WorldKit.Fbm2(x / 40f, y / 40f, 4), b = WorldKit.Fbm2(x / 6f + 9, y / 6f + 3, 3), patch = Mathf.Clamp01((WorldKit.Fbm2(x / 55f + 20, y / 55f, 3) - .6f) * 4);
                    float v = .86f + a * .14f + b * .05f - patch * .1f;
                    alb[y * n + x] = new Color(v, v * .98f, v * .94f, 1);
                    h[y * n + x] = a * .4f + b * .6f;
                }
            return (Save("Plaster_albedo", alb, n, false), Save("Plaster_normal", NormalsFrom(h, n, 3), n, true));
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>Tapered cylinder (a tower with a battered base), UVs in metres, capped.</summary>
        public static Mesh Cylinder(float rBottom, float rTop, float height, int sides = 28)
        {
            string key = $"Cyl_{rBottom:0.##}_{rTop:0.##}_{height:0.##}_{sides}";
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int rings = Mathf.Max(2, Mathf.CeilToInt(height / 2f));
            float circ = Mathf.PI * (rBottom + rTop);
            for (int r = 0; r <= rings; r++)
                for (int i = 0; i <= sides; i++)
                {
                    float k = r / (float)rings, a = i / (float)sides * Mathf.PI * 2, rad = Mathf.Lerp(rBottom, rTop, k);
                    v.Add(new Vector3(Mathf.Cos(a) * rad, k * height, Mathf.Sin(a) * rad)); uv.Add(new Vector2(i / (float)sides * circ, k * height));
                }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a0 = r * (sides + 1) + i, a1 = a0 + 1, b0 = a0 + sides + 1, b1 = b0 + 1;
                    t.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                }
            int c = v.Count; v.Add(new Vector3(0, height, 0)); uv.Add(Vector2.zero);
            int top = rings * (sides + 1);
            for (int i = 0; i < sides; i++) t.AddRange(new[] { c, top + i + 1, top + i });
            return Finish(v, uv, t, key);
        }

        /// <summary>Bell-cast cone roof: the eaves flare out; tile rows run round the cone.</summary>
        public static Mesh ConeRoof(float radius, float height, int sides = 28)
        {
            string key = $"ConeRoof_{radius:0.##}_{height:0.##}_{sides}";
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            const int rings = 10;
            float slant = Mathf.Sqrt(radius * radius + height * height);
            for (int r = 0; r <= rings; r++)
                for (int i = 0; i <= sides; i++)
                {
                    float k = r / (float)rings, a = i / (float)sides * Mathf.PI * 2;
                    float rad = radius * (1 - k) * (1 + .14f * Mathf.Pow(1 - k, 5)), y = height * Mathf.Pow(k, .92f);
                    v.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad)); uv.Add(new Vector2(i / (float)sides * Mathf.PI * 2 * radius, k * slant));
                }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a0 = r * (sides + 1) + i, a1 = a0 + 1, b0 = a0 + sides + 1, b1 = b0 + 1;
                    t.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                }
            // Underside of the eaves.
            int c = v.Count; v.Add(Vector3.zero); uv.Add(Vector2.zero);
            for (int i = 0; i < sides; i++) t.AddRange(new[] { c, i, i + 1 });
            return Finish(v, uv, t, key);
        }

        /// <summary>Gable-end triangle, extruded: base along X (width), apex up, thickness along Z.</summary>
        public static Mesh Gable(float width, float height, float thickness)
        {
            string key = $"Gable_{width:0.##}_{height:0.##}_{thickness:0.##}";
            float w = width * .5f, d = thickness * .5f;
            Vector3 a = new Vector3(-w, 0, -d), b = new Vector3(w, 0, -d), c = new Vector3(0, height, -d), a2 = new Vector3(-w, 0, d), b2 = new Vector3(w, 0, d), c2 = new Vector3(0, height, d);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Tri(Vector3 p0, Vector3 p1, Vector3 p2) { int n = v.Count; v.AddRange(new[] { p0, p1, p2 }); foreach (var p in new[] { p0, p1, p2 }) uv.Add(new Vector2(p.x, p.y)); t.AddRange(new[] { n, n + 1, n + 2 }); }
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3) { int n = v.Count; v.AddRange(new[] { p0, p1, p2, p3 }); float s = (p1 - p0).magnitude, hh = (p3 - p0).magnitude; uv.AddRange(new[] { Vector2.zero, new Vector2(s, 0), new Vector2(s, hh), new Vector2(0, hh) }); t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 }); }
            Tri(a, c, b); Tri(a2, b2, c2); Quad(a, a2, c2, c); Quad(b2, b, c, c2); Quad(a, b, b2, a2);
            return Finish(v, uv, t, key, true);
        }

        static Mesh Finish(List<Vector3> v, List<Vector2> uv, List<int> t, string key, bool fixWinding = false)
        {
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            if (fixWinding)
            {
                var tri = mesh.triangles; var c = mesh.bounds.center;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    Vector3 p0 = v[tri[i]], p1 = v[tri[i + 1]], p2 = v[tri[i + 2]];
                    if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), (p0 + p1 + p2) / 3 - c) < 0) { int s = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = s; }
                }
                mesh.triangles = tri;
            }
            mesh.RecalculateNormals();
            // Outward check for the open/round shapes.
            var nn = mesh.normals; float dot = 0;
            for (int i = 0; i < v.Count; i++) dot += Vector3.Dot(nn[i], new Vector3(v[i].x, 0, v[i].z));
            if (!fixWinding && dot < 0) { var tri = mesh.triangles; for (int i = 0; i < tri.Length; i += 3) { int s = tri[i]; tri[i] = tri[i + 1]; tri[i + 1] = s; } mesh.triangles = tri; mesh.RecalculateNormals(); }
            return WorldKit.SaveMesh(mesh, key);
        }

        // ------------------------------------------------------------------ small parts

        static float Q(float f) => Mathf.Round(f * 10) / 10f;
        static Vector3 Q(Vector3 s) => new Vector3(Mathf.Max(.1f, Q(s.x)), Mathf.Max(.1f, Q(s.y)), Mathf.Max(.1f, Q(s.z)));

        /// <summary>A plain block (sizes snapped to 10 cm so meshes are shared).</summary>
        public static GameObject Box(string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 size, Material mat, float bevel = .05f, float rough = .01f, int seed = 0)
            => WorldKit.StoneBlock(name, parent, pos, rot, Q(size), mat, seed, false, bevel, rough);

        /// <summary>Pitched roof of two tiled slabs over a rectangle (ridge along local X), with gable walls and a ridge cap.</summary>
        public static float Roof(Transform parent, Vector3 eaveCentre, Quaternion rot, float length, float span, float pitchDeg, float overhang, Material roofMat, Material gableMat, Material ridgeMat = null)
        {
            float half = span * .5f, rise = half * Mathf.Tan(pitchDeg * Mathf.Deg2Rad);
            float run = half + overhang, slope = run / Mathf.Cos(pitchDeg * Mathf.Deg2Rad);
            Vector3 ridge = eaveCentre + rot * new Vector3(0, rise, 0);
            const float th = .22f;
            for (int s = -1; s <= 1; s += 2)
            {
                // Each slab hangs from the ridge down to past the wall.
                Vector3 mid = new Vector3(0, -rise * run / half * .5f, s * run * .5f);
                var q = rot * Quaternion.Euler(s * pitchDeg, 0, 0);
                Box("Roof slab", parent, ridge + rot * mid + q * new Vector3(0, th * .5f, 0), q, new Vector3(length + overhang * 2, th, slope), roofMat, .04f, .015f);
            }
            for (int e = -1; e <= 1; e += 2)
                WorldKit.Mesh("Gable", Gable(Q(span), Q(rise), .3f), gableMat, parent, eaveCentre + rot * new Vector3(e * (length * .5f - .15f), 0, 0), rot * Quaternion.Euler(0, 90, 0), Vector3.one, false);
            Box("Ridge", parent, ridge + rot * new Vector3(0, th * .9f, 0), rot, new Vector3(length + overhang * 2 + .1f, .26f, .34f), ridgeMat ? ridgeMat : roofMat, .08f);
            return rise;
        }

        /// <summary>A window: wooden frame, dark pane, glazing bars, optional shutters and lit glass.</summary>
        static void Window(Transform parent, Vector3 centre, Vector3 outward, float w, float h, Palette m, Material frame, Material shutter, List<GameObject> lit, bool glows)
        {
            var face = Quaternion.LookRotation(outward);
            Box("Window frame", parent, centre + outward * .04f, face, new Vector3(w + .24f, h + .24f, .14f), frame, .03f);
            var pane = WorldKit.Decal("Window pane", m.dark, parent, centre + outward * .115f, Quaternion.LookRotation(-outward), 1); pane.transform.localScale = new Vector3(w, h, 1);
            if (glows) { var g = WorldKit.Decal("Window light", m.glow, parent, centre + outward * .12f, Quaternion.LookRotation(-outward), 1); g.transform.localScale = new Vector3(w * .92f, h * .92f, 1); lit.Add(g); }
            Box("Window bar", parent, centre + outward * .13f, face, new Vector3(.06f, h, .04f), frame, .01f);
            Box("Window bar", parent, centre + outward * .13f, face, new Vector3(w, .06f, .04f), frame, .01f);
            Box("Window sill", parent, centre + outward * .1f + Vector3.down * (h * .5f + .14f), face, new Vector3(w + .4f, .1f, .3f), m.trim, .02f);
            if (shutter)
                for (int s = -1; s <= 1; s += 2)
                    Box("Shutter", parent, centre + outward * .08f + face * new Vector3(s * (w * .5f + .3f), 0, 0), face * Quaternion.Euler(0, s * 12, 0), new Vector3(w * .5f, h + .1f, .06f), shutter, .02f);
        }

        /// <summary>Arrow slit or lit window on a round tower.</summary>
        static void TowerOpening(Transform parent, Vector3 axisBase, float radius, float y, float angle, Palette m, List<GameObject> lit, bool window)
        {
            var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 p = axisBase + Vector3.up * y + dir * (radius + .03f);
            float w = window ? .8f : .28f, h = window ? 1.5f : 1.8f;
            Box("Opening surround", parent, p - dir * .1f, Quaternion.LookRotation(dir), new Vector3(w + .5f, h + .5f, .35f), m.trim, .05f);
            var pane = WorldKit.Decal("Opening", m.dark, parent, p + dir * .09f, Quaternion.LookRotation(-dir), 1); pane.transform.localScale = new Vector3(w, h, 1);
            if (window) { var g = WorldKit.Decal("Opening light", m.glow, parent, p + dir * .1f, Quaternion.LookRotation(-dir), 1); g.transform.localScale = new Vector3(w * .9f, h * .9f, 1); lit.Add(g); }
        }

        static void Banner(Transform parent, Vector3 top, Material cloth, Material trim, float yaw, float size = 1)
        {
            Box("Flag pole", parent, top + Vector3.up * 2.4f * size, Quaternion.identity, new Vector3(.14f, 4.8f, .14f) * size, trim, .03f);
            var rot = Quaternion.Euler(0, yaw, 0);
            Box("Banner", parent, top + Vector3.up * 3.9f * size + rot * new Vector3(1.4f * size, 0, 0), rot * Quaternion.Euler(0, 0, -4), new Vector3(2.6f, 1.5f, .05f) * size, cloth, .01f);
        }

        // ------------------------------------------------------------------ castle

        /// <summary>Round tower: battered shaft, corbelled parapet band, slits, optional slate cone with a finial.</summary>
        public static void RoundTower(Transform parent, Vector3 basePos, float radius, float height, Palette m, List<GameObject> lit, int seed, bool cone = true, float coneHeight = 0, bool flag = false)
        {
            const float buried = 4;
            WorldKit.Mesh("Tower", Cylinder(radius * 1.1f, radius, height + buried), m.stone, parent, basePos - Vector3.up * buried, Quaternion.Euler(0, seed * 31, 0), Vector3.one, false);
            // Corbelled band below the top.
            WorldKit.Mesh("Tower band", Cylinder(radius + .45f, radius + .45f, 1.3f), m.trim, parent, basePos + Vector3.up * (height - 1.3f), Quaternion.identity, Vector3.one, false);
            int corbels = Mathf.RoundToInt(radius * 2.6f);
            for (int k = 0; k < corbels; k++)
            {
                float a = (k + .5f) / corbels * Mathf.PI * 2; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Box("Corbel", parent, basePos + Vector3.up * (height - 1.9f) + dir * (radius + .25f), Quaternion.LookRotation(dir), new Vector3(.5f, .8f, .6f), m.trim, .05f);
            }
            var rng = new Random(seed);
            int openings = 3 + (int)(height / 7);
            for (int k = 0; k < openings; k++)
            {
                float y = 3 + k * (height - 6) / openings + (float)rng.NextDouble();
                float a = (float)(rng.NextDouble() * Mathf.PI * 2);
                TowerOpening(parent, basePos, Mathf.Lerp(radius * 1.1f, radius, (y + buried) / (height + buried)), y, a, m, lit, k == openings - 1 && rng.NextDouble() < .7);
            }
            if (cone)
            {
                float ch = coneHeight > 0 ? coneHeight : radius * 2.3f;
                WorldKit.Mesh("Tower roof", ConeRoof(radius + .9f, ch), m.slate, parent, basePos + Vector3.up * (height - .1f), Quaternion.Euler(0, seed * 17, 0), Vector3.one, false);
                Box("Finial", parent, basePos + Vector3.up * (height + ch + .4f), Quaternion.identity, new Vector3(.18f, 1.4f, .18f), m.iron, .04f);
                if (flag) Banner(parent, basePos + Vector3.up * (height + ch + .6f), m.flagRed, m.iron, seed * 40, .9f);
            }
            else
            {
                int merlons = Mathf.RoundToInt(radius * 2.4f);
                for (int k = 0; k < merlons; k++)
                {
                    float a = k / (float)merlons * Mathf.PI * 2; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Box("Merlon", parent, basePos + Vector3.up * (height + .7f) + dir * (radius + .15f), Quaternion.LookRotation(dir), new Vector3(1f, 1.4f, .6f), m.stone, .06f, .02f, k);
                }
                if (flag) Banner(parent, basePos + Vector3.up * height, m.flagRed, m.iron, seed * 40);
            }
        }

        /// <summary>Curtain wall between two points: battered plinth, wall, string course and crenellated parapet on the outer edge.</summary>
        public static void CurtainWall(Transform parent, Vector3 a, Vector3 b, float height, float thickness, Vector3 outward, Palette m, int seed)
        {
            Vector3 d = b - a; d.y = 0; float len = d.magnitude; var rot = Quaternion.LookRotation(d / len);
            Vector3 mid = (a + b) * .5f;
            const float buried = 4;
            Box("Curtain wall", parent, mid + Vector3.up * ((height - buried) * .5f), rot, new Vector3(thickness, height + buried, len), m.stone, .1f, .03f, seed);
            Box("Wall plinth", parent, mid + Vector3.up * (-buried * .5f + .6f), rot, new Vector3(thickness + 1.4f, buried + 1.2f, len), m.stone, .4f, .05f, seed + 1);
            Box("String course", parent, mid + Vector3.up * (height - .2f) + outward * .15f, rot, new Vector3(thickness + .5f, .4f, len), m.trim, .06f);
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 2.3f));
            for (int k = 0; k < n; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, (k + .5f) / n) + outward * (thickness * .5f - .25f);
                Box("Merlon", parent, p + Vector3.up * (height + .75f), rot, new Vector3(.6f, 1.5f, 1.3f), m.stone, .06f, .02f, seed + k);
            }
            // Low parapet linking the merlons, and the inner wall-walk edge.
            Box("Parapet", parent, mid + outward * (thickness * .5f - .25f) + Vector3.up * (height + .25f), rot, new Vector3(.6f, .5f, len), m.stone, .05f);
        }

        public static void Gatehouse(Transform parent, Vector3 front, Vector3 outward, float wallHeight, Palette m, List<GameObject> lit)
        {
            var rot = Quaternion.LookRotation(outward);
            Vector3 right = Vector3.Cross(Vector3.up, outward);
            Vector3 c = front - outward * 2;
            Box("Gatehouse", parent, c + Vector3.up * (wallHeight + 4 - 4) * .5f, rot, new Vector3(11, wallHeight + 4 + 4, 8), m.stone, .1f, .03f, 7);
            Box("Gatehouse band", parent, c + Vector3.up * (wallHeight + 3.8f), rot, new Vector3(11.6f, .4f, 8.6f), m.trim, .05f);
            for (int k = 0; k < 5; k++)
                Box("Merlon", parent, c + outward * 3.85f + right * (-4.4f + k * 2.2f) + Vector3.up * (wallHeight + 4.75f), rot, new Vector3(1.2f, 1.5f, .6f), m.stone, .06f, .02f, k);
            // Archway with an iron portcullis.
            Vector3 face = c + outward * 4.02f;
            Box("Arch surround", parent, face + Vector3.up * 3.4f - outward * .02f, rot, new Vector3(5.6f, 7.2f, .3f), m.trim, .05f);
            Box("Arch opening", parent, face + Vector3.up * 2.2f + outward * .1f, rot, new Vector3(4f, 4.4f, .1f), m.dark, .01f);
            WorldKit.Mesh("Arch head", Cylinder(2f, 2f, .1f, 24), m.dark, parent, face + Vector3.up * 4.4f + outward * .05f, rot * Quaternion.Euler(90, 0, 0), Vector3.one, false);
            for (int k = 0; k < 6; k++) Box("Portcullis bar", parent, face + right * (-1.6f + k * .64f) + Vector3.up * 2.7f + outward * .2f, rot, new Vector3(.12f, 5.3f, .12f), m.iron, .02f);
            for (int k = 0; k < 5; k++) Box("Portcullis bar", parent, face + Vector3.up * (.6f + k * 1.1f) + outward * .22f, rot, new Vector3(3.9f, .1f, .1f), m.iron, .02f);
            // Windows above the arch.
            for (int k = -1; k <= 1; k += 2) Window(parent, face + right * (k * 2.2f) + Vector3.up * (wallHeight - 1), outward, .7f, 1.2f, m, m.trim, null, lit, true);
            // Flanking drum towers.
            for (int s = -1; s <= 1; s += 2) RoundTower(parent, c + right * (s * 6.2f) + outward * 1.2f, 3.6f, wallHeight + 6, m, lit, 60 + s, true, 8.5f, s > 0);
            WorldKit.Decal("Gate banner", m.flagRed, parent, face + Vector3.up * (wallHeight + 1.6f) + outward * .06f, Quaternion.LookRotation(-outward), 1).transform.localScale = new Vector3(1.6f, 2.6f, 1);
        }

        public static void Keep(Transform parent, Vector3 basePos, float size, float height, Palette m, List<GameObject> lit)
        {
            Box("Keep", parent, basePos + Vector3.up * ((height - 4) * .5f), Quaternion.identity, new Vector3(size, height + 4, size), m.stone, .15f, .03f, 11);
            Box("Keep plinth", parent, basePos + Vector3.up * .4f, Quaternion.identity, new Vector3(size + 1.4f, 3, size + 1.4f), m.stone, .4f, .04f, 12);
            Box("Keep band", parent, basePos + Vector3.up * (height - .2f), Quaternion.identity, new Vector3(size + .6f, .5f, size + .6f), m.trim, .06f);
            // Pilaster buttresses at the corners and the middle of each face.
            for (int f = 0; f < 4; f++)
            {
                var dir = Quaternion.Euler(0, f * 90, 0) * Vector3.forward; var side = Vector3.Cross(Vector3.up, dir);
                for (int k = -1; k <= 1; k++)
                    Box("Buttress", parent, basePos + dir * (size * .5f + .3f) + side * (k * size * .48f) + Vector3.up * (height * .5f - 2), Quaternion.LookRotation(dir), new Vector3(1.3f, height - 3, .8f), m.stone, .08f, .02f, f * 3 + k);
                int nm = Mathf.RoundToInt(size / 2.3f);
                for (int k = 0; k < nm; k++)
                    Box("Merlon", parent, basePos + dir * (size * .5f) + side * (-size * .5f + (k + .5f) * size / nm) + Vector3.up * (height + .75f), Quaternion.LookRotation(dir), new Vector3(1.2f, 1.5f, .6f), m.stone, .06f, .02f, k);
                // Two storeys of tall windows.
                for (int row = 0; row < 2; row++)
                    for (int k = -1; k <= 1; k += 2)
                        Window(parent, basePos + dir * (size * .5f) + side * (k * size * .24f) + Vector3.up * (height * (.45f + row * .25f)), dir, .9f, 2f, m, m.trim, null, lit, (row + f) % 2 == 0);
                // Corner bartizans.
                Vector3 corner = basePos + (dir + side) * (size * .5f);
                RoundTower(parent, corner + Vector3.up * (height - 5), 1.5f, 5.5f, m, lit, 80 + f, true, 3.8f);
            }
        }

        /// <summary>A stone hall with tall windows and a slate roof. Ridge along local X.</summary>
        public static void Hall(Transform parent, Vector3 basePos, float yaw, float length, float width, float height, Palette m, List<GameObject> lit, int seed, bool chapel = false)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            Box(chapel ? "Chapel" : "Hall", parent, basePos + Vector3.up * ((height - 3) * .5f), rot, new Vector3(length, height + 3, width), m.stone, .12f, .03f, seed);
            Roof(parent, basePos + Vector3.up * height, rot, length, width, chapel ? 55 : 48, .6f, m.slate, m.stone, m.iron);
            int bays = Mathf.Max(2, Mathf.RoundToInt(length / 4.5f));
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < bays; k++)
                {
                    float x = -length * .5f + (k + .5f) * length / bays;
                    Vector3 outward = rot * new Vector3(0, 0, s);
                    Window(parent, basePos + rot * new Vector3(x, height * .55f, s * width * .5f), outward, .9f, height * .42f, m, m.trim, null, lit, (k + seed) % 2 == 0);
                    if (k > 0) Box("Buttress", parent, basePos + rot * new Vector3(x - length / bays * .5f, height * .4f - 1, s * (width * .5f + .45f)), rot, new Vector3(.9f, height * .8f + 2, .9f), m.stone, .08f, .02f, k);
                }
            if (chapel)
            {
                Vector3 b = basePos + rot * new Vector3(-length * .5f + 1.8f, 0, 0);
                Box("Bell tower", parent, b + Vector3.up * ((height + 7 - 3) * .5f), rot, new Vector3(3.6f, height + 7 + 3, 3.6f), m.stone, .08f, .02f, seed + 1);
                WorldKit.Mesh("Spire", ConeRoof(2.8f, 9, 4), m.slate, parent, b + Vector3.up * (height + 7), rot * Quaternion.Euler(0, 45, 0), Vector3.one, false);
                for (int f = 0; f < 4; f++) { var dir = rot * Quaternion.Euler(0, f * 90, 0) * Vector3.forward; var p = WorldKit.Decal("Belfry", m.dark, parent, b + Vector3.up * (height + 5) + dir * 1.82f, Quaternion.LookRotation(-dir), 1); p.transform.localScale = new Vector3(1, 1.8f, 1); }
            }
            else
                for (int e = -1; e <= 1; e += 2)
                    Box("Chimney", parent, basePos + rot * new Vector3(e * length * .3f, height + width * .3f, width * .18f), rot, new Vector3(1.2f, width * .6f + 3, 1.2f), m.stone, .06f, .02f, e);
        }

        // ------------------------------------------------------------------ town

        /// <summary>
        /// A house facing local +Z: a stone plinth reaching down to the lowest ground under it, a stone or plastered ground
        /// floor, sometimes a jettied timber-framed upper storey, a tiled roof with gables and chimney, door, windows, shutters.
        /// </summary>
        public static void House(Transform parent, Vector3 front, float yaw, Func<float, float, float> ground, Palette m, List<GameObject> lit, Random rng, int seed, List<ParticleSystem> smoke = null)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            int type = rng.Next(3); // 0 stone cottage, 1 timber-framed two storeys, 2 plastered long house
            float W = type == 2 ? 9 + (float)rng.NextDouble() * 3 : 6 + (float)rng.NextDouble() * 2.5f;
            float D = 5 + (float)rng.NextDouble() * 1.6f;
            Vector3 L(float x, float y, float z) => front + rot * new Vector3(x, y, z);
            float gMin = float.MaxValue, gMax = float.MinValue;
            for (int i = 0; i < 9; i++)
            {
                Vector3 p = L((i % 3 - 1) * W * .5f, 0, (i / 3 - 1) * D * .5f);
                float g = ground(p.x, p.z); gMin = Mathf.Min(gMin, g); gMax = Mathf.Max(gMax, g);
            }
            float floor = gMax + .35f;
            Vector3 origin = new Vector3(front.x, floor, front.z);
            Vector3 P(float x, float y, float z) => origin + rot * new Vector3(x, y, z);
            Material lower = type == 0 || rng.NextDouble() < .35 ? m.stone : m.plaster;
            float h1 = 2.9f, h2 = type == 1 ? 2.7f : 0;
            // Plinth.
            float pb = gMin - 1.2f;
            Box("House plinth", parent, P(0, (pb - floor) * .5f, 0), rot, new Vector3(W + .35f, floor - pb, D + .35f), m.stone, .15f, .04f, seed);
            Box("House walls", parent, P(0, h1 * .5f, 0), rot, new Vector3(W, h1, D), lower, .06f, .015f, seed + 1);
            float top = h1;
            float jetty = 0;
            if (type == 1)
            {
                jetty = .4f;
                Box("Jetty beam", parent, P(0, h1 + .1f, 0), rot, new Vector3(W + jetty * 2 + .1f, .22f, D + jetty * 2 + .1f), m.timber, .03f);
                Box("Upper floor", parent, P(0, h1 + .2f + h2 * .5f, 0), rot, new Vector3(W + jetty * 2, h2, D + jetty * 2), m.plaster, .04f, .01f, seed + 2);
                Frame(parent, P(0, h1 + .2f, 0), rot, W + jetty * 2, D + jetty * 2, h2, m, rng);
                top = h1 + .2f + h2;
            }
            else if (lower == m.plaster) Frame(parent, P(0, 0, 0), rot, W, D, h1, m, rng);
            // Roof: ridge along the front (local X).
            Material roofMat = type == 0 ? (rng.NextDouble() < .6 ? m.slate : m.shingle) : (rng.NextDouble() < .65 ? m.clay : m.slate);
            float pitch = type == 2 ? 40 : 46 + (float)rng.NextDouble() * 6;
            float span = D + jetty * 2, len = W + jetty * 2;
            Box("Wall plate", parent, P(0, top + .1f, 0), rot, new Vector3(len + .1f, .2f, span + .1f), m.timber, .03f);
            float rise = Roof(parent, P(0, top + .2f, 0), rot, len, span, pitch, .55f, roofMat, type == 0 ? m.stone : m.plaster, roofMat);
            // Chimney through the roof near one gable.
            float cx = (rng.NextDouble() < .5 ? -1 : 1) * (len * .5f - .9f), cz = -span * .18f;
            float roofAt = top + .2f + rise * (1 - Mathf.Abs(cz) / (span * .5f));
            Box("Chimney", parent, P(cx, (top + roofAt + 1.3f) * .5f, cz), rot, new Vector3(.9f, roofAt + 1.3f - top, .9f), m.stone, .05f, .03f, seed + 3);
            Box("Chimney cap", parent, P(cx, roofAt + 1.35f, cz), rot, new Vector3(1.1f, .15f, 1.1f), m.trim, .03f);
            if (smoke != null && rng.NextDouble() < .45) smoke.Add(Smoke(parent, P(cx, roofAt + 1.6f, cz)));
            // Door with a stone step.
            float dx = type == 2 ? -W * .25f : ((float)rng.NextDouble() - .5f) * (W - 3.5f);
            Vector3 fwd = rot * Vector3.forward;
            Box("Door frame", parent, P(dx, 1.12f, D * .5f + .04f), rot, new Vector3(1.4f, 2.3f, .14f), m.timber, .03f);
            Box("Door", parent, P(dx, 1.05f, D * .5f + .09f), rot, new Vector3(1.05f, 2.1f, .1f), m.door, .02f);
            Box("Door step", parent, P(dx, (gMin - floor - .2f) * .5f, D * .5f + .45f), rot, new Vector3(1.6f, floor - gMin + .2f, .7f), m.trim, .05f);
            var shutter = type == 1 ? null : m.shutters[rng.Next(m.shutters.Length)];
            Material frameMat = type == 0 ? m.trim : m.timber;
            // Front and back windows.
            int nw = Mathf.Max(2, Mathf.FloorToInt((W - 1) / 2.4f));
            for (int k = 0; k < nw; k++)
            {
                float x = -W * .5f + (k + .5f) * W / nw;
                if (Mathf.Abs(x - dx) > 1.3f) Window(parent, P(x, 1.65f, D * .5f), fwd, .85f, 1.05f, m, frameMat, shutter, lit, rng.NextDouble() < .45);
                Window(parent, P(x, 1.65f, -D * .5f), -fwd, .7f, .9f, m, frameMat, shutter, lit, rng.NextDouble() < .25);
                if (type == 1) Window(parent, P(x, h1 + .2f + h2 * .55f, D * .5f + jetty), fwd, .8f, 1f, m, m.timber, null, lit, rng.NextDouble() < .4);
            }
            // A side window under the gable.
            Vector3 side = rot * Vector3.right;
            Window(parent, P(W * .5f, 1.65f, 0), side, .7f, .9f, m, frameMat, shutter, lit, false);
        }

        /// <summary>Exposed timber frame over a plastered storey: sill, head, corner and intermediate posts, braces.</summary>
        static void Frame(Transform parent, Vector3 baseCentre, Quaternion rot, float W, float D, float h, Palette m, Random rng)
        {
            for (int f = 0; f < 4; f++)
            {
                bool longSide = f % 2 == 0;
                float len = longSide ? W : D, off = (longSide ? D : W) * .5f + .03f;
                var fr = rot * Quaternion.Euler(0, f * 90, 0);
                Vector3 F(float x, float y) => baseCentre + fr * new Vector3(x, y, off);
                Box("Sill beam", parent, F(0, .12f), fr, new Vector3(len, .22f, .1f), m.timber, .02f);
                Box("Head beam", parent, F(0, h - .12f), fr, new Vector3(len, .22f, .1f), m.timber, .02f);
                if (h > 2.6f && rng.NextDouble() < .7) Box("Rail", parent, F(0, h * .5f), fr, new Vector3(len, .16f, .09f), m.timber, .02f);
                int posts = Mathf.Max(1, Mathf.RoundToInt(len / 1.5f));
                for (int k = 0; k <= posts; k++)
                {
                    float x = -len * .5f + k * len / posts;
                    Box("Post", parent, F(Mathf.Clamp(x, -len * .5f + .1f, len * .5f - .1f), h * .5f), fr, new Vector3(.2f, h, .1f), m.timber, .02f);
                }
                // Braces at both ends of the face.
                float bw = len / posts, ang = Mathf.Atan2(h - .3f, bw) * Mathf.Rad2Deg, bl = Mathf.Sqrt(bw * bw + (h - .3f) * (h - .3f));
                for (int s = -1; s <= 1; s += 2)
                    Box("Brace", parent, F(s * (len * .5f - bw * .5f), h * .5f), fr * Quaternion.Euler(0, 0, s * -ang), new Vector3(bl, .16f, .08f), m.timber, .02f);
            }
        }

        public static ParticleSystem Smoke(Transform parent, Vector3 pos)
        {
            return WorldKit.Particles("Chimney smoke", parent, pos, WorldKit.Particle("Chimney smoke", new Color(.62f, .6f, .58f, .35f), false), ps =>
            {
                var mm = ps.main; mm.startLifetime = 7; mm.startSpeed = .9f; mm.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.4f); mm.maxParticles = 40; mm.simulationSpace = ParticleSystemSimulationSpace.World;
                var e = ps.emission; e.rateOverTime = 4;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6; sh.radius = .2f;
                var v = ps.velocityOverLifetime; v.enabled = true; v.x = new ParticleSystem.MinMaxCurve(.6f, 1.1f); v.y = new ParticleSystem.MinMaxCurve(0, 0); v.z = new ParticleSystem.MinMaxCurve(.2f, .4f);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .5f, 1, 2.6f));
                var c = ps.colorOverLifetime; c.enabled = true; c.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, alphaKeys = new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.8f, .15f), new GradientAlphaKey(0, 1) } };
            });
        }

        /// <summary>A post-and-rail fence following the ground.</summary>
        public static void Fence(Transform parent, Vector3 a, Vector3 b, Func<float, float, float> ground, Palette m)
        {
            Vector3 d = b - a; d.y = 0; float len = d.magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.2f));
            var rot = Quaternion.LookRotation(d / len);
            for (int k = 0; k <= n; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, k / (float)n); p.y = ground(p.x, p.z);
                Box("Fence post", parent, p + Vector3.up * .55f, rot, new Vector3(.14f, 1.3f, .14f), m.timber, .02f);
                if (k < n)
                {
                    Vector3 q = Vector3.Lerp(a, b, (k + 1) / (float)n); q.y = ground(q.x, q.z);
                    Vector3 mid = (p + q) * .5f; var rr = Quaternion.LookRotation(q - p);
                    for (int r = 0; r < 2; r++) Box("Fence rail", parent, mid + Vector3.up * (.5f + r * .45f), rr, new Vector3(.08f, .1f, (q - p).magnitude + .1f), m.timber, .01f);
                }
            }
        }
    }
}
