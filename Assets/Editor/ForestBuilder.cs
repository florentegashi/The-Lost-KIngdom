using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace LostKingdom.EditorTools
{
    /// <summary>
    /// Builds Chapter I, the Mystic Forest: a sculpted forest basin enclosed by mountains (natural, invisible
    /// boundaries), a river with a waterfall, ruins, the Old Grove, the Moonwell, the Circle of Stones rune puzzle,
    /// the ancient sealed gate and the sanctuary verse and the Kneeling Hollow where the Crystal of Verdant Light is hidden. The forest is a cursed wood at midnight.
    /// </summary>
    public static class ForestBuilder
    {
        public const string Scene = "MysticForest";
        const float WaterLevel = 0f;
        static readonly Vector2 Spawn = new Vector2(0, -112), Circle = new Vector2(0, 62), Sanctuary = new Vector2(0, 130),
            Grove = new Vector2(-64, 56), Ruins = new Vector2(66, -48), Moonwell = new Vector2(72, 72), GateXZ = new Vector2(0, 100),
            Hollow = new Vector2(92, 30);
        const string Trees = "Assets/Prefabs/BlenderForestTrees/Forest_";

        static float RiverZ(float x) => -12 + 10 * Mathf.Sin(x / 38f) + 4 * Mathf.Sin(x / 17f + 1);
        static float FallsX => -100f;

        static float Ellipse(float x, float z) => Mathf.Sqrt((x / 120f) * (x / 120f) + ((z - 12) / 150f) * ((z - 12) / 150f));
        static float S(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        static float Dist(float x, float z, Vector2 p) => Vector2.Distance(new Vector2(x, z), p);

        static readonly List<Vector2[]> Paths = new List<Vector2[]>
        {
            new[] { Spawn, new Vector2(4, -88), new Vector2(-5, -58), new Vector2(0, -32), new Vector2(0, -16), new Vector2(0, 0), new Vector2(-5, 22), new Vector2(2, 44), Circle, new Vector2(0, 80), new Vector2(0, 96) },
            new[] { new Vector2(4, -88), new Vector2(30, -70), Ruins },
            new[] { Circle, new Vector2(-28, 64), Grove },
            new[] { Grove, new Vector2(-74, 30), new Vector2(-84, 4) },
            new[] { Circle, new Vector2(34, 70), Moonwell },
            new[] { new Vector2(0, 110), new Vector2(0, 122), Sanctuary },
        };

        static float PathDistance(float x, float z)
        {
            float best = float.MaxValue; var p = new Vector2(x, z);
            foreach (var path in Paths)
                for (int i = 0; i + 1 < path.Length; i++)
                {
                    Vector2 a = path[i], b = path[i + 1], ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    float wobble = Mathf.Sin((a + ab * t).magnitude * .15f) * 1.2f;
                    best = Mathf.Min(best, Mathf.Abs((p - (a + ab * t)).magnitude + wobble * .3f));
                }
            return best;
        }

        public static float Height(float x, float z)
        {
            float e = Ellipse(x, z);
            float h = 2.4f + WorldKit.Fbm2(x / 70f + 50, z / 70f + 50, 4) * 7f;
            h += WorldKit.Fbm2(x / 14f, z / 14f, 3) * .8f;
            // Mountains around the basin.
            float m = S(.84f, 1.25f, e);
            float ridged = 1 - Mathf.Abs(WorldKit.Fbm2(x / 55f + 9, z / 55f + 3, 5) * 2 - 1);
            h += m * m * (70 + 50 * WorldKit.Fbm2(x / 90f, z / 90f, 3)) + ridged * 35 * S(1.0f, 1.5f, e);
            // Northern cliff that hides the sanctuary.
            float ridge = S(10, 3, Mathf.Abs(z - 104));
            h = Mathf.Lerp(h, Mathf.Max(h, 24 + WorldKit.Fbm2(x / 20f, 7, 3) * 8), ridge);
            // Sanctuary bowl and the gate passage.
            float ds = Dist(x, z, Sanctuary);
            h = Mathf.Lerp(h, 3.2f + WorldKit.Fbm2(x / 9f, z / 9f, 2) * .6f, S(27, 17, ds));
            float passage = S(7.5f, 4.6f, Mathf.Abs(x)) * S(92, 96, z) * S(118, 112, z);
            h = Mathf.Lerp(h, 3.2f, passage);
            // Flattened places.
            h = Mathf.Lerp(h, 3.0f, S(18, 9, Dist(x, z, Spawn)));
            h = Mathf.Lerp(h, 3.4f, S(17, 11, Dist(x, z, Circle)));
            h = Mathf.Lerp(h, 3.2f, S(20, 10, Dist(x, z, Ruins)) * .8f);
            h = Mathf.Lerp(h, 3.6f, S(22, 8, Dist(x, z, GateXZ - new Vector2(0, 8))));
            // The Kneeling Hollow: a sunken glade in the eastern deadwood.
            h = Mathf.Lerp(h, 2.2f + WorldKit.Fbm2(x / 6f, z / 6f, 2) * .5f, S(15, 8, Dist(x, z, Hollow)));
            // Gentle trail beds.
            h -= S(3.5f, .5f, PathDistance(x, z)) * .25f;
            // River, from the falls in the west to the gorge in the east.
            float dr = Mathf.Abs(z - RiverZ(x));
            float riverMask = S(FallsX - 4, FallsX + 2, x) * S(118, 108, x);
            float bed = WaterLevel - .55f - S(4, 0, dr) * .3f;
            h = Mathf.Lerp(h, Mathf.Min(h, bed), S(8f, 3.8f, dr) * riverMask);
            // Plunge pool under the falls and the Moonwell.
            h = Mathf.Lerp(h, Mathf.Min(h, WaterLevel - .7f), S(10, 6, Dist(x, z, new Vector2(FallsX + 6, RiverZ(FallsX + 6)))));
            h = Mathf.Lerp(h, Mathf.Min(h, WaterLevel - .8f), S(10, 6, Dist(x, z, Moonwell)));
            return h;
        }

        [MenuItem("The Lost Kingdom/Build/Mystic Forest")]
        public static void Build()
        {
            WorldKit.EnsureFolders();
            WorldKit.NewScene();
            var rng = new Random(1207);

            // ---------------- materials ----------------
            var mossyStone = WorldKit.Surface("mossy_stone_wall", 2.5f);
            var slates = WorldKit.Surface("castle_wall_slates", 2.5f, new Color(.85f, .88f, .82f));
            var blocks = WorldKit.Surface("rock_face_03", 3f, new Color(.8f, .8f, .76f), "Dressed stone");
            var mossDressed = WorldKit.Surface("mossy_rock", 2.5f, null, "Mossy dressed stone");
            var darkRock = WorldKit.Surface("dark_rock", 3f);
            var rock = WorldKit.Surface("mossy_rock", 3f);
            var cliff = WorldKit.Surface("cliff_side", 6f);
            var wood = WorldKit.Surface("medieval_wood", 2f, new Color(.75f, .7f, .62f));
            var bark = WorldKit.Surface("pine_bark", 1.5f);
            var iron = WorldKit.Plain("Forged iron", new Color(.16f, .15f, .14f), .45f, .85f);
            var water = WorldKit.Water("Forest water", new Color(.03f, .05f, .06f, .9f));
            var falls = WorldKit.Water("Waterfall sheet", new Color(.3f, .36f, .4f, .45f), .8f);
            var deadBark = WorldKit.Surface("pine_bark", 1.5f, new Color(.42f, .4f, .38f), "Dead bark");
            WorldKit.ParticlePrefix = "Night forest ";

            // ---------------- terrain ----------------
            var layers = new[]
            {
                WorldKit.TerrainLayerFor("forrest_ground_01", 4), WorldKit.TerrainLayerFor("leaves_forest_ground", 3.5f), WorldKit.TerrainLayerFor("grass_path_2", 3),
                WorldKit.TerrainLayerFor("mossy_rock", 5), WorldKit.TerrainLayerFor("rock_face_03", 9), WorldKit.TerrainLayerFor("rocky_terrain_02", 3),
            };
            var terrain = WorldKit.CreateTerrain(new WorldKit.TerrainSpec
            {
                name = "Mystic Forest terrain", size = new Vector3(700, 180, 700), position = new Vector3(-350, -20, -340), resolution = 1025, alphaResolution = 1024,
                height = Height, layers = layers,
                splat = (x, z, h, slope) =>
                {
                    float n = WorldKit.Fbm2(x / 18f, z / 18f, 3);
                    float path = S(2.6f, 1.1f, PathDistance(x, z)) * (Ellipse(x, z) < .9f ? 1 : 0);
                    float cliffW = S(24, 36, slope);
                    float mossW = S(14, 24, slope) * (1 - cliffW);
                    float gravel = S(WaterLevel + .5f, WaterLevel - .2f, h);
                    float high = S(45, 80, h);
                    float rest = Mathf.Max(0, 1 - cliffW - mossW - gravel - path);
                    return new[] { rest * n * (1 - high), rest * (1 - n) * (1 - high) * .9f, path, mossW + high * rest * .5f, cliffW + high * rest * .5f, gravel };
                }
            });
            terrain.gameObject.isStatic = true;
            var root = terrain.transform.parent;

            var world = WorldKit.Group("World");
            var gameplay = WorldKit.Group("Gameplay");
            var mapGroup = WorldKit.Group("Map");
            var fx = WorldKit.Group("Atmosphere");

            // ---------------- water ----------------
            var plane = WorldKit.Mesh("River and pools", PlaneMesh(), water, world, new Vector3(0, WaterLevel, -10), Quaternion.identity, new Vector3(240, 1, 280), false);
            plane.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            BuildWaterfall(world, falls, darkRock, fx);
            var waterKill = WorldKit.Marker<BoxCollider>("Gorge (east)", gameplay, new Vector3(120, -3, RiverZ(120)));
            waterKill.size = new Vector3(14, 4, 20); waterKill.isTrigger = true; waterKill.gameObject.AddComponent<Hazard>().fatal = true;

            // ---------------- vegetation ----------------
            PlantTrees(terrain, rng);
            PlantGrass(terrain);
            ScatterRocks(world, rock, rng);
            FallenLogs(world, deadBark, rng);
            PlantDeadTrees(world, deadBark, rng);
            ScatterBranches(world, deadBark, rng);
            PlantBrambles(world, deadBark, rng);

            // ---------------- landmarks ----------------
            BuildRuins(world, slates, mossDressed, blocks, rng);
            BuildBridge(world, blocks, mossyStone);
            BuildGrove(world, bark, rock);
            BuildMoonwell(world, mossDressed, fx);
            var gate = BuildGate(world, mossDressed, blocks, wood, iron, bark, mossyStone, fx);
            BuildHollow(world, gameplay, rock, deadBark, blocks, fx, rng);
            var shrine = BuildSanctuary(world, gameplay, mossDressed, blocks, fx);
            var puzzle = BuildStoneCircle(gameplay, world, rock, gate, shrine);
            BuildClues(gameplay, rock, mossDressed);
            BuildCamp(gameplay, world, rock, bark, fx);
            PoisonMushrooms(gameplay, fx, rng);

            // ---------------- creatures ----------------
            // Bats and black crows guard the hidden crystal; a few more roost at the Old Grove and the ruins.
            CreatureKit.Guardians(gameplay, G(Sanctuary.x, Sanctuary.y, 0), 2, 2, shrine, 7f);
            var roaming = WorldKit.Group("Creatures (roaming)", gameplay);
            CreatureKit.Flock(roaming, G(Grove.x + 6, Grove.y - 4, 0), 2, 0, 7f);
            CreatureKit.Flock(roaming, G(Ruins.x - 4, Ruins.y + 6, 0), 0, 2, 9f);

            // ---------------- boundaries ----------------
            var boundary = WorldKit.Group("Boundary (invisible)");
            for (int i = 0; i < 72; i++)
            {
                float a0 = i / 72f * Mathf.PI * 2, a1 = (i + 1) / 72f * Mathf.PI * 2;
                Vector3 p0 = EllipsePoint(a0, 1.0f), p1 = EllipsePoint(a1, 1.0f);
                var b = WorldKit.Marker<BoxCollider>("Edge " + i, boundary, (p0 + p1) * .5f + Vector3.up * 40);
                b.transform.rotation = Quaternion.LookRotation(p1 - p0);
                b.size = new Vector3(2, 160, (p1 - p0).magnitude + 1);
                // Ignore Raycast layer: still blocks the adventurer, but the camera never bumps into the invisible edge.
                b.gameObject.layer = 2;
            }

            // ---------------- checkpoints along the way ----------------
            Rest(gameplay, world, rock, "Silverbrook crossing", new Vector3(3.5f, 0, 6), 160);
            Rest(gameplay, world, rock, "Circle of Stones", new Vector3(-12, 0, 50), 140);
            Rest(gameplay, world, rock, "Mossy Ruins", new Vector3(58, 0, -38), 220);
            Rest(gameplay, world, rock, "Old Grove", new Vector3(-52, 0, 46), 120);

            // ---------------- map ----------------
            var regionSpawn = WorldKit.Region(mapGroup, "clearing", "Wanderer's Clearing", G(0, -100, 30), new Vector3(70, 80, 50), true);
            var regionRiver = WorldKit.Region(mapGroup, "silverbrook", "Silverbrook", G(15, -10, 30), new Vector3(150, 80, 34));
            var regionFalls = WorldKit.Region(mapGroup, "falls", "Veil Falls", G(-84, -10, 30), new Vector3(44, 80, 46));
            var regionGrove = WorldKit.Region(mapGroup, "grove", "The Old Grove", G(-62, 54, 30), new Vector3(50, 80, 46));
            var regionRuins = WorldKit.Region(mapGroup, "ruins", "Mossy Ruins", G(64, -50, 30), new Vector3(52, 80, 44));
            var regionWell = WorldKit.Region(mapGroup, "moonwell", "The Moonwell", G(70, 70, 30), new Vector3(44, 80, 42));
            var regionCircle = WorldKit.Region(mapGroup, "circle", "Circle of Stones", G(0, 62, 30), new Vector3(40, 80, 34));
            var regionGate = WorldKit.Region(mapGroup, "gate", "The Sealed Gate", G(0, 90, 30), new Vector3(40, 80, 18));
            var regionSanct = WorldKit.Region(mapGroup, "sanctuary", "Verdant Sanctuary", G(0, 130, 30), new Vector3(46, 80, 42));
            var regionHollow = WorldKit.Region(mapGroup, "hollow", "The Kneeling Hollow", G(Hollow.x, Hollow.y, 30), new Vector3(30, 80, 30));

            WorldKit.MapMark(mapGroup, MapMarkerKind.Gate, "Sealed gate", G(0, 98, 0));
            WorldKit.MapMark(mapGroup, MapMarkerKind.Landmark, "Standing stones", G(0, 62, 0), 0, regionCircle);
            WorldKit.MapMark(mapGroup, MapMarkerKind.Landmark, "Old bridge", G(0, -9, 0), 0, regionRiver);
            WorldKit.MapMark(mapGroup, MapMarkerKind.Landmark, "Waterfall", G(FallsX + 4, RiverZ(FallsX + 4), 0), 0, regionFalls);
            WorldKit.MapMark(mapGroup, MapMarkerKind.Objective, "old carvings?", G(-70, 52, 0), 26, null, "clue/grove");
            WorldKit.MapMark(mapGroup, MapMarkerKind.Objective, "old carvings?", G(-82, -6, 0), 24, null, "clue/falls");
            WorldKit.MapMark(mapGroup, MapMarkerKind.Objective, "old carvings?", G(64, -44, 0), 26, null, "clue/ruins");
            WorldKit.MapMark(mapGroup, MapMarkerKind.Objective, "old carvings?", G(70, 74, 0), 22, null, "clue/moonwell");
            WorldKit.MapMark(mapGroup, MapMarkerKind.Crystal, "Crystal of Verdant Light", G(Sanctuary.x, Sanctuary.y, 0));

            var levelMap = WorldKit.Marker<LevelMap>("Level map", mapGroup, Vector3.zero);
            levelMap.worldMin = new Vector2(-125, -135); levelMap.worldMax = new Vector2(125, 160); levelMap.mapTitle = "The Mystic Forest";

            // ---------------- light & atmosphere ----------------
            // Midnight: a pale moon behind the clouds, thick ground fog and almost no colour.
            var sun = WorldKit.Sun(new Vector3(52, -40, 0), Night.Moon, Night.MoonIntensity);
            sun.name = "Moon"; sun.shadowStrength = .55f;
            var sky = WorldKit.Sky("Forest night sky", new Color(.32f, .38f, .5f), new Color(.14f, .15f, .17f), .55f, .8f, 0f);
            // No sun or moon disc in the sky: an overcast evening.
            sky.SetFloat("_SunDisk", 0); sky.DisableKeyword("_SUNDISK_SIMPLE"); sky.DisableKeyword("_SUNDISK_HIGH_QUALITY"); sky.EnableKeyword("_SUNDISK_NONE");
            WorldKit.Atmosphere(sky, Night.Fog, Night.FogDensity, new Color(.5f, .56f, .66f), new Color(.36f, .4f, .46f), new Color(.15f, .15f, .16f));
            RenderSettings.reflectionIntensity = .25f;
            WorldKit.GlobalVolume("Post processing", WorldKit.Profile("Forest grade", new WorldKit.Grade { exposure = .75f, contrast = 12, saturation = -14, bloom = .5f, bloomThreshold = 1f, vignette = .24f, temperature = -8, tint = 4, shadows = new Color(.9f, .97f, 1.08f), highlights = new Color(.96f, 1f, 1.04f) }));
            WorldKit.Mist(fx, new Vector3(0, 1.0f, -10), new Vector3(220, 1.2f, 40), new Color(.45f, .52f, .58f, .14f), 10, 60);
            WorldKit.Mist(fx, new Vector3(0, 1.6f, 40), new Vector3(230, 2.5f, 260), new Color(.42f, .5f, .56f, .09f), 14, 90);
            WorldKit.Mist(fx, new Vector3(0, 5f, 20), new Vector3(240, 6, 280), new Color(.4f, .46f, .52f, .05f), 18, 50);
            WorldKit.FallingLeaves(fx, new Vector3(0, 14, 0), new Vector3(200, 6, 240), new Color(.2f, .17f, .12f, .9f), 30);
            WorldKit.DustMotes(fx, new Vector3(0, 3, 0), new Vector3(200, 5, 240), new Color(.7f, .8f, .9f, .25f), 90);

            // ---------------- player & game ----------------
            var spawn = WorldKit.Group("Spawn point", gameplay);
            spawn.position = G(0, -106, 0); spawn.rotation = Quaternion.Euler(0, 0, 0);
            var gm = WorldKit.PlayerRig(spawn, Music.Forest, Ambience.Night, "Seek the Crystal of Verdant Light, lost somewhere in this cursed wood.");
            gm.transform.SetParent(gameplay, true);
            // The camera turns only when the player moves the mouse (or right stick): no automatic drift.
            gm.cameraRig.autoFollow = false;
            // A faint cold glow around the adventurer keeps the path underfoot readable in the dark.
            var glow = WorldKit.PointLight("Adventurer's glow", gm.player.transform, gm.player.transform.position + new Vector3(0, 2.6f, -.4f), new Color(.62f, .72f, .9f), 1.2f, 10);
            glow.gameObject.layer = 2;

            var gateTrigger = WorldKit.Marker<BoxCollider>("First sight of the gate", gameplay, G(0, 86, 2));
            gateTrigger.size = new Vector3(30, 8, 10);
            var ot = gateTrigger.gameObject.AddComponent<ObjectiveTrigger>(); ot.objective = "@clues"; ot.notice = "The gate is sealed by old magic"; ot.skipIfFlag = "runes";
            var circleTrigger = WorldKit.Marker<BoxCollider>("Standing stones", gameplay, G(0, 62, 2));
            circleTrigger.size = new Vector3(26, 8, 26);
            var ot2 = circleTrigger.gameObject.AddComponent<ObjectiveTrigger>(); ot2.objective = "@clues"; ot2.skipIfFlag = "runes";

            // ---------------- map illustration ----------------
            // The parchment map is drawn from a daylight render, then the night returns.
            sun.intensity = 2.3f; sun.color = Color.white;
            var amb = (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor);
            RenderSettings.ambientSkyColor = new Color(.62f, .66f, .66f); RenderSettings.ambientEquatorColor = new Color(.5f, .5f, .42f); RenderSettings.ambientGroundColor = new Color(.2f, .18f, .14f);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l != sun) l.enabled = false;
            levelMap.illustration = WorldKit.BakeMap(Scene, levelMap.worldMin, levelMap.worldMax, terrain, WaterLevel);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = true;
            foreach (var s in Object.FindObjectsByType<CrystalShrine>(FindObjectsSortMode.None)) if (s.crystalLight) s.crystalLight.enabled = true;
            sun.intensity = Night.MoonIntensity; sun.color = Night.Moon;
            (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = amb;
            WorldKit.ParticlePrefix = "";

            WorldKit.SaveScene(Scene);
            Debug.Log("LKTEST forest built");
        }

        // =====================================================================
        static class Night
        {
            public static readonly Color Moon = new Color(.72f, .78f, .9f), Fog = new Color(.3f, .34f, .4f);
            public const float MoonIntensity = 1.5f, FogDensity = .0055f;
        }

        static Vector3 G(float x, float z, float up) => new Vector3(x, Height(x, z) + up, z);

        static Vector3 EllipsePoint(float a, float e) => new Vector3(Mathf.Cos(a) * 120 * e, 0, 12 + Mathf.Sin(a) * 150 * e) + Vector3.up * Height(Mathf.Cos(a) * 120 * e, 12 + Mathf.Sin(a) * 150 * e);

        static Mesh planeMesh;
        static Mesh PlaneMesh()
        {
            if (planeMesh) return planeMesh;
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            planeMesh = go.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(go);
            return planeMesh;
        }

        static bool Clear(float x, float z, float margin = 0)
        {
            if (PathDistance(x, z) < 3.2f + margin) return false;
            if (Mathf.Abs(z - RiverZ(x)) < 6.5f && x > FallsX - 6 && x < 118) return false;
            if (Dist(x, z, Spawn) < 17 + margin || Dist(x, z, Circle) < 19 + margin || Dist(x, z, Moonwell) < 13 + margin || Dist(x, z, Ruins) < 15 + margin) return false;
            if (Dist(x, z, Sanctuary) < 15 + margin || Dist(x, z, Hollow) < 10 + margin) return false;
            if (Mathf.Abs(x) < 26 && z > 84 && z < 108) return false;
            return true;
        }

        // ---------------- trees ----------------
        static float PrefabHeight(GameObject prefab)
        {
            var b = new Bounds(); bool any = false;
            foreach (var r in prefab.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            return any ? Mathf.Max(1, b.size.y) : 10;
        }

        static void PlantTrees(Terrain terrain, Random rng)
        {
            // No red maples, white birches or berried rowans: only dark, old species.
            string[] broad = { "AncientOak_A", "AncientOak_B", "ForestElm_A", "TallBeech_A", "AncientOak_A", "ForestElm_A", "YoungAspen_A", "AncientOak_B" };
            string[] conifer = { "NorwaySpruce_A", "NorwaySpruce_B", "ScotsPine_A", "ScotsPine_B" };
            var all = broad.Concat(conifer).ToArray();
            TuneTreeAssets(all.Distinct().ToArray());
            nightVariants.Clear();
            var protos = new List<TreePrototype>(); var heights = new Dictionary<int, float>();
            float[] target = { 18, 17, 19, 22, 15, 17, 12, 13, 25, 23, 21, 20 };
            for (int i = 0; i < all.Length; i++)
            {
                var prefab = NightVariant(all[i]);
                if (!prefab) { Debug.LogWarning("LKTEST missing tree " + all[i]); continue; }
                heights[protos.Count] = target[i] / PrefabHeight(prefab);
                protos.Add(new TreePrototype { prefab = prefab, bendFactor = .2f });
            }
            var data = terrain.terrainData;
            data.treePrototypes = protos.ToArray();
            var instances = new List<TreeInstance>();
            const float cell = 6.5f;
            for (float x = -340; x < 340; x += cell)
                for (float z = -330; z < 350; z += cell)
                {
                    float px = x + (float)rng.NextDouble() * cell, pz = z + (float)rng.NextDouble() * cell;
                    float e = Ellipse(px, pz);
                    if (e > 1.75f) continue;
                    float density = e < .78f ? .32f : e < 1.02f ? .85f : .55f;
                    density *= .6f + WorldKit.Fbm2(px / 40f, pz / 40f, 2) * .8f;
                    if (rng.NextDouble() > density) continue;
                    if (e < 1.02f && !Clear(px, pz)) continue;
                    float h = Height(px, pz);
                    if (h < WaterLevel + .4f) continue;
                    var u = (px - terrain.transform.position.x) / data.size.x; var v = (pz - terrain.transform.position.z) / data.size.z;
                    if (u < 0 || u > 1 || v < 0 || v > 1) continue;
                    if (data.GetSteepness(u, v) > 38) continue;
                    bool high = e > .95f || h > 30;
                    int idx;
                    if (high) idx = rng.NextDouble() < .55f ? 8 + rng.Next(4) : rng.Next(6);
                    else idx = rng.NextDouble() < .1f ? 8 + rng.Next(4) : rng.Next(8);
                    if (idx >= protos.Count) idx = rng.Next(protos.Count);
                    float scale = heights[idx] * (.8f + (float)rng.NextDouble() * .45f);
                    instances.Add(new TreeInstance
                    {
                        position = new Vector3(u, (h - terrain.transform.position.y) / data.size.y, v), prototypeIndex = idx,
                        widthScale = scale, heightScale = scale, rotation = (float)rng.NextDouble() * Mathf.PI * 2,
                        color = Color.Lerp(Color.white, new Color(.8f, .82f, .8f), (float)rng.NextDouble()), lightmapColor = Color.white
                    });
                }
            // Undergrowth: young spruces and aspen saplings between the big trees.
            int firstSapling = protos.Count;
            foreach (var (sp, h) in new[] { ("NorwaySpruce_B", 3.2f), ("YoungAspen_A", 4f) })
            {
                var prefab = NightVariant(sp); if (!prefab) continue;
                heights[protos.Count] = h / PrefabHeight(prefab);
                protos.Add(new TreePrototype { prefab = prefab, bendFactor = .3f });
            }
            data.treePrototypes = protos.ToArray();
            for (int i = 0; i < 2600; i++)
            {
                float px = -125 + (float)rng.NextDouble() * 250, pz = -140 + (float)rng.NextDouble() * 300;
                float e = Ellipse(px, pz); if (e > 1.0f || !Clear(px, pz, .5f)) continue;
                if (WorldKit.Fbm2(px / 25f + 3, pz / 25f, 2) < .45f) continue;
                float h = Height(px, pz); if (h < WaterLevel + .4f) continue;
                int idx = firstSapling + rng.Next(protos.Count - firstSapling);
                if (idx >= protos.Count) continue;
                float scale = heights[idx] * (.6f + (float)rng.NextDouble() * .6f);
                instances.Add(new TreeInstance
                {
                    position = new Vector3((px - terrain.transform.position.x) / data.size.x, (h - terrain.transform.position.y) / data.size.y, (pz - terrain.transform.position.z) / data.size.z), prototypeIndex = idx,
                    widthScale = scale, heightScale = scale, rotation = (float)rng.NextDouble() * Mathf.PI * 2, color = Color.white, lightmapColor = Color.white
                });
            }
            data.SetTreeInstances(instances.ToArray(), true);
            Debug.Log("LKTEST trees planted " + instances.Count);
        }

/// <summary>
        /// The project's Blender trees switched to their sparse LOD1 very early and had glossy foliage that mirrored
        /// the blue sky. Keep full detail longer and give leaves and bark a matte, natural response.
        /// </summary>
        static void TuneTreeAssets(string[] species)
        {
            foreach (var sp in species)
            {
                var prefab = WorldKit.Load<GameObject>(Trees + sp + ".prefab"); if (!prefab) continue;
                var lod = prefab.GetComponent<LODGroup>();
                if (lod)
                {
                    var lods = lod.GetLODs();
                    if (lods.Length >= 2) { lods[0].screenRelativeTransitionHeight = .09f; lods[1].screenRelativeTransitionHeight = .012f; lod.SetLODs(lods); EditorUtility.SetDirty(prefab); }
                }
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                    {
                        if (!m) continue;
                        bool leaf = m.name.Contains("Foliage");
                        m.SetFloat("_Smoothness", leaf ? .06f : .12f);
                        m.SetFloat("_SpecularHighlights", leaf ? 0 : 1); if (leaf) m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                        m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                        if (leaf) { var c = m.GetColor("_BaseColor"); m.SetColor("_BaseColor", new Color(Mathf.Max(c.r, .95f), Mathf.Max(c.g, 1f), c.b * .8f, 1)); }
                        EditorUtility.SetDirty(m);
                    }
                PrefabUtility.SavePrefabAsset(prefab);
            }
            AssetDatabase.SaveAssets();
        }

        static void PlantGrass(Terrain terrain)
        {
            var data = terrain.terrainData;
            data.detailPrototypes = new[]
            {
                WorldKit.GrassDetail("Night meadow", WorldKit.GrassTexture("Grass_night", new Color(.06f, .08f, .05f), new Color(.2f, .23f, .14f), 1), .35f, .7f, .5f, .9f, new Color(.55f, .6f, .52f), new Color(.5f, .47f, .4f)),
                WorldKit.GrassDetail("Night tall", WorldKit.GrassTexture("Grass_night_tall", new Color(.08f, .09f, .05f), new Color(.28f, .27f, .17f), 2), .7f, 1.3f, .6f, 1.1f, new Color(.5f, .52f, .45f), new Color(.52f, .46f, .36f)),
                WorldKit.GrassDetail("Withered", WorldKit.GrassTexture("Grass_withered", new Color(.1f, .08f, .05f), new Color(.3f, .25f, .16f), 3), .4f, .9f, .5f, .9f, new Color(.55f, .5f, .45f), new Color(.45f, .4f, .33f)),
                WorldKit.GrassDetail("Fern", FernTexture(), .6f, 1.1f, .9f, 1.5f, new Color(.6f, .66f, .58f), new Color(.5f, .52f, .42f)),
            };
            data.SetDetailResolution(1024, 32);
            int res = data.detailResolution;
            var maps = new int[4][,]; for (int i = 0; i < 4; i++) maps[i] = new int[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = terrain.transform.position.x + (x + .5f) / res * data.size.x, wz = terrain.transform.position.z + (z + .5f) / res * data.size.z;
                    float e = Ellipse(wx, wz); if (e > 1.15f) continue;
                    float h = Height(wx, wz); if (h < WaterLevel + .25f) continue;
                    float steep = data.GetSteepness((x + .5f) / res, (z + .5f) / res); if (steep > 28) continue;
                    float path = PathDistance(wx, wz); if (path < 1.6f) continue;
                    float n = WorldKit.Fbm2(wx / 12f, wz / 12f, 3);
                    float open = Mathf.Clamp01(1.4f - e);
                    float edge = S(1.6f, 4f, path);
                    maps[0][z, x] = Mathf.RoundToInt(n * 10 * open * edge);
                    maps[1][z, x] = n > .55f ? Mathf.RoundToInt((n - .5f) * 14 * open) : 0;
                    maps[2][z, x] = n < .42f && e < .95f ? Mathf.RoundToInt((.42f - n) * 18) : 0;
                    float fern = WorldKit.Fbm2(wx / 9f + 40, wz / 9f, 2);
                    maps[3][z, x] = fern > .58f && path > 2.5f && e < 1.05f ? Mathf.RoundToInt((fern - .58f) * 14) : 0;
                }
            for (int i = 0; i < 4; i++) data.SetDetailLayer(0, 0, i, maps[i]);
        }

/// <summary>Forest-only copy of a tree prefab with dark, cold, desaturated foliage and bark. The shared tree assets stay untouched.</summary>
        static readonly Dictionary<string, GameObject> nightVariants = new Dictionary<string, GameObject>();

        static GameObject NightVariant(string species)
        {
            // Build each variant once per run: re-creating it would break prototypes that already point at it.
            if (nightVariants.TryGetValue(species, out var made0) && made0) return made0;
            string src = Trees + species + ".prefab", dst = WorldKit.Gen + "Prefabs/NightTree_" + species + ".prefab";
            if (!WorldKit.Load<GameObject>(src)) return null;
            AssetDatabase.DeleteAsset(dst);
            AssetDatabase.CopyAsset(src, dst);
            var root = PrefabUtility.LoadPrefabContents(dst);
            var made = new Dictionary<Material, Material>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i]; if (!m) continue;
                    if (!made.TryGetValue(m, out var night))
                    {
                        string path = WorldKit.Gen + "Materials/Night_" + m.name + ".mat";
                        AssetDatabase.DeleteAsset(path);
                        night = new Material(m) { name = "Night_" + m.name };
                        bool leaf = m.name.Contains("Foliage");
                        var c = m.GetColor("_BaseColor"); float grey = c.grayscale;
                        c = Color.Lerp(c, new Color(grey, grey, grey), leaf ? .55f : .4f);
                        night.SetColor("_BaseColor", leaf ? new Color(c.r * .7f, c.g * .78f, c.b * .76f, 1) : new Color(c.r * .8f, c.g * .8f, c.b * .82f, 1));
                        night.SetFloat("_Smoothness", leaf ? .04f : .08f);
                        AssetDatabase.CreateAsset(night, path);
                        made[m] = night;
                    }
                    mats[i] = night;
                }
                r.sharedMaterials = mats;
            }
            // A trunk collider as wide as the real trunk (with its root flare), so the adventurer cannot walk into the bark.
            var capsule = root.GetComponent<CapsuleCollider>();
            if (capsule)
            {
                float r = 0;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.name.Contains("Bark") && mf.name.Contains("LOD0") && mf.sharedMesh)
                        r = Mathf.Max(r, TrunkRadius(mf.sharedMesh, root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix));
                if (r > 0) capsule.radius = Mathf.Max(capsule.radius, r);
                Debug.Log($"LKTEST trunk collider {species}: {capsule.radius:0.00} m");
            }
            PrefabUtility.SaveAsPrefabAsset(root, dst);
            PrefabUtility.UnloadPrefabContents(root);
            return nightVariants[species] = WorldKit.Load<GameObject>(dst);
        }

