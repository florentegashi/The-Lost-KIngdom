using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace LostKingdom.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/AncientCave.unity: a cave system beneath the mountain, carved from one terrain (floor and
    /// walls) under a rock ceiling mesh. Chambers, in order:
    /// collapsed entrance (skylight) → Chasm of Echoes (pillars, moving slab, crumbling stones) → Hall of Blades
    /// (pendulums, darts, spike floor) → Hall of Weights (two stone blocks onto two pressure plates) → sealed door →
    /// Sunken Grotto (a slab ferry wakes and carries the adventurer to the Crystal of Deep Echoes).
    /// </summary>
    public static class CaveBuilder
    {
        const string Scene = "AncientCave";
        const float WallTop = 34f, WaterLevel = -.8f;
        static readonly Vector2 LakeCenter = new Vector2(0, 238), IslandCenter = new Vector2(0, 248);
        const float LakeRadius = 20f, IslandRadius = 6f;
        const float ChasmStart = 52f, ChasmEnd = 93f;

        static float S(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        // ---------------- shapes ----------------
        struct Room { public string name; public Func<float, float, float> sd; public float ceiling; }

        static float Ell(float x, float z, float cx, float cz, float rx, float rz) => (new Vector2((x - cx) / rx, (z - cz) / rz).magnitude - 1) * Mathf.Min(rx, rz);
        static float Cap(float x, float z, float ax, float az, float bx, float bz, float r)
        {
            Vector2 p = new Vector2(x, z), a = new Vector2(ax, az), b = new Vector2(bx, bz), ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude - r;
        }
        static float Box(float x, float z, float x0, float x1, float z0, float z1, float round)
        {
            float cx = (x0 + x1) * .5f, cz = (z0 + z1) * .5f, hx = (x1 - x0) * .5f - round, hz = (z1 - z0) * .5f - round;
            Vector2 d = new Vector2(Mathf.Abs(x - cx) - hx, Mathf.Abs(z - cz) - hz);
            return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0) - round;
        }

        static readonly Room[] Rooms =
        {
            new Room { name = "Collapsed mouth", sd = (x, z) => Cap(x, z, 0, -6, 0, -17, 3.6f), ceiling = 6 },
            new Room { name = "Entrance", sd = (x, z) => Ell(x, z, 0, 2, 13, 12), ceiling = 13 },
            new Room { name = "Passage", sd = (x, z) => Cap(x, z, 0, 10, 0, 46, 4.2f), ceiling = 7 },
            new Room { name = "Chasm", sd = (x, z) => Box(x, z, -15, 15, 43, 101, 5), ceiling = 22 },
            new Room { name = "Blades", sd = (x, z) => Cap(x, z, 0, 100, 0, 152, 3.4f), ceiling = 8.5f },
            new Room { name = "Weights", sd = (x, z) => Box(x, z, -18, 18, 154, 192, 4), ceiling = 12 },
            new Room { name = "Door passage", sd = (x, z) => Cap(x, z, 0, 190, 0, 208, 3f), ceiling = 7 },
            new Room { name = "Grotto", sd = (x, z) => Ell(x, z, 0, 236, 27, 30), ceiling = 19 },
        };

        static float WallNoise(float x, float z) => (WorldKit.Fbm2(x / 9f + 31, z / 9f + 17, 3) - .5f) * 2.6f;

        public static float Inside(float x, float z)
        {
            float d = float.MaxValue;
            foreach (var r in Rooms) d = Mathf.Min(d, r.sd(x, z));
            return d + WallNoise(x, z);
        }

        static float Floor(float x, float z)
        {
            bool weights = z > 152 && z < 194;
            float f = weights ? 0 : (WorldKit.Fbm2(x / 6f, z / 6f, 3) - .5f) * .35f;
            // The chasm: a sheer drop across the whole hall.
            if (z > ChasmStart - 1 && z < ChasmEnd + 1 && Mathf.Abs(x) < 17)
                f = Mathf.Lerp(f, -45, S(ChasmStart - .2f, ChasmStart + .5f, z) * S(ChasmEnd + .2f, ChasmEnd - .5f, z));
            // Underground lake with an island.
            float dl = Vector2.Distance(new Vector2(x, z), LakeCenter);
            f = Mathf.Lerp(f, -8, S(LakeRadius, LakeRadius - 2.5f, dl));
            float di = Vector2.Distance(new Vector2(x, z), IslandCenter);
            f = Mathf.Lerp(f, .5f, S(IslandRadius + 1.5f, IslandRadius - .5f, di));
            return f;
        }

        public static float Height(float x, float z) => Mathf.Lerp(Floor(x, z), WallTop, S(-1.2f, 2.4f, Inside(x, z)));

        static float CeilingHeight(float x, float z)
        {
            float sum = 0, w = 0;
            foreach (var r in Rooms) { float k = Mathf.Exp(-Mathf.Max(r.sd(x, z), -10) / 2.2f); sum += r.ceiling * k; w += k; }
            float c = sum / w;
            // Stalactite ridges and drips.
            float ridged = 1 - Mathf.Abs(WorldKit.Fbm2(x / 7f + 50, z / 7f + 50, 4) * 2 - 1);
            c -= Mathf.Pow(ridged, 3) * 2.6f;
            return c;
        }

        // ---------------- build ----------------
        [MenuItem("The Lost Kingdom/Build/Ancient Cave")]
        public static void Build()
        {
            WorldKit.EnsureFolders();
            WorldKit.NewScene();
            var rng = new Random(2024);

            var rock = WorldKit.Surface("rock_face_03", 5f, new Color(.62f, .62f, .66f), "Cave rock");
            var darkRock = WorldKit.Surface("dark_rock", 4f, new Color(.8f, .8f, .85f), "Cave dark rock");
            var cliff = WorldKit.Surface("cliff_side", 6f, new Color(.7f, .7f, .74f), "Cave cliff");
            var dressed = WorldKit.Surface("medieval_blocks_02", 2.5f, new Color(.7f, .7f, .72f), "Cave dressed stone");
            var wood = WorldKit.Surface("medieval_wood", 1.5f, null, "Old timber");
            var iron = WorldKit.Plain("Old iron", new Color(.16f, .15f, .14f), .45f, .85f);
            var water = WorldKit.Water("Cave water", new Color(.02f, .08f, .1f));
            var crystalColor = Levels.All[1].Accent;
            var glowCrystal = WorldKit.CrystalMaterial("Cave glow crystal", new Color(.35f, .75f, 1f) * .45f);

            // ---------------- terrain (floor + walls) ----------------
            var terrain = WorldKit.CreateTerrain(new WorldKit.TerrainSpec
            {
                name = "Cave terrain", size = new Vector3(90, 90, 300), position = new Vector3(-45, -50, -24), resolution = 513, alphaResolution = 512,
                height = Height,
                layers = new[] { WorldKit.TerrainLayerFor("rocky_terrain_02", 4), WorldKit.TerrainLayerFor("rock_face_03", 7), WorldKit.TerrainLayerFor("dark_rock", 5), WorldKit.TerrainLayerFor("mossy_rock", 5) },
                splat = (x, z, h, slope) =>
                {
                    float wall = S(30, 45, slope); float n = WorldKit.Fbm2(x / 5f, z / 5f, 3);
                    float damp = S(40, 18, Vector2.Distance(new Vector2(x, z), LakeCenter)) * (1 - wall);
                    float floor = 1 - wall;
                    return new[] { floor * (1 - damp) * (.5f + n * .5f), wall * .6f + floor * (1 - n) * .3f, wall * .4f + S(-5, -30, h), damp };
                }
            });
            terrain.drawInstanced = true; terrain.heightmapPixelError = 3;

            var world = WorldKit.Group("World");
            var gameplay = WorldKit.Group("Gameplay");
            var fx = WorldKit.Group("Effects");

            var ceiling = BuildCeiling(world, rock);
            DressWalls(world, rock, darkRock, rng);
            BuildEntrance(world, gameplay, fx, rock, wood, iron, rng);
            BuildChasm(world, gameplay, fx, rock, cliff, dressed, wood, iron, glowCrystal, rng);
            BuildBlades(world, gameplay, fx, dressed, wood, iron, rng);
            var latch = BuildWeights(world, gameplay, fx, dressed, rock, wood, iron, rng);
            var shrine = BuildGrotto(world, gameplay, fx, rock, dressed, water, glowCrystal, crystalColor, rng);
            latch.targets = latch.targets.Concat(shrine.ferry);

            // ---------------- light & atmosphere ----------------
            var sky = WorldKit.Sky("Cave sky", new Color(.5f, .55f, .62f), new Color(.1f, .1f, .1f), .9f);
            // Shadowy but clearly visible, like the forest: a soft grey-blue haze instead of black, so every hall can be seen.
            WorldKit.Atmosphere(sky, new Color(.24f, .26f, .3f), .005f, new Color(.44f, .48f, .56f), new Color(.36f, .38f, .44f), new Color(.2f, .2f, .22f));
            // Light in a cave bounces from every side: a flat fill reads better than sky/ground ambient under a ceiling.
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.72f, .76f, .84f);
            // Generated scenes are never baked, so the ambient probe must be filled at runtime or the cave stays black.
            WorldKit.Group("Ambient light", gameplay).gameObject.AddComponent<SceneAmbient>().ambient = RenderSettings.ambientLight;
            RenderSettings.reflectionIntensity = .55f;
            WorldKit.GlobalVolume("Post processing", WorldKit.Profile("Cave grade", new WorldKit.Grade { exposure = 1.15f, contrast = 8, saturation = -4, bloom = .9f, bloomThreshold = 1.1f, vignette = .18f, temperature = -6, shadows = new Color(.92f, .97f, 1.08f), highlights = new Color(1.06f, 1f, .92f) }));

            // ---------------- map ----------------
            var mapGroup = WorldKit.Group("Map", gameplay);
            var levelMap = WorldKit.Marker<LevelMap>("Level map", mapGroup, Vector3.zero);
            levelMap.worldMin = new Vector2(-48, -24); levelMap.worldMax = new Vector2(48, 274); levelMap.mapTitle = "The Ancient Cave";
            var rEntrance = WorldKit.Region(mapGroup, "entrance", "Fallen Mouth", new Vector3(0, 4, 0), new Vector3(30, 14, 44), true);
            var rChasm = WorldKit.Region(mapGroup, "chasm", "Chasm of Echoes", new Vector3(0, 4, 72), new Vector3(34, 60, 58));
            var rBlades = WorldKit.Region(mapGroup, "blades", "Hall of Blades", new Vector3(0, 4, 126), new Vector3(14, 14, 50));
            var rWeights = WorldKit.Region(mapGroup, "weights", "Hall of Weights", new Vector3(0, 4, 173), new Vector3(38, 14, 40));
            var rGrotto = WorldKit.Region(mapGroup, "grotto", "Sunken Grotto", new Vector3(0, 4, 236), new Vector3(56, 20, 58));
            WorldKit.MapMark(mapGroup, MapMarkerKind.Landmark, "Chasm of Echoes", new Vector3(0, 0, 72), 0, rChasm);
            WorldKit.MapMark(mapGroup, MapMarkerKind.Landmark, "Hall of Blades", new Vector3(0, 0, 126), 0, rBlades);
            WorldKit.MapMark(mapGroup, MapMarkerKind.Gate, "Sealed door", new Vector3(0, 0, 198), 0, rWeights);
            WorldKit.MapMark(mapGroup, MapMarkerKind.Objective, "The crystal's echo", new Vector3(0, 0, 240), 16, null, "AncientCave/weights");
            WorldKit.MapMark(mapGroup, MapMarkerKind.Crystal, "Crystal of Deep Echoes", new Vector3(IslandCenter.x, 0, IslandCenter.y), 0, null, null, "AncientCave/weights");

            // ---------------- player ----------------
            var spawn = WorldKit.Group("Spawn", gameplay); spawn.position = new Vector3(0, Height(0, -6) + .1f, -6); spawn.rotation = Quaternion.identity;
            var gm = WorldKit.PlayerRig(spawn, Music.Cave, Ambience.Cave, "Find the Crystal of Deep Echoes, somewhere in the depths beneath the mountain.");
            gm.transform.SetParent(gameplay, true);

            var chasmNote = WorldKit.Marker<BoxCollider>("Chasm edge", gameplay, new Vector3(0, 2, 47));
            chasmNote.size = new Vector3(30, 6, 4);
            var ot = chasmNote.gameObject.AddComponent<ObjectiveTrigger>();
            ot.objective = "Cross the Chasm of Echoes. The old stones will not hold for long."; ot.notice = "The ground falls away into darkness";
            var weightsNote = WorldKit.Marker<BoxCollider>("Hall of Weights entry", gameplay, new Vector3(0, 2, 157));
            weightsNote.size = new Vector3(10, 6, 4);
            var ow = weightsNote.gameObject.AddComponent<ObjectiveTrigger>();
            ow.objective = "Open the sealed door. Its two plates need a weight heavier than a traveller."; ow.skipIfFlag = "weights";

            ceiling.gameObject.SetActive(false);
            levelMap.illustration = WorldKit.BakeMap(Scene, levelMap.worldMin, levelMap.worldMax, terrain, WaterLevel, 1024);
            ceiling.gameObject.SetActive(true);

            CreatureKit.Flock(WorldKit.Group("Creatures (roaming)"), new Vector3(0, 0, 172), 2, 0, 8f);
            WorldKit.SaveScene(Scene);
            Debug.Log("LKTEST cave built");
        }

        static MonoBehaviour[] Concat(this MonoBehaviour[] a, params MonoBehaviour[] b)
        {
            var l = new List<MonoBehaviour>(a ?? new MonoBehaviour[0]); l.AddRange(b); return l.ToArray();
        }

        // ---------------- ceiling ----------------
        static Transform BuildCeiling(Transform world, Material rock)
        {
            const float x0 = -44, x1 = 44, z0 = -23, z1 = 275, cell = 1.25f;
            int nx = Mathf.CeilToInt((x1 - x0) / cell) + 1, nz = Mathf.CeilToInt((z1 - z0) / cell) + 1;
            var v = new Vector3[nx * nz]; var uv = new Vector2[nx * nz];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = x0 + i * cell, z = z0 + j * cell;
                    float y = CeilingHeight(x, z);
                    // Where rock is solid, tuck the sheet up inside the walls.
                    y = Mathf.Lerp(y, WallTop - 2, S(1.5f, 6f, Inside(x, z)));
                    v[j * nx + i] = new Vector3(x, y, z); uv[j * nx + i] = new Vector2(x, z);
                }
            var tris = new List<int>();
            Vector2 skylight = new Vector2(3, -1);
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    Vector3 mid = (v[a] + v[d]) * .5f;
                    if (Vector2.Distance(new Vector2(mid.x, mid.z), skylight) < 3.4f + Mathf.Sin(mid.x * 2.3f + mid.z) * .5f) continue;
                    tris.AddRange(new[] { a, b, c, b, d, c });   // wound to face downward
                }
            var mesh = new Mesh { name = "Cave ceiling" }; mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = v; mesh.uv = uv; mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            Vector3 avg = Vector3.zero; foreach (var n in mesh.normals) avg += n;
            if (avg.y > 0) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            string path = "Assets/LostKingdomGenerated/Meshes/CaveCeiling.asset";
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
            var go = WorldKit.Mesh("Cave ceiling", mesh, rock, world, Vector3.zero, Quaternion.identity, Vector3.one, true);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            return go.transform;
        }

        // ---------------- wall dressing ----------------
        static void DressWalls(Transform world, Material rock, Material dark, Random rng)
        {
            var g = WorldKit.Group("Wall rocks", world);
            int placed = 0;
            for (int n = 0; n < 9000 && placed < 260; n++)
            {
                float x = (float)(rng.NextDouble() * 84 - 42), z = (float)(rng.NextDouble() * 292 - 20);
                float d = Inside(x, z);
                if (d < .2f || d > 1.6f) continue;
                // Keep gameplay lanes and the chasm crossing clear.
                if (z > ChasmStart - 2 && z < ChasmEnd + 2 && Mathf.Abs(x) < 6) continue;
                float y = Floor(x, z) + (float)rng.NextDouble() * 9 - 1;
                if (y < -40) y = -40 + (float)rng.NextDouble() * 30;
                float s = 1.8f + (float)rng.NextDouble() * 3.2f;
                WorldKit.Mesh("Wall rock", WorldKit.Rock(700 + n % 40, .4f, .3f), rng.NextDouble() < .5 ? rock : dark, g, new Vector3(x, y, z),
                              Quaternion.Euler(rng.Next(360), rng.Next(360), rng.Next(360)), new Vector3(s, s * (.7f + (float)rng.NextDouble() * .6f), s), true);
                placed++;
            }
            // Stalagmites in the corners of the larger chambers.
            for (int n = 0, made = 0; n < 4000 && made < 60; n++)
            {
                float x = (float)(rng.NextDouble() * 70 - 35), z = (float)(rng.NextDouble() * 290 - 18);
                float d = Inside(x, z);
                if (d > -.8f || d < -4f) continue;
                if (Mathf.Abs(x) < 5 || (z > ChasmStart - 3 && z < ChasmEnd + 3) || (z > 150 && z < 196 && Mathf.Abs(x) < 15)) continue;
                if (Vector2.Distance(new Vector2(x, z), LakeCenter) < LakeRadius + 2) continue;
                float h = 1.2f + (float)rng.NextDouble() * 3.5f;
                WorldKit.Mesh("Stalagmite", WorldKit.Cone(.35f + h * .12f, h, 9), dark, g, new Vector3(x, Floor(x, z) - .1f, z), Quaternion.Euler(0, rng.Next(360), 0), Vector3.one, true, true);
                made++;
            }
            // Stalactites.
            for (int n = 0, made = 0; n < 4000 && made < 120; n++)
            {
                float x = (float)(rng.NextDouble() * 70 - 35), z = (float)(rng.NextDouble() * 290 - 18);
                if (Inside(x, z) > -1.5f) continue;
                float top = CeilingHeight(x, z), h = 1 + (float)rng.NextDouble() * 3;
                if (top - h < 4.2f) continue;
                WorldKit.Mesh("Stalactite", WorldKit.Cone(.3f + h * .1f, h, 8), dark, g, new Vector3(x, top + .3f, z), Quaternion.Euler(180, rng.Next(360), 0), Vector3.one, false);
                made++;
            }
        }

        // ---------------- helpers ----------------
        static void Torch(Transform parent, Transform fx, Material wood, Material iron, Vector3 wallPoint, Vector3 outward)
        {
            outward.y = 0; outward.Normalize();
            var g = WorldKit.Group("Torch", parent); g.position = wallPoint;
            WorldKit.StoneBlock("Bracket", g, wallPoint, Quaternion.LookRotation(outward), new Vector3(.12f, .35f, .12f), iron, 1, false);
            var stick = WorldKit.Mesh("Torch stick", WorldKit.Column(.05f, .75f, 6, false, 2), wood, g, wallPoint + outward * .18f - Vector3.up * .25f, Quaternion.FromToRotation(Vector3.up, (Vector3.up + outward * .45f).normalized), Vector3.one, false);
            Vector3 flame = wallPoint + outward * .5f + Vector3.up * .5f;
            WorldKit.Fire(fx, flame, .32f);
            var l = WorldKit.PointLight("Torch light", g, flame + outward * .3f, new Color(1f, .62f, .32f), 14f, 24);
            l.gameObject.AddComponent<FlickerLight>().amount = .18f;
        }

        static void CrystalCluster(Transform parent, Material mat, Vector3 at, float size, Random rng, bool light = true)
        {
            var g = WorldKit.Group("Glow crystals", parent); g.position = at;
            int n = 3 + rng.Next(4);
            for (int i = 0; i < n; i++)
            {
                float h = size * (.5f + (float)rng.NextDouble());
                var rot = Quaternion.Euler((float)rng.NextDouble() * 50 - 25, rng.Next(360), (float)rng.NextDouble() * 50 - 25);
                WorldKit.Mesh("Shard", WorldKit.CrystalMesh(.12f + h * .1f, h), mat, g, at + new Vector3((float)rng.NextDouble() - .5f, -.15f, (float)rng.NextDouble() - .5f) * size * .6f, rot, Vector3.one, false);
            }
            if (light) { var l = WorldKit.PointLight("Crystal glow", g, at + Vector3.up * size * .6f, new Color(.35f, .7f, 1f), 7f, 13); }
        }

        static void Rest(Transform gameplay, Material rock, string name, Vector3 p, float yaw)
        {
            var g = WorldKit.Group("Resting place " + name, gameplay); g.position = p;
            var col = g.gameObject.AddComponent<BoxCollider>(); col.size = new Vector3(5, 3, 5); col.center = Vector3.up;
            var cp = g.gameObject.AddComponent<Checkpoint>(); cp.displayName = name;
            WorldKit.Mesh("Cairn", WorldKit.Rock(140 + (int)p.z, .2f, .5f), rock, g, p + Vector3.up * .2f, Quaternion.Euler(0, yaw, 0), new Vector3(1.2f, .7f, 1.1f));
            WorldKit.Mesh("Cairn top", WorldKit.Rock(141 + (int)p.z, .2f, .5f), rock, g, p + Vector3.up * .75f, Quaternion.Euler(0, yaw + 40, 0), new Vector3(.8f, .5f, .7f));
            WorldKit.Decal("Ward rune", WorldKit.GlyphDecal("Ward rune", Glyph.Star, new Color(1, .75f, .4f) * .2f), g, p + Vector3.up * .85f + Quaternion.Euler(0, yaw, 0) * Vector3.back * .42f, Quaternion.Euler(0, yaw, 0), .45f);
            cp.glowLight = WorldKit.PointLight("Rest glow", g, p + Vector3.up * 1.5f, new Color(1, .75f, .45f), 1.6f, 6);
            var sp = WorldKit.Group("Respawn", g); sp.position = p + Quaternion.Euler(0, yaw, 0) * Vector3.back * 2 + Vector3.up * .2f; sp.rotation = Quaternion.Euler(0, yaw + 180, 0);
            cp.respawnPoint = sp;
            WorldKit.MapMark(g, MapMarkerKind.Rest, "", p);
        }

        static Vector3 G(float x, float z, float up = 0) => new Vector3(x, Height(x, z) + up, z);

        // ---------------- entrance ----------------
        static void BuildEntrance(Transform world, Transform gameplay, Transform fx, Material rock, Material wood, Material iron, Random rng)
        {
            var g = WorldKit.Group("Fallen Mouth", world);
            // The way back is buried under a rockfall.
            for (int i = 0; i < 14; i++)
            {
                Vector3 p = new Vector3((float)rng.NextDouble() * 8 - 4, (float)rng.NextDouble() * 5 - .5f, -16 - (float)rng.NextDouble() * 4);
                float s = 1.6f + (float)rng.NextDouble() * 2.4f;
                WorldKit.Mesh("Rockfall", WorldKit.Rock(300 + i, .45f, .2f), rock, g, p, Quaternion.Euler(rng.Next(360), rng.Next(360), 0), Vector3.one * s, true);
            }
            var shaft = new GameObject("Daylight shaft").AddComponent<Light>(); shaft.transform.SetParent(g, false);
            shaft.type = LightType.Spot; shaft.transform.position = new Vector3(3, 17, -1); shaft.transform.rotation = Quaternion.Euler(84, 10, 0);
            shaft.spotAngle = 40; shaft.innerSpotAngle = 18; shaft.range = 40; shaft.intensity = 420; shaft.color = new Color(1f, .93f, .8f); shaft.shadows = LightShadows.Soft;
            WorldKit.DustMotes(fx, new Vector3(3, 5, -1), new Vector3(5, 10, 5), new Color(1f, .95f, .8f, .8f), 160);
            WorldKit.Mist(fx, new Vector3(0, .6f, 4), new Vector3(18, 1, 16), new Color(.5f, .55f, .6f, .12f), 5, 18);
            // Moss and roots where the light reaches.
            var moss = WorldKit.Surface("mossy_rock", 3f, null, "Cave moss rock");
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = G(3 + (float)rng.NextDouble() * 6 - 3, -1 + (float)rng.NextDouble() * 6 - 3, -.3f);
                WorldKit.Mesh("Mossy stone", WorldKit.Rock(330 + i, .2f, .55f), moss, g, p, Quaternion.Euler(0, rng.Next(360), 0), Vector3.one * (.6f + (float)rng.NextDouble()), true);
            }
            var roots = new[] { new Vector3(1.5f, 13, -2), new Vector3(2.2f, 9, -1.4f), new Vector3(1.4f, 5.5f, -.5f) };
            WorldKit.Mesh("Hanging roots", WorldKit.Tube("CaveRoots", roots, .18f, .04f), WorldKit.Surface("pine_bark", 1f, new Color(.5f, .4f, .3f), "Root bark"), g, Vector3.zero, Quaternion.identity, Vector3.one, false);
            // Remains of an old expedition: crates and a fallen lantern pole.
            WorldKit.StoneBlock("Crate", g, G(-7, 4, .45f), Quaternion.Euler(0, 18, 0), new Vector3(.9f, .9f, .9f), wood, 1);
            WorldKit.StoneBlock("Crate", g, G(-7.6f, 5.2f, .35f), Quaternion.Euler(0, 52, 0), new Vector3(.7f, .7f, .7f), wood, 2);
            Torch(g, fx, wood, iron, new Vector3(-9.8f, 2.1f, 9), new Vector3(1, 0, -.2f));
            Torch(g, fx, wood, iron, new Vector3(4.4f, 2.1f, 28), new Vector3(-1, 0, 0));
        }

        // ---------------- chasm ----------------
        static void BuildChasm(Transform world, Transform gameplay, Transform fx, Material rock, Material cliff, Material dressed, Material wood, Material iron, Material glow, Random rng)
        {
            var g = WorldKit.Group("Chasm of Echoes", world);
            var play = WorldKit.Group("Chasm crossing", gameplay);
            Rest(gameplay, rock, "Chasm's Edge", G(9, 47), -90);

            // The broken bridge: a line of wide stone blocks on old pillars, with short gaps that a single jump clears easily
            // (about 1 m, while a running jump covers over 4 m). The last two blocks are old and crumble, but only after
            // a long warning, and they come back.
            const int count = 9; const float first = 54.3f, pitch = 4.6f;
            for (int i = 0; i < count; i++)
            {
                float z = first + i * pitch, x = (i % 2 == 0 ? -.35f : .35f);
                bool crumbles = i >= count - 3 && i < count - 1;
                var block = WorldKit.StoneBlock(crumbles ? "Crumbling stone" : "Bridge stone", play, new Vector3(x, -.45f, z), Quaternion.Euler(0, (i % 3 - 1) * 4, 0), new Vector3(4.6f, .9f, 3.6f), crumbles ? rock : dressed, 20 + i, true, .1f, .04f);
                if (crumbles) { var cp = block.AddComponent<CrumblingPlatform>(); cp.warningTime = 2.6f; cp.respawnTime = 3f; }
                else WorldKit.StoneBlock("Bridge pillar", g, new Vector3(x, -20.9f, z), Quaternion.Euler(0, i * 17, 0), new Vector3(2.4f, 40, 2.4f), dressed, 40 + i, false, .1f, .05f);
                // A faint glowing rune on each block shows where to land in the gloom.
                WorldKit.PointLight("Bridge glow", g, new Vector3(x, 1.2f, z), crumbles ? new Color(1f, .55f, .3f) : new Color(.45f, .75f, 1f), 2.2f, 5);
            }
            Rest(gameplay, rock, "Far Ledge", G(8, 97), -90);

            // Cliff faces down into the dark.
            for (int i = 0; i < 70; i++)
            {
                bool near = i % 2 == 0;
                float z = near ? ChasmStart + (float)rng.NextDouble() * 1.5f : ChasmEnd - (float)rng.NextDouble() * 1.5f;
                // Kept well below the walking level, so none can be mistaken for a step; no colliders, so a fall always ends at the bottom.
                float size = 3 + (float)rng.NextDouble() * 4;
                Vector3 p = new Vector3((float)rng.NextDouble() * 30 - 15, -(size + 6) - (float)rng.NextDouble() * 30, z);
                WorldKit.Mesh("Chasm rock", WorldKit.Rock(500 + i % 30, .5f, .2f), cliff, g, p, Quaternion.Euler(rng.Next(360), rng.Next(360), 0), Vector3.one * size, false);
            }
            // Glow crystals far below and in the walls give the depth a shape.
            for (int i = 0; i < 12; i++)
            {
                float z = Mathf.Lerp(ChasmStart + 3, ChasmEnd - 3, (float)rng.NextDouble());
                CrystalCluster(g, glow, new Vector3((float)rng.NextDouble() * 24 - 12, -38 + (float)rng.NextDouble() * 8, z), 2.5f, rng, i % 2 == 0);
            }
            for (int i = 0; i < 6; i++)
            {
                float z = Mathf.Lerp(ChasmStart, ChasmEnd, i / 5f), side = i % 2 == 0 ? -1 : 1;
                CrystalCluster(g, glow, new Vector3(side * 13.5f, 4 + (float)rng.NextDouble() * 6, z), 1.3f, rng, true);
            }
            // Crystal veins in the roof light the crossing from above.
            float[] hz = { 57, 69, 81, 91 };
            for (int i = 0; i < hz.Length; i++)
            {
                float x = i % 2 == 0 ? -4.5f : 4.5f, top = CeilingHeight(x, hz[i]);
                var cl = WorldKit.Group("Roof crystals", g); cl.position = new Vector3(x, top - .6f, hz[i]);
                for (int k = 0; k < 5; k++)
                    WorldKit.Mesh("Roof shard", WorldKit.CrystalMesh(.2f, 1.2f + k * .25f), glow, cl, cl.position + new Vector3(k * .35f - .7f, 0, (k % 2) * .4f), Quaternion.Euler(180 + k * 9 - 18, k * 70, 0), Vector3.one, false);
                WorldKit.PointLight("Roof crystal light", cl, cl.position + Vector3.down * 2, new Color(.4f, .72f, 1f), 16, 28);
            }
            WorldKit.Mist(fx, new Vector3(0, -20, 72), new Vector3(28, 12, 38), new Color(.25f, .4f, .55f, .1f), 12, 40);
            Torch(g, fx, wood, iron, new Vector3(-5.8f, 2.1f, 45), new Vector3(1, 0, 0));
            Torch(g, fx, wood, iron, new Vector3(5.8f, 2.1f, 99), new Vector3(-1, 0, 0));
        }

        // ---------------- hall of blades ----------------
        static void BuildBlades(Transform world, Transform gameplay, Transform fx, Material dressed, Material wood, Material iron, Random rng)
        {
            var g = WorldKit.Group("Hall of Blades", world);
            var play = WorldKit.Group("Blade traps", gameplay);
            var bladeMat = WorldKit.Plain("Blade steel", new Color(.42f, .42f, .44f), .7f, 1f);
            var dartMat = WorldKit.Plain("Dart", new Color(.25f, .2f, .15f), .2f);

            // Dressed-stone floor and arches: this hall was built.
            for (float z = 103; z < 151; z += 4)
                WorldKit.StoneBlock("Floor flag", g, new Vector3(0, -.12f, z), Quaternion.identity, new Vector3(5.4f, .3f, 3.9f), dressed, (int)z, true, .05f, .02f);
            for (float z = 104; z < 152; z += 12)
            {
                for (int side = -1; side <= 1; side += 2)
                    WorldKit.StoneBlock("Arch pier", g, new Vector3(side * 3.1f, 3.2f, z), Quaternion.identity, new Vector3(.9f, 6.4f, 1.1f), dressed, (int)z + side, true);
                WorldKit.StoneBlock("Arch lintel", g, new Vector3(0, 6.9f, z), Quaternion.identity, new Vector3(7.1f, 1f, 1.1f), dressed, (int)z + 5, false);
            }

            // Pendulum blades.
            float[] bz = { 111, 117, 123 };
            for (int i = 0; i < bz.Length; i++)
            {
                var pivot = WorldKit.Group("Pendulum", play); pivot.position = new Vector3(0, 7.2f, bz[i]);
                WorldKit.StoneBlock("Pendulum arm", pivot, pivot.position + Vector3.down * 2.6f, Quaternion.identity, new Vector3(.12f, 5.2f, .12f), iron, i, false);
                WorldKit.Mesh("Pendulum blade", WorldKit.Disc(1.15f, 24), bladeMat, pivot, pivot.position + Vector3.down * 5.6f, Quaternion.Euler(0, 0, 0) * Quaternion.Euler(0, 90, 90), new Vector3(1, 1, .5f), false);
                var col = pivot.gameObject.AddComponent<BoxCollider>(); col.isTrigger = true; col.center = new Vector3(0, -5.6f, 0); col.size = new Vector3(2.2f, 1.2f, .35f);
                var rb = pivot.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
                var sw = pivot.gameObject.AddComponent<SwingingObstacle>(); sw.swingAxis = Vector3.forward; sw.angle = 58; sw.frequency = .42f; sw.phase = i * .33f; sw.knockback = 8;
            }

            // Dart slits in the walls.
            float[] dz = { 129, 131.5f, 134 };
            for (int i = 0; i < dz.Length; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                var trap = WorldKit.Group("Dart slit", play); trap.position = new Vector3(side * 2.65f, 1.15f, dz[i]); trap.rotation = Quaternion.LookRotation(new Vector3(-side, 0, 0));
                WorldKit.StoneBlock("Slit housing", g, new Vector3(side * 2.85f, 1.15f, dz[i]), Quaternion.identity, new Vector3(.45f, .5f, .7f), dressed, 60 + i, false);
                var dt = trap.gameObject.AddComponent<DartTrap>(); dt.interval = 1.6f; dt.phase = i * .5f; dt.range = 6.5f; dt.speed = 14; dt.dartMaterial = dartMat;
            }

            // Spike floor.
            float[] sz = { 139.5f, 143.5f, 147.5f };
            for (int i = 0; i < sz.Length; i++)
            {
                var panel = WorldKit.Group("Spike floor", play); panel.position = new Vector3(0, 0, sz[i]);
                var spikes = WorldKit.Group("Spikes", panel); spikes.localPosition = Vector3.zero;
                for (int a = 0; a < 6; a++)
                    for (int b = 0; b < 4; b++)
                        WorldKit.Mesh("Spike", WorldKit.Cone(.09f, .75f, 6), iron, spikes, panel.position + new Vector3(-2.1f + a * .84f, 0, -1.3f + b * .86f), Quaternion.identity, Vector3.one, false);
                var col = panel.gameObject.AddComponent<BoxCollider>(); col.isTrigger = true; col.center = new Vector3(0, .5f, 0); col.size = new Vector3(5.2f, 1f, 3.6f);
                var hz = panel.gameObject.AddComponent<Hazard>(); hz.push = 4;
                var th = panel.gameObject.AddComponent<TimedHazard>(); th.movingPart = spikes; th.hiddenOffset = new Vector3(0, -.8f, 0); th.period = 2.6f; th.activeTime = 1f; th.phase = i * .85f; th.hazard = hz;
            }
            Rest(gameplay, dressed, "Hall's End", G(9, 158), -90);
            Torch(g, fx, wood, iron, new Vector3(-2.55f, 2.6f, 108), new Vector3(1, 0, 0));
            Torch(g, fx, wood, iron, new Vector3(2.55f, 2.6f, 126), new Vector3(-1, 0, 0));
            Torch(g, fx, wood, iron, new Vector3(-2.55f, 2.6f, 145), new Vector3(1, 0, 0));
        }

        // ---------------- hall of weights ----------------
        static PowerLatch BuildWeights(Transform world, Transform gameplay, Transform fx, Material dressed, Material rock, Material wood, Material iron, Random rng)
        {
            var g = WorldKit.Group("Hall of Weights", world);
            var play = WorldKit.Group("Weights puzzle", gameplay);
            var plateMat = WorldKit.Plain("Plate bronze", new Color(.42f, .3f, .16f), .55f, .8f);

            // The sealed door and its frame.
            var frame = WorldKit.Group("Door frame", g);
            WorldKit.StoneBlock("Door jamb", frame, new Vector3(-4.1f, 3.6f, 197), Quaternion.identity, new Vector3(2.2f, 7.2f, 2.4f), dressed, 1);
            WorldKit.StoneBlock("Door jamb", frame, new Vector3(4.1f, 3.6f, 197), Quaternion.identity, new Vector3(2.2f, 7.2f, 2.4f), dressed, 2);
            WorldKit.StoneBlock("Door lintel", frame, new Vector3(0, 7.9f, 197), Quaternion.identity, new Vector3(10.6f, 1.6f, 2.6f), dressed, 3);
            var door = WorldKit.StoneBlock("Sealed door", play, new Vector3(0, 3.5f, 197), Quaternion.identity, new Vector3(6.2f, 7f, .9f), dressed, 4, true, .05f, .02f);
            var md = door.AddComponent<MechanismDoor>(); md.openOffset = new Vector3(0, -7.4f, 0); md.openSpeed = 1.2f; md.requiredPower = 99;
            WorldKit.Decal("Door carving", WorldKit.GlyphDecal("Door seal", Glyph.Mountain, new Color(.4f, .7f, 1f) * .25f, 2, .2f), door.transform, new Vector3(0, 4.3f, 196.53f), Quaternion.LookRotation(Vector3.forward), 1.6f);

            // Two plates in front of the door; two blocks left behind by the builders.
            var latch = WorldKit.Group("Door mechanism", play).gameObject.AddComponent<PowerLatch>();
            latch.latchId = "weights"; latch.requiredPower = 2;
            latch.firedNotice = "Deep below, old machinery groans awake";
            latch.firedObjective = "Cross the underground lake and claim the Crystal of Deep Echoes";
            var focus = WorldKit.Group("Door focus", play); focus.position = new Vector3(0, 3, 197); latch.focusPoint = focus;
            Vector3[] plates = { new Vector3(-7, 0, 184), new Vector3(7, 0, 184) };
            foreach (var p in plates)
            {
                var root = WorldKit.Group("Pressure plate", play); root.position = p;
                WorldKit.StoneBlock("Plate socket", g, p + Vector3.down * .1f, Quaternion.identity, new Vector3(3, .3f, 3), dressed, (int)p.x + 40, true);
                var plate = WorldKit.StoneBlock("Plate", root, p + Vector3.up * .08f, Quaternion.identity, new Vector3(2.3f, .14f, 2.3f), plateMat, 1, false);
                var col = root.gameObject.AddComponent<BoxCollider>(); col.center = Vector3.up * .5f; col.size = new Vector3(2f, 1f, 2f);
                var pp = root.gameObject.AddComponent<PressurePlate>(); pp.plate = plate.transform; pp.playerCounts = false; pp.targets = new MonoBehaviour[] { latch };
                WorldKit.Decal("Plate mark", WorldKit.GlyphDecal("Plate mark", Glyph.Mountain, new Color(.4f, .7f, 1f) * .15f, 0, .25f), root, p + Vector3.up * .16f, Quaternion.LookRotation(Vector3.down), 1.4f);
            }
            Vector3[] blocks = { new Vector3(-13, 1, 166), new Vector3(12, 1, 170) };
            for (int i = 0; i < blocks.Length; i++)
            {
                var b = WorldKit.StoneBlock("Heavy block", play, blocks[i], Quaternion.identity, new Vector3(1.9f, 1.9f, 1.9f), dressed, 70 + i, true, .08f, .03f);
                b.AddComponent<PushableBlock>();
                WorldKit.Decal("Block mark", WorldKit.GlyphDecal("Plate mark", Glyph.Mountain, new Color(.4f, .7f, 1f) * .15f, 0, .25f), b.transform, blocks[i] + Vector3.up * .96f, Quaternion.LookRotation(Vector3.down), 1.2f);
            }
            // Fallen masonry frames the room without blocking the lanes.
            for (int i = 0; i < 10; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                Vector3 p = new Vector3(side * (15 + (float)rng.NextDouble() * 2), .4f, 158 + (float)rng.NextDouble() * 32);
                WorldKit.StoneBlock("Fallen block", g, p, Quaternion.Euler(rng.Next(-8, 8), rng.Next(360), rng.Next(-8, 8)), new Vector3(1.6f, 1, 1.2f) * (.8f + (float)rng.NextDouble() * .6f), dressed, 80 + i);
            }
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? -16 : 16, z = i % 2 == 0 ? 160 : 188;
                Torch(g, fx, wood, iron, new Vector3(x * .98f, 2.4f, z), new Vector3(-Mathf.Sign(x), 0, 0));
            }
            WorldKit.DustMotes(fx, new Vector3(0, 3, 175), new Vector3(30, 6, 34), new Color(.9f, .85f, .7f, .5f), 80);
            latch.targets = new MonoBehaviour[] { md };
            return latch;
        }

        // ---------------- grotto ----------------
        static GrottoResultHolder BuildGrotto(Transform world, Transform gameplay, Transform fx, Material rock, Material dressed, Material water, Material glow, Color crystalColor, Random rng)
        {
            var g = WorldKit.Group("Sunken Grotto", world);
            var play = WorldKit.Group("Grotto", gameplay);
            WorldKit.Mesh("Lake surface", WorldKit.Disc(LakeRadius + 1.5f, 64), water, g, new Vector3(LakeCenter.x, WaterLevel, LakeCenter.y), Quaternion.identity, Vector3.one, false);
            var deep = WorldKit.Marker<BoxCollider>("Deep water", play, new Vector3(LakeCenter.x, WaterLevel - 1.6f, LakeCenter.y));
            deep.isTrigger = true; deep.size = new Vector3(LakeRadius * 2 + 4, 1.2f, LakeRadius * 2 + 4);
            deep.gameObject.AddComponent<Hazard>().fatal = true;
            Rest(gameplay, rock, "Grotto Shore", G(10, 214), -90);

            // The ferry: a carved slab on chains that wakes with the door.
            var ferry = WorldKit.StoneBlock("Stone ferry", play, new Vector3(0, -.35f, 221), Quaternion.identity, new Vector3(4, .7f, 4), dressed, 90, true, .1f, .04f);
            var mp = ferry.AddComponent<MovingPlatform>(); mp.running = false; mp.speed = 1.8f; mp.pause = 2.2f; mp.localWaypoints = new[] { Vector3.zero, new Vector3(0, 0, 17.5f) };
            WorldKit.Decal("Ferry rune", WorldKit.GlyphDecal("Ferry rune", Glyph.Water, new Color(.4f, .75f, 1f) * .4f, 0, .2f), ferry.transform, new Vector3(0, .01f, 221), Quaternion.LookRotation(Vector3.down), 2f);
            for (int side = -1; side <= 1; side += 2)
                WorldKit.Mesh("Ferry chain", WorldKit.Column(.05f, 18, 4, false, 1), WorldKit.Plain("Old iron", new Color(.16f, .15f, .14f), .45f, .85f), g, new Vector3(side * 2.2f, -.5f, 220), Quaternion.Euler(90, 0, 0), Vector3.one, false);
            // Landing steps on both shores.
            WorldKit.StoneBlock("Landing", g, new Vector3(0, -.4f, 217), Quaternion.identity, new Vector3(5, .8f, 3), dressed, 91);
            WorldKit.StoneBlock("Island landing", g, new Vector3(0, .1f, 241.3f), Quaternion.identity, new Vector3(4.6f, .8f, 2.4f), dressed, 92);

            // The island shrine.
            Vector3 c = new Vector3(IslandCenter.x, .5f, IslandCenter.y);
            for (int i = 0; i < 6; i++)
            {
                float a = (i + .5f) / 6 * Mathf.PI * 2;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.2f; p.y = Height(p.x, p.z) - .2f;
                if (Mathf.Abs(p.x) < 2 && p.z < c.z) continue;
                WorldKit.Mesh("Shrine column", WorldKit.Column(.4f, i % 2 == 0 ? 4.5f : 2.6f, 10, i % 2 == 1, 40 + i), dressed, g, p, Quaternion.identity, Vector3.one, true, true);
            }
            var shrineGo = WorldKit.Group("Crystal shrine", play); shrineGo.position = c + Vector3.up * .9f;
            WorldKit.Mesh("Pedestal", WorldKit.Column(.55f, 1f, 8, false, 3), dressed, shrineGo, c + Vector3.up * .5f, Quaternion.identity, Vector3.one, true, true);
            var crystalT = WorldKit.Group("Crystal", shrineGo); crystalT.localPosition = new Vector3(0, .9f, 0);
            var cmat = WorldKit.CrystalMaterial("Crystal of Deep Echoes", crystalColor);
            WorldKit.Mesh("Crystal body", WorldKit.CrystalMesh(.28f, 1.4f), cmat, crystalT, crystalT.position, Quaternion.identity, Vector3.one, false);
            WorldKit.Mesh("Crystal shard", WorldKit.CrystalMesh(.12f, .6f), cmat, crystalT, crystalT.position + new Vector3(.3f, -.3f, .05f), Quaternion.Euler(0, 0, -25), Vector3.one, false);
            WorldKit.Mesh("Crystal shard", WorldKit.CrystalMesh(.1f, .5f), cmat, crystalT, crystalT.position + new Vector3(-.26f, -.35f, -.1f), Quaternion.Euler(10, 0, 30), Vector3.one, false);
            var shrine = shrineGo.gameObject.AddComponent<CrystalShrine>();
            shrine.crystal = crystalT; shrine.color = crystalColor; shrine.startRevealed = true;
            shrine.crystalLight = WorldKit.PointLight("Crystal light", shrineGo, crystalT.position + Vector3.up * .5f, crystalColor, 9, 22, true);
            var col = shrineGo.gameObject.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = 2.5f;
            // A colony of cursed bats guards the island: they must fall before the crystal can be taken.
            CreatureKit.Guardians(play, c, 3, 0, shrine, 5f);

            // Crystal-lit walls and drifting spores.
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2;
                Vector3 p = new Vector3(Mathf.Cos(a) * 24.5f, 0, 236 + Mathf.Sin(a) * 27);
                if (p.z < 212 && Mathf.Abs(p.x) < 6) continue;
                p.y = Mathf.Max(Floor(p.x, p.z), 0) + (float)rng.NextDouble() * 4;
                CrystalCluster(g, glow, p, 1.2f + (float)rng.NextDouble() * 1.6f, rng, i % 2 == 0);
            }
            WorldKit.Fireflies(fx, new Vector3(0, 3, 238), new Vector3(36, 6, 36), new Color(.45f, .8f, 1f), 70);
            WorldKit.Mist(fx, new Vector3(0, WaterLevel + .5f, 238), new Vector3(34, .6f, 34), new Color(.4f, .6f, .75f, .1f), 7, 26);
            var shaft = new GameObject("Crystal shaft").AddComponent<Light>(); shaft.transform.SetParent(g, false);
            shaft.type = LightType.Spot; shaft.transform.position = c + Vector3.up * 17; shaft.transform.rotation = Quaternion.Euler(90, 0, 0);
            shaft.spotAngle = 34; shaft.range = 30; shaft.intensity = 160; shaft.color = new Color(.55f, .8f, 1f); shaft.shadows = LightShadows.Soft;
            return new GrottoResultHolder { ferry = new MonoBehaviour[] { mp }, shrine = shrine };
        }

        sealed class GrottoResultHolder { public MonoBehaviour[] ferry; public CrystalShrine shrine; }
    }
}