/// <summary>How far the trunk reaches out near the ground (90th percentile of the bark below 1.8 m, so stray roots do not count).</summary>
        static float TrunkRadius(Mesh mesh, Matrix4x4 toRoot)
        {
            var d = new List<float>();
            foreach (var v in mesh.vertices)
            {
                var p = toRoot.MultiplyPoint3x4(v);
                if (p.y > .1f && p.y < 1.2f) d.Add(new Vector2(p.x, p.z).magnitude);
            }
            if (d.Count < 8) return 0;
            d.Sort(); return Mathf.Min(d[(int)(d.Count * .75f)], 1.6f); // low branches on conifers must not become a wall
        }

        // ---------------- dead and twisted trees ----------------
        static Mesh DeadTreeMesh(int seed, out float height)
        {
            var r = new Random(seed * 7919 + 13);
            float F() => (float)r.NextDouble();
            height = 7 + F() * 7;
            float lean = .6f + F() * 1.6f, twistA = 1 + F() * 2, twistB = 1 + F() * 2, phase = F() * 6.28f;
            var trunk = new Vector3[6];
            for (int k = 0; k < 6; k++)
            {
                float t = k / 5f;
                trunk[k] = new Vector3(Mathf.Sin(t * twistA + phase) * lean * t, height * t, Mathf.Cos(t * twistB + phase) * lean * t * .8f);
            }
            Vector3 OnTrunk(float t) { float f = t * 5; int i = Mathf.Min(4, Mathf.FloorToInt(f)); return Vector3.Lerp(trunk[i], trunk[i + 1], f - i); }
            var parts = new List<Mesh>();
            string key = "DeadTree" + seed + "_";
            parts.Add(WorldKit.Tube(key + "trunk", trunk, .42f + F() * .2f, .07f, 10, 5));
            // Gnarled roots gripping the ground.
            int roots = 4 + r.Next(3);
            for (int i = 0; i < roots; i++)
            {
                float a = (i + F() * .5f) / roots * Mathf.PI * 2; Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                parts.Add(WorldKit.Tube(key + "root" + i, new[] { new Vector3(0, .7f, 0) + d * .1f, d * .9f + Vector3.up * .25f, d * (1.7f + F()) + Vector3.down * .35f }, .28f, .05f, 7, 4));
            }
            // Crooked, leafless branches reaching up and out, some drooping like clawed hands.
            int branches = 5 + r.Next(4);
            for (int i = 0; i < branches; i++)
            {
                float t = .35f + F() * .55f; Vector3 p0 = OnTrunk(t);
                float a = F() * Mathf.PI * 2; Vector3 d = new Vector3(Mathf.Cos(a), .35f + F() * .7f, Mathf.Sin(a)).normalized;
                float len = (2.2f + F() * 3.2f) * (1.2f - t * .5f);
                Vector3 kink = new Vector3(F() - .5f, F() - .7f, F() - .5f) * len * .45f;
                var path = new[] { p0, p0 + d * len * .45f + kink * .5f, p0 + d * len + kink, p0 + d * len * 1.25f + kink + Vector3.down * F() * .8f };
                parts.Add(WorldKit.Tube(key + "branch" + i, path, .17f * (1.2f - t * .6f), .02f, 6, 4));
                int twigs = 1 + r.Next(2);
                for (int k = 0; k < twigs; k++)
                {
                    Vector3 q0 = Vector3.Lerp(path[1], path[2], F());
                    Vector3 td = (d + new Vector3(F() - .5f, F() * .6f, F() - .5f) * 1.6f).normalized;
                    parts.Add(WorldKit.Tube(key + "twig" + i + "_" + k, new[] { q0, q0 + td * .8f, q0 + td * 1.6f + Vector3.down * .2f }, .06f, .01f, 5, 3));
                }
            }
            var combine = parts.Select(m => new CombineInstance { mesh = m, transform = Matrix4x4.identity }).ToArray();
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(combine, true, true);
            mesh.RecalculateNormals();
            foreach (var m in parts) AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(m));
            return WorldKit.SaveMesh(mesh, "DeadTree" + seed);
        }

        static void DeadTree(Transform parent, Mesh mesh, float height, Material bark, Vector3 at, float yaw, float scale)
        {
            var go = WorldKit.Mesh("Dead tree", mesh, bark, parent, at + Vector3.down * .25f, Quaternion.Euler(0, yaw, 0), Vector3.one * scale, false);
            var col = go.AddComponent<CapsuleCollider>(); col.radius = Mathf.Max(.45f, TrunkRadius(mesh, Matrix4x4.identity)); col.height = height * .6f; col.center = new Vector3(0, height * .3f, 0);
            go.isStatic = true;
        }

        static readonly List<(Mesh mesh, float height)> deadTrees = new List<(Mesh, float)>();

        static void PlantDeadTrees(Transform world, Material bark, Random rng)
        {
            deadTrees.Clear();
            for (int i = 0; i < 12; i++) { var m = DeadTreeMesh(i, out float h); deadTrees.Add((m, h)); }
            var g = WorldKit.Group("Dead and twisted trees", world);
            int planted = 0;
            for (int i = 0; i < 900 && planted < 340; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, e = Mathf.Sqrt((float)rng.NextDouble()) * 1.25f;
                float x = Mathf.Cos(a) * 120 * e, z = 12 + Mathf.Sin(a) * 150 * e;
                if (e < 1.02f && !Clear(x, z, 1.5f)) continue;
                float h = Height(x, z); if (h < WaterLevel + .4f || h > 40) continue;
                // Thicker towards the cursed east and along the outer woods.
                float bias = .35f + S(20, 110, x) * .4f + S(.7f, 1f, e) * .3f;
                if (rng.NextDouble() > bias) continue;
                var t = deadTrees[rng.Next(deadTrees.Count)];
                DeadTree(g, t.mesh, t.height, bark, new Vector3(x, h, z), (float)rng.NextDouble() * 360, .8f + (float)rng.NextDouble() * .5f);
                planted++;
            }
            Debug.Log("LKTEST dead trees " + planted);
        }

        static void ScatterBranches(Transform world, Material bark, Random rng)
        {
            var g = WorldKit.Group("Dead branches", world);
            var sticks = new List<Mesh>();
            for (int i = 0; i < 8; i++)
            {
                float len = 1.2f + i * .35f;
                sticks.Add(WorldKit.Tube("Stick" + i, new[] { Vector3.zero, new Vector3(len * .4f, .08f, (i % 3 - 1) * .2f), new Vector3(len, 0, (i % 2) * .3f) }, .07f + i * .008f, .015f, 6, 3));
            }
            for (int i = 0; i < 520; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, e = Mathf.Sqrt((float)rng.NextDouble()) * 1.02f;
                float x = Mathf.Cos(a) * 120 * e, z = 12 + Mathf.Sin(a) * 150 * e;
                if (PathDistance(x, z) < 1.4f || Mathf.Abs(z - RiverZ(x)) < 6) continue;
                float h = Height(x, z); if (h < WaterLevel + .3f) continue;
                WorldKit.Mesh("Dead branch", sticks[rng.Next(sticks.Count)], bark, g, new Vector3(x, h + .05f, z), Quaternion.Euler((float)rng.NextDouble() * 8, (float)rng.NextDouble() * 360, (float)rng.NextDouble() * 8), Vector3.one, false);
            }
        }

/// <summary>A fern frond drawn on a transparent card: a curved stem with tapering leaflets.</summary>
        static Texture2D FernTexture()
        {
            const int n = 256; var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var px = new Color[n * n];
            Color dark = new Color(.08f, .12f, .06f), light = new Color(.22f, .3f, .14f);
            void Dot(float cx, float cy, float rx, float ry, float ang, Color c)
            {
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                int r = Mathf.CeilToInt(Mathf.Max(rx, ry)) + 1;
                for (int y = (int)cy - r; y <= cy + r; y++)
                    for (int x = (int)cx - r; x <= cx + r; x++)
                    {
                        if (x < 0 || y < 0 || x >= n || y >= n) continue;
                        float dx = x - cx, dy = y - cy, u = (dx * ca + dy * sa) / rx, v = (-dx * sa + dy * ca) / ry;
                        if (u * u + v * v <= 1) px[y * n + x] = c;
                    }
            }
            for (int frond = 0; frond < 3; frond++)
            {
                float baseX = n * (.3f + frond * .2f), lean = (frond - 1) * .35f;
                for (float t = 0; t < 1; t += .004f)
                {
                    float x = baseX + lean * t * t * 90, y = 4 + t * (n - 20);
                    Dot(x, y, 1.6f, 1.6f, 0, dark);
                    if (Mathf.Repeat(t, .045f) < .004f && t > .08f)
                    {
                        float len = (1 - t) * 34 + 6;
                        Color c = Color.Lerp(dark, light, t);
                        Dot(x - len * .5f, y + len * .18f, len * .55f, 3.2f, .35f, c);
                        Dot(x + len * .5f, y + len * .18f, len * .55f, 3.2f, -.35f, c);
                    }
                }
            }
            tex.SetPixels(px); tex.Apply();
            string path = WorldKit.Gen + "Textures/Fern.png";
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path); imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
            return WorldKit.Load<Texture2D>(path);
        }

        /// <summary>Low, thorny dead shrubs.</summary>
        static void PlantBrambles(Transform world, Material bark, Random rng)
        {
            var g = WorldKit.Group("Brambles", world);
            for (int i = 0; i < 260; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, e = Mathf.Sqrt((float)rng.NextDouble()) * 1.02f;
                float x = Mathf.Cos(a) * 120 * e, z = 12 + Mathf.Sin(a) * 150 * e;
                if (!Clear(x, z, 1)) continue;
                float h = Height(x, z); if (h < WaterLevel + .3f) continue;
                var t = deadTrees[rng.Next(deadTrees.Count)];
                WorldKit.Mesh("Bramble", t.mesh, bark, g, new Vector3(x, h - .15f, z), Quaternion.Euler((float)rng.NextDouble() * 10, (float)rng.NextDouble() * 360, 0), new Vector3(.22f, .13f, .22f) * (.8f + (float)rng.NextDouble() * .6f), false);
            }
        }

        /// <summary>Clusters of poisonous mushrooms. Their spores hurt the adventurer, so they are best walked around.</summary>
        static void PoisonMushrooms(Transform gameplay, Transform fx, Random rng)
        {
            var g = WorldKit.Group("Poisonous mushrooms", gameplay);
            var cap = WorldKit.Plain("Poison cap", new Color(.42f, .05f, .12f), .55f);
            cap.EnableKeyword("_EMISSION"); cap.SetColor("_EmissionColor", new Color(.25f, .02f, .12f)); EditorUtility.SetDirty(cap);
            var spots = WorldKit.Plain("Poison spots", new Color(.85f, .8f, .65f), .3f);
            var stem = WorldKit.Plain("Mushroom stem", new Color(.55f, .5f, .42f), .2f);
            var sphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx"); var cyl = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            var avoid = new List<Vector2> { Spawn, Circle, Grove, Ruins, Moonwell, Sanctuary, Hollow, new Vector2(-70, 50), new Vector2(-82, -2), new Vector2(64, 76), new Vector2(64, -40), new Vector2(3.5f, 6), new Vector2(-12, 50), new Vector2(58, -38), new Vector2(-52, 46) };
            int placed = 0;
            for (int i = 0; i < 400 && placed < 34; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, e = Mathf.Sqrt((float)rng.NextDouble()) * .95f;
                float x = Mathf.Cos(a) * 120 * e, z = 12 + Mathf.Sin(a) * 150 * e;
                float pd = PathDistance(x, z);
                if (pd < 2.6f || pd > 9f || Mathf.Abs(z - RiverZ(x)) < 7) continue;
                if (avoid.Any(p => Dist(x, z, p) < 12)) continue;
                float h = Height(x, z); if (h < WaterLevel + .4f) continue;
                Vector3 c = new Vector3(x, h, z);
                var patch = WorldKit.Group("Poison patch", g); patch.position = c;
                int count = 5 + rng.Next(5);
                for (int k = 0; k < count; k++)
                {
                    Vector3 p = c + new Vector3((float)rng.NextDouble() - .5f, 0, (float)rng.NextDouble() - .5f) * 2.2f; p.y = Height(p.x, p.z);
                    float s = .18f + (float)rng.NextDouble() * .22f;
                    WorldKit.Mesh("Stem", cyl, stem, patch, p + Vector3.up * s * .5f, Quaternion.identity, new Vector3(s * .3f, s * .5f, s * .3f), false);
                    WorldKit.Mesh("Cap", sphere, cap, patch, p + Vector3.up * s * 1.05f, Quaternion.identity, new Vector3(s * 1.4f, s * .6f, s * 1.4f), false);
                    WorldKit.Mesh("Spot", sphere, spots, patch, p + Vector3.up * s * 1.32f + new Vector3(s * .2f, 0, s * .1f), Quaternion.identity, Vector3.one * s * .2f, false);
                }
                var trigger = patch.gameObject.AddComponent<BoxCollider>(); trigger.isTrigger = true; trigger.size = new Vector3(2.8f, 1.6f, 2.8f); trigger.center = Vector3.up * .8f;
                var hazard = patch.gameObject.AddComponent<Hazard>(); hazard.damage = 1; hazard.push = 3.5f;
                WorldKit.Fireflies(fx, c + Vector3.up * .7f, new Vector3(2.4f, 1, 2.4f), new Color(.6f, .25f, .7f), 10).name = "Poison spores";
                placed++;
            }
            Debug.Log("LKTEST poison patches " + placed);
        }

        // ---------------- the Kneeling Hollow ----------------
        static void BuildHollow(Transform world, Transform gameplay, Material rock, Material bark, Material blocks, Transform fx, Random rng)
        {
            var g = WorldKit.Group("The Kneeling Hollow", world);
            Vector3 c = G(Hollow.x, Hollow.y, 0);
            // A ring of old trees bowed towards the centre, broken only by a narrow gap on the west side.
            for (int i = 0; i < 16; i++)
            {
                float deg = i / 16f * 360f + 11; if (Mathf.Abs(Mathf.DeltaAngle(deg, 180)) < 16) continue;
                float rad = deg * Mathf.Deg2Rad, r = 10.5f + (float)rng.NextDouble() * 2.5f;
                Vector3 p = new Vector3(Hollow.x + Mathf.Cos(rad) * r, 0, Hollow.y + Mathf.Sin(rad) * r); p.y = Height(p.x, p.z);
                var t = deadTrees[i % deadTrees.Count];
                var go = WorldKit.Mesh("Kneeling tree", t.mesh, bark, g, p + Vector3.down * .3f, Quaternion.identity, Vector3.one * 1.25f, false);
                Vector3 inward = (c - p); inward.y = 0; inward.Normalize();
                go.transform.rotation = Quaternion.AngleAxis(18 + (float)rng.NextDouble() * 10, Vector3.Cross(Vector3.up, inward)) * Quaternion.Euler(0, (float)rng.NextDouble() * 360, 0);
                var col = go.AddComponent<CapsuleCollider>(); col.radius = Mathf.Max(.5f, TrunkRadius(t.mesh, Matrix4x4.identity)); col.height = t.height * .5f; col.center = new Vector3(0, t.height * .25f, 0);
            }
            // Boulders close the gaps between the trees.
            for (int i = 0; i < 22; i++)
            {
                float deg = i / 22f * 360f; if (Mathf.Abs(Mathf.DeltaAngle(deg, 180)) < 14) continue;
                float rad = deg * Mathf.Deg2Rad, r = 12.5f + (float)rng.NextDouble() * 2;
                Vector3 p = new Vector3(Hollow.x + Mathf.Cos(rad) * r, 0, Hollow.y + Mathf.Sin(rad) * r); p.y = Height(p.x, p.z);
                float size = 1.6f + (float)rng.NextDouble() * 2;
                WorldKit.Mesh("Hollow boulder", WorldKit.Rock(300 + i, .3f, .25f), rock, g, p + Vector3.down * size * .2f, Quaternion.Euler(0, deg, 0), new Vector3(size, size * .8f, size));
            }
            // Leaning, nameless standing stones.
            for (int i = 0; i < 5; i++)
            {
                float rad = (i / 5f * 360f + 36) * Mathf.Deg2Rad; Vector3 p = c + new Vector3(Mathf.Cos(rad), 0, Mathf.Sin(rad)) * 6.2f; p.y = Height(p.x, p.z);
                WorldKit.StoneBlock("Old stone", g, p + Vector3.up * 1.1f, Quaternion.Euler(-9 + i * 4, rad * Mathf.Rad2Deg, 7 - i * 3), new Vector3(.9f, 2.6f, .6f), rock, i + 60, true, .18f, .1f);
            }
            // Pale glowing mushrooms: in the hollow, and a sparse few towards it from the Moonwell.
            var shroom = WorldKit.Glowing("Ghost mushroom", new Color(.3f, .45f, .55f), .45f);
            var cap = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            void Cluster(Vector3 at, int count, float spread)
            {
                for (int k = 0; k < count; k++)
                {
                    Vector3 p = at + new Vector3((float)rng.NextDouble() - .5f, 0, (float)rng.NextDouble() - .5f) * spread; p.y = Height(p.x, p.z);
                    float s = .12f + (float)rng.NextDouble() * .18f;
                    WorldKit.Mesh("Mushroom", cap, shroom, g, p + Vector3.up * s * .25f, Quaternion.identity, new Vector3(s, s * .45f, s), false);
                }
            }
            for (int i = 0; i < 9; i++) { float rad = i * 40 * Mathf.Deg2Rad; Cluster(c + new Vector3(Mathf.Cos(rad), 0, Mathf.Sin(rad)) * (3 + i % 3 * 2.5f), 5, 1.2f); }
            Vector2 from = Moonwell + new Vector2(10, -6), to = Hollow + new Vector2(-14, 0);
            for (int i = 0; i < 7; i++)
            {
                Vector2 q = Vector2.Lerp(from, to, i / 6f) + new Vector2((float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f) * 8;
                if (!Clear(q.x, q.y)) continue;
                Cluster(new Vector3(q.x, 0, q.y), 3, 1f);
            }
            WorldKit.PointLight("Mushroom glow", g, c + Vector3.up * .6f, new Color(.5f, .75f, 1f), 1.4f, 9);
            // A faint cold beam: from afar it is only a pale smear in the fog.
            var beam = new GameObject("Moonbeam").AddComponent<Light>(); beam.transform.SetParent(g, false);
            beam.type = LightType.Spot; beam.transform.position = c + Vector3.up * 26; beam.transform.rotation = Quaternion.Euler(90, 0, 0);
            beam.spotAngle = 30; beam.range = 40; beam.intensity = 95; beam.color = new Color(.6f, .72f, 1f); beam.shadows = LightShadows.Soft;
            WorldKit.Fireflies(fx, c + Vector3.up * 2f, new Vector3(20, 3, 20), new Color(.6f, .8f, 1f), 30);
            WorldKit.Mist(fx, c + Vector3.up * .6f, new Vector3(22, .8f, 22), new Color(.45f, .55f, .62f, .2f), 6, 24);

            WorldKit.Mesh("Stump", WorldKit.Column(.75f, 1.1f, 9, true, 8), bark, g, c + Vector3.up * .45f, Quaternion.identity, Vector3.one, true, true);
        }

        // ---------------- rocks & logs ----------------
        static void ScatterRocks(Transform world, Material rock, Random rng)
        {
            var g = WorldKit.Group("Rocks", world);
            for (int i = 0; i < 420; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, e = Mathf.Sqrt((float)rng.NextDouble()) * 1.08f;
                float x = Mathf.Cos(a) * 120 * e, z = 12 + Mathf.Sin(a) * 150 * e;
                bool edge = e > .85f;
                if (!Clear(x, z, 1)) continue;
                float size = edge ? 2.5f + (float)rng.NextDouble() * 6 : .4f + (float)Mathf.Pow((float)rng.NextDouble(), 2.5f) * 3.2f;
                var mesh = WorldKit.Rock(rng.Next(10), .32f, .2f);
                var pos = new Vector3(x, Height(x, z) - size * .25f, z);
                WorldKit.Mesh("Rock", mesh, rock, g, pos, Quaternion.Euler(0, (float)rng.NextDouble() * 360, (float)rng.NextDouble() * 12), new Vector3(size, size * (.6f + (float)rng.NextDouble() * .5f), size), size > .9f);
            }
            // River boulders and stepping stones.
            for (float x = -90; x < 110; x += 7 + (float)rng.NextDouble() * 10)
            {
                float side = rng.NextDouble() < .5 ? -1 : 1; float z = RiverZ(x) + side * (4 + (float)rng.NextDouble() * 2.5f);
                float size = 1 + (float)rng.NextDouble() * 1.8f;
                WorldKit.Mesh("River boulder", WorldKit.Rock(rng.Next(10), .25f, .3f), rock, g, new Vector3(x, Height(x, z) - .3f, z), Quaternion.Euler(0, (float)rng.NextDouble() * 360, 0), new Vector3(size, size * .7f, size));
            }
            float sx = 46;
            for (int i = 0; i < 5; i++)
            {
                float z = RiverZ(sx) - 6 + i * 3;
                WorldKit.Mesh("Stepping stone", WorldKit.Rock(i, .15f, .5f), rock, g, new Vector3(sx + Mathf.Sin(i) * .8f, WaterLevel + .05f, z), Quaternion.Euler(0, i * 47, 0), new Vector3(1.6f, .9f, 1.5f));
            }
        }

        static void FallenLogs(Transform world, Material bark, Random rng)
        {
            var g = WorldKit.Group("Fallen logs", world);
            for (int i = 0; i < 40; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, e = .2f + (float)rng.NextDouble() * .75f;
                float x = Mathf.Cos(a) * 120 * e, z = 12 + Mathf.Sin(a) * 150 * e;
                if (!Clear(x, z, 3)) continue;
                float len = 4 + (float)rng.NextDouble() * 7, yaw = (float)rng.NextDouble() * 360;
                Vector3 dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                var pts = new Vector3[4];
                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = new Vector3(x, 0, z) + dir * (k / 3f - .5f) * len;
                    p.y = Height(p.x, p.z) + .35f + Mathf.Sin(k * 1.3f) * .1f; pts[k] = p - new Vector3(x, 0, z);
                }
                var mesh = WorldKit.Tube("Log" + i, pts, .45f + (float)rng.NextDouble() * .2f, .3f, 12, 6);
                WorldKit.Mesh("Fallen log", mesh, bark, g, new Vector3(x, 0, z), Quaternion.identity, Vector3.one, true, true);
            }
        }

        // ---------------- waterfall ----------------
        static void BuildWaterfall(Transform world, Material sheet, Material cliffMat, Transform fx)
        {
            float x = FallsX + 1, z = RiverZ(x);
            float top = Height(FallsX - 10, z) - 2;
            var g = WorldKit.Group("Veil Falls", world);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); quad.name = "Falling water";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(g, false);
            quad.transform.position = new Vector3(x - 2, (top + WaterLevel) * .5f, z);
            quad.transform.rotation = Quaternion.Euler(-8, -90, 0);
            quad.transform.localScale = new Vector3(8, top - WaterLevel + 2, 1);
            quad.GetComponent<MeshRenderer>().sharedMaterial = sheet;
            var back = Object.Instantiate(quad, g); back.transform.position += new Vector3(-.6f, 0, 0); back.transform.rotation = Quaternion.Euler(-8, 90, 0);
            WorldKit.Spray(fx, new Vector3(x, WaterLevel + .6f, z), new Vector3(3, .6f, 8), 45);
            var mist = WorldKit.Mist(fx, new Vector3(x + 6, WaterLevel + 2, z), new Vector3(12, 3, 14), new Color(.9f, .95f, 1f, .12f), 6, 25);
            mist.name = "Falls mist";
            var lip = WorldKit.Rock(77, .3f, .1f);
            WorldKit.Mesh("Falls lip", lip, cliffMat, g, new Vector3(x - 4, top, z - 6), Quaternion.Euler(0, 20, 0), new Vector3(6, 3, 5));
            WorldKit.Mesh("Falls lip", lip, cliffMat, g, new Vector3(x - 4, top, z + 6), Quaternion.Euler(0, 200, 0), new Vector3(6, 3, 5));
        }

        // ---------------- ruins ----------------
        static void BuildRuins(Transform world, Material wall, Material moss, Material dressed, Random rng)
        {
            var g = WorldKit.Group("Mossy Ruins", world);
            Vector3 c = G(Ruins.x, Ruins.y, 0);
            // A collapsed watch-hall: three walls with gaps, fallen blocks, broken columns.
            WorldKit.WallRun("Ruined wall", g, c + new Vector3(-9, 0, -6), c + new Vector3(9, 0, -6), 4.2f, .9f, wall, Height, 11, .6f);
            WorldKit.WallRun("Ruined wall", g, c + new Vector3(-9, 0, -6), c + new Vector3(-9, 0, 8), 4.6f, .9f, wall, Height, 12, .45f);
            WorldKit.WallRun("Ruined wall", g, c + new Vector3(9, 0, -6), c + new Vector3(9, 0, 3), 3f, .9f, wall, Height, 13, .7f);
            for (int i = 0; i < 4; i++)
            {
                float x = -6 + i * 4; Vector3 p = c + new Vector3(x, 0, 9); p.y = Height(p.x, p.z) - .3f;
                bool broken = i != 1;
                WorldKit.Mesh("Column", WorldKit.Column(.45f, broken ? 2.5f + i : 5.5f, 12, broken, i), moss, g, p, Quaternion.Euler(0, i * 40, 0), Vector3.one, true, true);
            }
            var lying = WorldKit.Column(.45f, 4.5f, 12, true, 9);
            WorldKit.Mesh("Fallen column", lying, moss, g, c + new Vector3(3, Height(c.x + 3, c.z + 4) - c.y + .4f, 4), Quaternion.Euler(0, 30, 88), Vector3.one, true, true);
            for (int i = 0; i < 18; i++)
            {
                Vector3 p = c + new Vector3((float)(rng.NextDouble() - .5) * 26, 0, (float)(rng.NextDouble() - .5) * 22); p.y = Height(p.x, p.z) + .1f;
                WorldKit.StoneBlock("Fallen stone", g, p, Quaternion.Euler((float)rng.NextDouble() * 20, (float)rng.NextDouble() * 360, (float)rng.NextDouble() * 15), new Vector3(1.1f, .6f, .85f), rng.NextDouble() < .5 ? moss : dressed, rng.Next(4));
            }
        }

        static void BuildBridge(Transform world, Material deckMat, Material wallMat)
        {
            var g = WorldKit.Group("Old stone bridge", world);
            float z0 = RiverZ(0) - 9, z1 = RiverZ(0) + 9;
            float y0 = Height(0, z0), y1 = Height(0, z1);
            int n = 12;
            for (int i = 0; i < n; i++)
            {
                float t = (i + .5f) / n; float z = Mathf.Lerp(z0, z1, t);
                float y = Mathf.Lerp(y0, y1, t) + Mathf.Sin(t * Mathf.PI) * 1.2f;
                WorldKit.StoneBlock("Deck", g, new Vector3(0, y, z), Quaternion.Euler(-Mathf.Cos(t * Mathf.PI) * 8, 0, 0), new Vector3(3.6f, .5f, 18f / n + .05f), deckMat, i);
                if (i % 3 != 1 || i == n / 2)
                {
                    WorldKit.StoneBlock("Parapet", g, new Vector3(-2, y + .55f, z), Quaternion.identity, new Vector3(.4f, .7f, 18f / n), wallMat, i + 1);
                    if (i != 5) WorldKit.StoneBlock("Parapet", g, new Vector3(2, y + .55f, z), Quaternion.identity, new Vector3(.4f, .7f, 18f / n), wallMat, i + 2);
                }
            }
            WorldKit.StoneBlock("Pier", g, new Vector3(0, -1.2f, RiverZ(0)), Quaternion.identity, new Vector3(3.2f, 2.4f, 2.2f), wallMat, 3);
        }

        static void BuildGrove(Transform world, Material bark, Material rock)
        {
            var g = WorldKit.Group("The Old Grove", world);
            Vector3 c = G(Grove.x, Grove.y, 0);
            var oak = WorldKit.Prefab(Trees + "AncientOak_A.prefab", g, c + new Vector3(6, -.3f, 6), Quaternion.Euler(0, 40, 0));
            if (oak) { oak.name = "Elder oak"; oak.transform.localScale *= 28 / PrefabHeight(oak); }
            var trunk = WorldKit.Marker<CapsuleCollider>("Elder oak trunk", g, c + new Vector3(6, 3, 6)); trunk.radius = 1.6f; trunk.height = 8;
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2; Vector3 start = c + new Vector3(6, 0, 6);
                var pts = new Vector3[5];
                for (int k = 0; k < 5; k++)
                {
                    float r = .8f + k * 1.6f; Vector3 p = start + new Vector3(Mathf.Cos(a + k * .12f) * r, 0, Mathf.Sin(a + k * .12f) * r);
                    p.y = Height(p.x, p.z) + (k == 0 ? 1.2f : .15f - k * .04f); pts[k] = p - start;
                }
                WorldKit.Mesh("Root", WorldKit.Tube("GroveRoot" + i, pts, .55f, .12f, 10, 6), bark, g, start, Quaternion.identity, Vector3.one, true, true);
            }
        }

        static void BuildMoonwell(Transform world, Material stone, Transform fx)
        {
            var g = WorldKit.Group("The Moonwell", world);
            Vector3 c = new Vector3(Moonwell.x, 0, Moonwell.y);
            for (int i = 0; i < 22; i++)
            {
                float a = i / 22f * Mathf.PI * 2; if (i % 7 == 3) continue;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 8.6f; p.y = Height(p.x, p.z) + .1f;
                WorldKit.StoneBlock("Well kerb", g, p, Quaternion.Euler(0, -a * Mathf.Rad2Deg, (i % 5) * 2), new Vector3(.7f, .55f, 2.3f), stone, i);
            }
            WorldKit.Fireflies(fx, c + Vector3.up * 2, new Vector3(18, 3, 18), new Color(.7f, .95f, 1f), 30);
            WorldKit.PointLight("Moonwell glow", g, c + Vector3.up * .6f, new Color(.5f, .8f, 1f), 1.4f, 12);
        }

        // ---------------- gate ----------------
        static AncientGate BuildGate(Transform world, Material moss, Material blocks, Material wood, Material iron, Material bark, Material wallMat, Transform fx)
        {
            var g = WorldKit.Group("Ancient gate", world);
            float y = 3.2f, zf = 100f;
            // Jambs and lintel of huge dressed stones.
            for (int side = -1; side <= 1; side += 2)
            {
                WorldKit.StoneBlock("Jamb base", g, new Vector3(side * 4.95f, y + 2.2f, zf), Quaternion.Euler(0, side, 0), new Vector3(1.9f, 4.4f, 2.7f), moss, side > 0 ? 1 : 2, true, .14f, .06f);
                WorldKit.StoneBlock("Jamb", g, new Vector3(side * 4.9f, y + 6.6f, zf), Quaternion.Euler(0, -side * .8f, 0), new Vector3(1.8f, 4.4f, 2.6f), blocks, side > 0 ? 3 : 0, true, .14f, .06f);
                WorldKit.StoneBlock("Plinth", g, new Vector3(side * 5f, y + .25f, zf - .2f), Quaternion.identity, new Vector3(2.4f, .5f, 3.2f), moss, 2);
            }
            WorldKit.StoneBlock("Lintel", g, new Vector3(0, y + 9.9f, zf), Quaternion.identity, new Vector3(12.4f, 1.8f, 2.9f), blocks, 5, true, .15f, .06f);
            WorldKit.StoneBlock("Cornice", g, new Vector3(0, y + 11.1f, zf - .2f), Quaternion.Euler(0, 0, 1.5f), new Vector3(13.5f, .7f, 3.3f), moss, 6, true, .1f, .05f);
            WorldKit.StoneBlock("Keystone", g, new Vector3(0, y + 9.9f, zf - 1.5f), Quaternion.identity, new Vector3(1.6f, 2.2f, .4f), moss, 7);
            // Flanking walls that run into the cliff, partly fallen.
            var rng = new Random(9);
            float WallGround(float x, float z) => Mathf.Max(Height(x, z - 1.5f), y);
            for (int side = -1; side <= 1; side += 2)
            {
                WorldKit.WallRun("Gate wall", g, new Vector3(side * 5.9f, 0, zf + .3f), new Vector3(side * 16f, 0, zf + .3f), 9.5f, 2.2f, wallMat, WallGround, side > 0 ? 21 : 22, .25f, 2.0f);
                WorldKit.WallRun("Gate wall", g, new Vector3(side * 16f, 0, zf + .6f), new Vector3(side * 27f, 0, zf + 1.2f), 7f, 2.2f, wallMat, WallGround, side > 0 ? 23 : 24, .7f, 2.2f);
                WorldKit.StoneBlock("Buttress", g, new Vector3(side * 11f, y + 2.5f, zf - 1.6f), Quaternion.Euler(-6, 0, 0), new Vector3(1.6f, 5f, 1.4f), moss, side + 7, true, .12f, .06f);
            }
            // Broken pillars and rubble before the gate.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new Vector3(side * 9.5f, 0, zf - 8); p.y = Height(p.x, p.z) - .3f;
                WorldKit.Mesh("Guardian pillar", WorldKit.Column(.75f, side < 0 ? 6.5f : 3.4f, 14, true, side + 3), blocks, g, p, Quaternion.Euler(0, side * 20, 0), Vector3.one, true, true);
                WorldKit.StoneBlock("Pillar base", g, p + Vector3.up * .3f, Quaternion.identity, new Vector3(2.2f, .7f, 2.2f), blocks, side + 5);
            }
            var fallen = WorldKit.Column(.75f, 5f, 14, true, 12);
            WorldKit.Mesh("Fallen pillar", fallen, moss, g, new Vector3(12, Height(12, 89) + .7f, 89), Quaternion.Euler(4, -70, 90), Vector3.one, true, true);
            for (int i = 0; i < 14; i++)
            {
                Vector3 p = new Vector3((float)(rng.NextDouble() - .5) * 26, 0, zf - 2 - (float)rng.NextDouble() * 9); if (Mathf.Abs(p.x) < 3.2f) continue;
                p.y = Height(p.x, p.z) + .15f;
                WorldKit.StoneBlock("Rubble", g, p, Quaternion.Euler((float)rng.NextDouble() * 30, (float)rng.NextDouble() * 360, (float)rng.NextDouble() * 20), Vector3.one * (.4f + (float)rng.NextDouble() * .7f), rng.NextDouble() < .5 ? moss : blocks, rng.Next(4));
            }
            // Roots creeping over the wall from the cliff above.
            for (int i = 0; i < 8; i++)
            {
                float x = (i - 3.5f) * 3.6f + (float)rng.NextDouble(); Vector3 start = new Vector3(x, y + 13 + (float)rng.NextDouble() * 3, zf + 3);
                var pts = new[] { Vector3.zero, new Vector3(.4f, -1.5f, -2.2f), new Vector3(-.3f, -4f, -2.1f), new Vector3(.5f, -7f, -1.8f), new Vector3(0, -9.5f - (float)rng.NextDouble() * 2, -1.6f) };
                if (Mathf.Abs(x) < 5) pts = pts.Take(3).ToArray();
                WorldKit.Mesh("Hanging root", WorldKit.Tube("GateRoot" + i, pts, .32f, .06f, 8, 6), bark, g, start, Quaternion.identity, Vector3.one, false);
            }
            // Gate leaves: heavy timber with iron straps, hinged at the jambs.
            var gate = WorldKit.Group("Gate leaves", g).gameObject.AddComponent<AncientGate>();
            Transform Leaf(int side)
            {
                var pivot = WorldKit.Group(side < 0 ? "Left leaf" : "Right leaf", gate.transform);
                pivot.position = new Vector3(side * 4.0f, y, zf);
                for (int p = 0; p < 5; p++)
                    WorldKit.StoneBlock("Plank", pivot, new Vector3(side * (4.0f - .4f - p * .8f), y + 3.6f, zf), Quaternion.identity, new Vector3(.78f, 7.2f, .32f), wood, p, true, .03f, .01f);
                for (int s = 0; s < 3; s++)
                    WorldKit.StoneBlock("Iron strap", pivot, new Vector3(side * 2f, y + 1.2f + s * 2.6f, zf - .2f), Quaternion.identity, new Vector3(3.9f, .22f, .06f), iron, s, false, .01f, .005f);
                return pivot;
            }
            gate.leftLeaf = Leaf(-1); gate.rightLeaf = Leaf(1);
            // Moving parts: static batching would freeze the leaves in place while their colliders swing.
            foreach (var t in gate.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            gate.duration = 5f;
            var sealMat = WorldKit.GlyphDecal("Gate seal", Glyph.Eye, new Color(.4f, .9f, 1f) * 2.2f, 0, .05f);
            gate.seal = WorldKit.Decal("Seal", sealMat, g, new Vector3(0, y + 4.2f, zf - .2f), Quaternion.LookRotation(Vector3.forward), 2.4f).GetComponent<Renderer>();
            gate.innerLight = WorldKit.PointLight("Sanctuary glow", g, new Vector3(0, y + 3, zf + 6), new Color(.6f, 1f, .75f), 0, 18, true);
            gate.dust = WorldKit.Particles("Gate dust", g, new Vector3(0, y + 1, zf - .5f), WorldKit.Particle("Dust", new Color(.6f, .55f, .45f, .5f), false), ps =>
            {
                var m = ps.main; m.loop = false; m.playOnAwake = false; m.duration = 3; m.startLifetime = 3; m.startSpeed = 1; m.startSize = new ParticleSystem.MinMaxCurve(1, 3);
                var e = ps.emission; e.rateOverTime = 30; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(8, .5f, 1);
            });
            gate.dust.Stop();
            return gate;
        }

        // ---------------- sanctuary ----------------
        static CrystalShrine BuildSanctuary(Transform world, Transform gameplay, Material moss, Material blocks, Transform fx)
        {
            var g = WorldKit.Group("Verdant Sanctuary", world);
            Vector3 c = new Vector3(Sanctuary.x, Height(Sanctuary.x, Sanctuary.y), Sanctuary.y);
            for (int ring = 0; ring < 3; ring++)
            {
                int count = 10 + ring * 6; float r = 3.6f - ring * 1.1f;
                for (int i = 0; i < count; i++)
                {
                    float a = i / (float)count * Mathf.PI * 2;
                    WorldKit.StoneBlock("Dais step", g, c + new Vector3(Mathf.Cos(a) * r, .22f + ring * .4f, Mathf.Sin(a) * r), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), new Vector3(1.1f, .45f, 2.4f * r * Mathf.PI / count + .1f), ring == 0 ? moss : blocks, i);
                }
            }
            for (int i = 0; i < 8; i++)
            {
                float a = (i + .5f) / 8 * Mathf.PI * 2; Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 11; p.y = Height(p.x, p.z) - .2f;
                WorldKit.Mesh("Sanctuary column", WorldKit.Column(.55f, i % 3 == 0 ? 7 : 3.5f + i * .4f, 12, i % 3 != 0, 20 + i), moss, g, p, Quaternion.identity, Vector3.one, true, true);
            }
            // The crystal rests on the pedestal at the heart of the sanctuary, behind the sealed gate.
            WorldKit.Mesh("Pedestal", WorldKit.Column(.6f, 1f, 8, true, 3), blocks, g, c + Vector3.up * 1.0f, Quaternion.identity, Vector3.one, true, true);
            var shrineGo = WorldKit.Group("Crystal shrine", gameplay); shrineGo.position = c + Vector3.up * 2.0f;
            var crystalT = WorldKit.Group("Crystal", shrineGo); crystalT.localPosition = new Vector3(0, .9f, 0);
            var color = Levels.All[0].Accent;
            var cmat = WorldKit.CrystalMaterial("Crystal of Verdant Light", color);
            WorldKit.Mesh("Crystal body", WorldKit.CrystalMesh(.28f, 1.4f), cmat, crystalT, crystalT.position, Quaternion.identity, Vector3.one, false);
            WorldKit.Mesh("Crystal shard", WorldKit.CrystalMesh(.12f, .6f), cmat, crystalT, crystalT.position + new Vector3(.3f, -.3f, .05f), Quaternion.Euler(0, 0, -25), Vector3.one, false);
            WorldKit.Mesh("Crystal shard", WorldKit.CrystalMesh(.1f, .5f), cmat, crystalT, crystalT.position + new Vector3(-.26f, -.35f, -.1f), Quaternion.Euler(10, 0, 30), Vector3.one, false);
            var shrine = shrineGo.gameObject.AddComponent<CrystalShrine>();
            shrine.crystal = crystalT; shrine.color = color;
            shrine.crystalLight = WorldKit.PointLight("Crystal light", shrineGo, crystalT.position + Vector3.up * .5f, color, 4, 16, true);
            var col2 = shrineGo.gameObject.AddComponent<SphereCollider>(); col2.isTrigger = true; col2.radius = 2.5f;
            var shaft = new GameObject("Light shaft").AddComponent<Light>(); shaft.transform.SetParent(g, false);
            shaft.type = LightType.Spot; shaft.transform.position = c + Vector3.up * 30; shaft.transform.rotation = Quaternion.Euler(90, 0, 0);
            shaft.spotAngle = 24; shaft.range = 45; shaft.intensity = 140; shaft.color = new Color(.62f, .72f, .95f); shaft.shadows = LightShadows.Soft;
            WorldKit.Fireflies(fx, c + Vector3.up * 2.5f, new Vector3(30, 4, 30), new Color(.6f, .75f, 1f), 30);
            WorldKit.DustMotes(fx, c + Vector3.up * 6, new Vector3(6, 12, 6), new Color(.75f, .85f, 1f, .5f), 80);
            return shrine;
        }

        // ---------------- puzzle ----------------
        static SequencePuzzle BuildStoneCircle(Transform gameplay, Transform world, Material rock, AncientGate gate, CrystalShrine shrine)
        {
            var g = WorldKit.Group("Circle of Stones", world);
            Vector3 c = new Vector3(Circle.x, Height(Circle.x, Circle.y), Circle.y);
            var puzzle = WorldKit.Group("Rune puzzle", gameplay).gameObject.AddComponent<SequencePuzzle>();
            puzzle.puzzleId = "runes";
            var glyphs = new[] { Glyph.Sun, Glyph.Water, Glyph.Leaf, Glyph.Moon };
            var nodes = new Dictionary<Glyph, SequenceNode>();
            for (int i = 0; i < 4; i++)
            {
                float a = (90 + i * 90 + 45) * Mathf.Deg2Rad;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 8.5f; p.y = Height(p.x, p.z);
                Vector3 toCenter = (c - p); toCenter.y = 0; toCenter.Normalize();
                var stone = WorldKit.StoneBlock("Standing stone " + glyphs[i], g, p + Vector3.up * 1.6f, Quaternion.LookRotation(toCenter) * Quaternion.Euler(-4, 0, (i - 1.5f) * 2), new Vector3(1.5f, 4.2f, .9f), rock, i, true, .22f, .09f);
                var decal = WorldKit.Decal("Rune", WorldKit.GlyphDecal("Rune " + glyphs[i], glyphs[i], new Color(.5f, .95f, 1f) * .25f), stone.transform, p + Vector3.up * 2.3f + toCenter * .48f, Quaternion.LookRotation(-toCenter), 1.1f);
                var node = stone.AddComponent<SequenceNode>();
                node.glyph = glyphs[i]; node.puzzle = puzzle; node.runeRenderer = decal.GetComponent<Renderer>();
                node.runeLight = WorldKit.PointLight("Rune light", stone.transform, p + Vector3.up * 2.3f + toCenter * 1.2f, new Color(.5f, .95f, 1f), 2.2f, 7);
                nodes[glyphs[i]] = node;
            }
            // Lesser fallen stones complete the ring.
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45 + 22) * Mathf.Deg2Rad; if (i % 2 == 1) continue;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 9.5f; p.y = Height(p.x, p.z) + .3f;
                WorldKit.StoneBlock("Fallen stone", g, p, Quaternion.Euler(80, a * Mathf.Rad2Deg, 8), new Vector3(1.3f, 3.4f, .8f), rock, i + 4, true, .2f, .08f);
            }
            WorldKit.Mesh("Altar stone", WorldKit.Rock(55, .12f, .5f), rock, g, c + Vector3.up * .2f, Quaternion.identity, new Vector3(2.4f, .9f, 2.4f));
            puzzle.solution = new[] { nodes[Glyph.Leaf], nodes[Glyph.Water], nodes[Glyph.Moon], nodes[Glyph.Sun] };
            puzzle.onSolved = new MonoBehaviour[] { gate, shrine };
            puzzle.focusPoint = WorldKit.Group("Gate focus", gameplay); puzzle.focusPoint.position = new Vector3(0, 6, 99);
            puzzle.solvedObjective = "The gate is open. Take the Crystal of Verdant Light from the sanctuary";
            puzzle.solvedNotice = "The seal on the ancient gate is broken";
            return puzzle;
        }

        static void BuildClues(Transform gameplay, Material rock, Material moss)
        {
            var g = WorldKit.Group("Old carvings", gameplay);
            void Clue(string id, Glyph glyph, int order, Vector2 at, float yaw, string verse)
            {
                Vector3 p = G(at.x, at.y, 0);
                var slab = WorldKit.StoneBlock("Carved slab (" + id + ")", g, p + Vector3.up * .8f, Quaternion.Euler(-8, yaw, 0), new Vector3(1.7f, 1.9f, .5f), moss, order, true, .15f, .06f);
                Vector3 face = slab.transform.rotation * Vector3.back;
                var decal = WorldKit.Decal("Carving", WorldKit.GlyphDecal("Carving " + glyph, glyph, new Color(.5f, .9f, 1f) * .6f, order), slab.transform, slab.transform.position + face * .27f + Vector3.up * .05f, Quaternion.LookRotation(-face), 1.25f);
                var clue = slab.AddComponent<ClueStone>();
                clue.clueId = id; clue.glyph = glyph; clue.order = order; clue.verse = verse; clue.carving = decal.GetComponent<Renderer>();
                WorldKit.Mesh("Base stone", WorldKit.Rock(order + 30, .2f, .4f), rock, g, p, Quaternion.Euler(0, yaw, 0), new Vector3(2.2f, .7f, 1.4f));
            }
            Clue("grove", Glyph.Leaf, 1, new Vector2(-70, 50), 60, "First wakes the leaf, oldest of all living things.");
            Clue("falls", Glyph.Water, 2, new Vector2(-82, -2), 130, "Then the river, that carried the seed to the sea.");
            Clue("moonwell", Glyph.Moon, 3, new Vector2(64, 76), -110, "Third, the moon that drinks from the still well.");
            Clue("ruins", Glyph.Sun, 4, new Vector2(64, -40), 200, "Last the sun, and the sealed door shall see.");
        }

        static void Rest(Transform gameplay, Transform world, Material rock, string name, Vector3 at, float yaw)
        {
            Vector3 p = G(at.x, at.z, 0);
            var g = WorldKit.Group("Resting place " + name, gameplay); g.position = p;
            var col = g.gameObject.AddComponent<BoxCollider>(); col.size = new Vector3(5, 3, 5); col.center = Vector3.up;
            var cp = g.gameObject.AddComponent<Checkpoint>(); cp.displayName = name;
            var stone = WorldKit.Mesh("Cairn", WorldKit.Rock(100 + (int)at.x, .2f, .5f), rock, g, p + Vector3.up * .2f, Quaternion.Euler(0, yaw, 0), new Vector3(1.2f, .7f, 1.1f));
            WorldKit.Mesh("Cairn top", WorldKit.Rock(101 + (int)at.z, .2f, .5f), rock, g, p + Vector3.up * .75f, Quaternion.Euler(0, yaw + 40, 0), new Vector3(.8f, .5f, .7f));
            var decal = WorldKit.Decal("Ward rune", WorldKit.GlyphDecal("Ward rune", Glyph.Star, new Color(1, .75f, .4f) * .2f), g, p + Vector3.up * .85f + Quaternion.Euler(0, yaw, 0) * Vector3.back * .42f, Quaternion.Euler(0, yaw, 0), .45f);
            cp.glowLight = WorldKit.PointLight("Rest glow", g, p + Vector3.up * 1.5f, new Color(1, .75f, .45f), 1.6f, 6);
            var spawnPoint = WorldKit.Group("Respawn", g); spawnPoint.position = p + Quaternion.Euler(0, yaw, 0) * Vector3.back * 2 + Vector3.up * .2f; spawnPoint.rotation = Quaternion.Euler(0, yaw, 0);
            cp.respawnPoint = spawnPoint;
            WorldKit.MapMark(g, MapMarkerKind.Rest, "", p);
        }

        static void BuildCamp(Transform gameplay, Transform world, Material rock, Material bark, Transform fx)
        {
            var g = WorldKit.Group("Wanderer's camp", world);
            Vector3 c = G(Spawn.x + 3, Spawn.y + 2, 0);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2;
                WorldKit.Mesh("Fire stone", WorldKit.Rock(200 + i, .25f, .4f), rock, g, c + new Vector3(Mathf.Cos(a), .05f, Mathf.Sin(a)) * .75f, Quaternion.Euler(0, i * 40, 0), Vector3.one * .38f, false);
            }
            WorldKit.Fire(fx, c + Vector3.up * .15f, 1f);
            var fire = WorldKit.PointLight("Campfire", g, c + Vector3.up * .8f, new Color(1, .6f, .3f), 3.5f, 10, true);
            fire.gameObject.AddComponent<FlickerLight>();
            var log = WorldKit.Tube("CampLog", new[] { new Vector3(-1.4f, 0, 0), new Vector3(0, .05f, .1f), new Vector3(1.4f, 0, 0) }, .25f, .22f, 10, 4);
            WorldKit.Mesh("Seat log", log, bark, g, c + new Vector3(0, .25f, -2.1f), Quaternion.identity, Vector3.one, true, true);
        }
    }
}
