using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace LostKingdom.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/LostTemple.unity: a sandstone temple in a desert canyon at golden hour.
    /// Stage 1, Court of the Sun: three bronze mirrors carry a sunbeam to the sun-disc that opens the inner gate.
    /// Stage 2, the Colonnade: fire vents, a pit crossed on crumbling tiles, swinging logs; murals along the way
    /// record the order of the kings' seals.
    /// Stage 3, Hall of Kings: six floor seals; stepping on four in the murals' order raises the Crystal of Dawn.
    /// A wrong seal burns. Taking the crystal ends the journey.
    /// </summary>
    public static class TempleBuilder
    {
        const string Scene = "LostTemple";
        static readonly Vector2 BasinCenter = new Vector2(0, -10);
        const float BasinRx = 78, BasinRz = 128;

        static float S(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        static float Ellipse(float x, float z) => new Vector2((x - BasinCenter.x) / BasinRx, (z - BasinCenter.y) / BasinRz).magnitude;
        static bool InTemple(float x, float z) => x > -36 && x < 36 && z > -78 && z < 108;
        static bool InPit(float x, float z) => Mathf.Abs(x) < 5.2f && z > 20 && z < 34;

        public static float Height(float x, float z)
        {
            float e = Ellipse(x, z);
            float dunes = (WorldKit.Fbm2(x / 30f + 9, z / 30f + 9, 4) - .5f) * 3f;
            float h = dunes;
            // The temple stands on a levelled platform.
            float templeMask = S(6, 0, Mathf.Max(Mathf.Abs(x) - 36, Mathf.Max(-78 - z, z - 108)));
            h = Mathf.Lerp(h, 0, templeMask);
            if (InPit(x, z)) h = -40;
            // Canyon walls of layered sandstone, broken into buttes and ridges.
            float ridged = 1 - Mathf.Abs(WorldKit.Fbm2(x / 45f + 2, z / 45f + 2, 5) * 2 - 1);
            float wall = S(.82f, 1.02f, e + (WorldKit.Fbm2(x / 60f, z / 60f, 3) - .5f) * .12f);
            float terraces = Mathf.Floor((30 + ridged * 45) * wall / 6f) * 6f + ((30 + ridged * 45) * wall % 6f) * .25f;
            h += terraces + wall * wall * 25;
            // The canyon trail from the south.
            float trail = Mathf.Abs(x - Mathf.Sin(z / 25f) * 3);
            if (z < -78) h = Mathf.Lerp(h, dunes * .4f, S(8, 3, trail) * S(-150, -120, z));
            return h;
        }

        static Vector3 G(float x, float z, float up = 0) => new Vector3(x, Height(x, z) + up, z);

        [MenuItem("The Lost Kingdom/Build/Lost Temple")]
        public static void Build()
        {
            WorldKit.EnsureFolders();
            WorldKit.NewScene();
            var rng = new Random(909);

            var blocks = WorldKit.Surface("large_sandstone_blocks_01", 3.5f, new Color(1f, .95f, .88f), "Temple blocks");
            var dressed = WorldKit.Surface("sandstone_cracks", 2.5f, new Color(.95f, .9f, .82f), "Temple dressed stone");
            var mossy = WorldKit.Surface("mossy_sandstone", 3f, null, "Temple mossy stone");
            var rockMat = WorldKit.Surface("cliff_side", 8f, new Color(1f, .9f, .78f), "Canyon rock");
            var wood = WorldKit.Surface("medieval_wood", 1.5f, null, "Old timber");
            var bronze = WorldKit.Plain("Bronze", new Color(.55f, .38f, .18f), .65f, .9f);
            var mirrorMat = WorldKit.Plain("Mirror bronze", new Color(.9f, .78f, .52f), .95f, 1f);
            var iron = WorldKit.Plain("Old iron", new Color(.16f, .15f, .14f), .45f, .85f);
            var accent = Levels.All[2].Accent;

            var terrain = WorldKit.CreateTerrain(new WorldKit.TerrainSpec
            {
                name = "Canyon terrain", size = new Vector3(500, 160, 600), position = new Vector3(-250, -45, -300), resolution = 1025, alphaResolution = 1024,
                height = Height,
                layers = new[] { WorldKit.TerrainLayerFor("sandstone_cracks", 5), WorldKit.TerrainLayerFor("rocky_terrain_02", 6), WorldKit.TerrainLayerFor("cliff_side", 14), WorldKit.TerrainLayerFor("grass_path_2", 5), WorldKit.TerrainLayerFor("large_sandstone_blocks_01", 3) },
                splat = (x, z, h, slope) =>
                {
                    float cliff = S(28, 40, slope); float n = WorldKit.Fbm2(x / 18f, z / 18f, 3);
                    float temple = InTemple(x, z) && !InPit(x, z) ? 1 : 0;
                    float oasis = S(26, 10, Vector2.Distance(new Vector2(x, z), new Vector2(-48, -60)));
                    float rest = Mathf.Max(0, 1 - cliff - temple);
                    return new[] { rest * (1 - oasis) * (.6f + n * .4f), rest * (1 - oasis) * (1 - n) * .5f + S(10, 40, h) * (1 - cliff), cliff, rest * oasis, temple * (1 - cliff) };
                }
            });

            var world = WorldKit.Group("World");
            var gameplay = WorldKit.Group("Gameplay");
            var fx = WorldKit.Group("Effects");

            BuildApproach(world, gameplay, fx, blocks, mossy, rockMat, rng);
            var court = BuildCourt(world, gameplay, fx, blocks, dressed, bronze, mirrorMat, accent);
            BuildColonnade(world, gameplay, fx, blocks, dressed, wood, iron, rng);
            BuildHall(world, gameplay, fx, blocks, dressed, bronze, accent, rng);
            Boundary(gameplay);
            Vegetation(terrain, world, rockMat, rng);

            // ---------------- light & atmosphere ----------------
            WorldKit.Sun(new Vector3(24, -35, 0), new Color(1f, .78f, .52f), 2.4f);
            var sky = WorldKit.Sky("Temple sky", new Color(.75f, .58f, .45f), new Color(.42f, .33f, .25f), 1.2f, 1.25f, .06f);
            WorldKit.Atmosphere(sky, new Color(.85f, .7f, .54f), .0035f, new Color(.62f, .56f, .52f), new Color(.6f, .48f, .36f), new Color(.28f, .2f, .14f));
            WorldKit.GlobalVolume("Post processing", WorldKit.Profile("Temple grade", new WorldKit.Grade { exposure = .1f, contrast = 16, saturation = 8, bloom = .8f, bloomThreshold = .95f, vignette = .3f, temperature = 10, shadows = new Color(.92f, .96f, 1.06f), highlights = new Color(1.06f, 1f, .9f) }));
            WorldKit.DustMotes(fx, new Vector3(0, 4, -40), new Vector3(60, 8, 60), new Color(1f, .9f, .7f, .5f), 120);

            // ---------------- map ----------------
            var mapGroup = WorldKit.Group("Map", gameplay);
            var levelMap = WorldKit.Marker<LevelMap>("Level map", mapGroup, Vector3.zero);
            levelMap.worldMin = new Vector2(-80, -140); levelMap.worldMax = new Vector2(80, 118); levelMap.mapTitle = "The Lost Temple";
            var rTrail = WorldKit.Region(mapGroup, "trail", "Canyon Trail", new Vector3(0, 4, -105), new Vector3(60, 20, 56), true);
            var rCourt = WorldKit.Region(mapGroup, "court", "Court of the Sun", new Vector3(0, 4, -45), new Vector3(66, 20, 56));
            var rCol = WorldKit.Region(mapGroup, "colonnade", "Colonnade of Trials", new Vector3(0, 4, 22), new Vector3(14, 20, 80));
            var rHall = WorldKit.Region(mapGroup, "hall", "Hall of Kings", new Vector3(0, 4, 84), new Vector3(42, 20, 44));
            WorldKit.Region(mapGroup, "oasis", "Dry Oasis", new Vector3(-48, 4, -60), new Vector3(36, 20, 36));
            WorldKit.MapMark(mapGroup, MapMarkerKind.Landmark, "Court of the Sun", new Vector3(0, 0, -45), 0, rCourt);
            WorldKit.MapMark(mapGroup, MapMarkerKind.Gate, "Inner gate", new Vector3(0, 0, -18), 0, rCourt);
            WorldKit.MapMark(mapGroup, MapMarkerKind.Objective, "Where the sun is caught", new Vector3(0, 0, -45), 18, null, "LostTemple/sun-disc");
            WorldKit.MapMark(mapGroup, MapMarkerKind.Landmark, "Colonnade", new Vector3(0, 0, 22), 0, rCol);
            WorldKit.MapMark(mapGroup, MapMarkerKind.Objective, "The kings' seals", new Vector3(0, 0, 84), 14, rHall, "LostTemple/seals");
            WorldKit.MapMark(mapGroup, MapMarkerKind.Crystal, "Crystal of Dawn", new Vector3(0, 0, 97), 0, null, null, "LostTemple/seals");

            // ---------------- player ----------------
            var spawn = WorldKit.Group("Spawn", gameplay); spawn.position = G(0, -122, .1f); spawn.rotation = Quaternion.identity;
            var gm = WorldKit.PlayerRig(spawn, Music.Temple, Ambience.Temple, "Find the Lost Temple's inner sanctum and the Crystal of Dawn.");
            gm.transform.SetParent(gameplay, true);

            levelMap.illustration = WorldKit.BakeMap(Scene, levelMap.worldMin, levelMap.worldMax, terrain, -100, 1536);
            CreatureKit.Flock(WorldKit.Group("Creatures (roaming)"), new Vector3(2, 0, -48), 0, 2, 10f);
            WorldKit.SaveScene(Scene);
            Debug.Log("LKTEST temple built");
        }

        // ---------------- helpers ----------------
        static float Flat(float x, float z) => 0;

        static void Rest(Transform gameplay, Material stone, string name, Vector3 p, float yaw)
        {
            var g = WorldKit.Group("Resting place " + name, gameplay); g.position = p;
            var col = g.gameObject.AddComponent<BoxCollider>(); col.size = new Vector3(5, 3, 5); col.center = Vector3.up;
            var cp = g.gameObject.AddComponent<Checkpoint>(); cp.displayName = name;
            WorldKit.StoneBlock("Offering stone", g, p + Vector3.up * .45f, Quaternion.Euler(0, yaw, 0), new Vector3(1.2f, .9f, .9f), stone, (int)p.z, true, .12f, .05f);
            WorldKit.Decal("Ward rune", WorldKit.GlyphDecal("Ward rune", Glyph.Star, new Color(1, .75f, .4f) * .2f), g, p + Vector3.up * .5f + Quaternion.Euler(0, yaw, 0) * Vector3.back * .46f, Quaternion.Euler(0, yaw, 0), .45f);
            cp.glowLight = WorldKit.PointLight("Rest glow", g, p + Vector3.up * 1.5f, new Color(1, .75f, .45f), 3f, 7);
            var sp = WorldKit.Group("Respawn", g); sp.position = p + Quaternion.Euler(0, yaw, 0) * Vector3.back * 2 + Vector3.up * .2f; sp.rotation = Quaternion.Euler(0, yaw + 180, 0);
            cp.respawnPoint = sp;
            WorldKit.MapMark(g, MapMarkerKind.Rest, "", p);
        }

        static void Brazier(Transform parent, Transform fx, Material bronze, Vector3 p)
        {
            WorldKit.Mesh("Brazier stand", WorldKit.Column(.12f, 1.1f, 6, false, 1), bronze, parent, p, Quaternion.identity, Vector3.one, true, true);
            WorldKit.Mesh("Brazier bowl", WorldKit.Cone(.45f, .35f, 14), bronze, parent, p + Vector3.up * 1.45f, Quaternion.Euler(180, 0, 0), Vector3.one, false);
            WorldKit.Fire(fx, p + Vector3.up * 1.2f, .45f);
            var l = WorldKit.PointLight("Brazier light", parent, p + Vector3.up * 1.8f, new Color(1f, .62f, .32f), 7, 14);
            l.gameObject.AddComponent<FlickerLight>().amount = .15f;
        }

        static void Clue(Transform gameplay, Material stone, string id, Glyph glyph, int order, Vector3 p, float yaw, string verse)
        {
            var slab = WorldKit.StoneBlock("Mural (" + id + ")", gameplay, p + Vector3.up * 1.6f, Quaternion.Euler(0, yaw, 0), new Vector3(2.4f, 3.2f, .45f), stone, 200 + order, true, .08f, .03f);
            Vector3 face = slab.transform.rotation * Vector3.back;
            var decal = WorldKit.Decal("Mural carving", WorldKit.GlyphDecal("Mural " + glyph, glyph, new Color(1f, .8f, .45f) * .6f, order), slab.transform, slab.transform.position + face * .24f + Vector3.up * .2f, Quaternion.LookRotation(-face), 1.5f);
            var clue = slab.AddComponent<ClueStone>();
            clue.clueId = id; clue.glyph = glyph; clue.order = order; clue.verse = verse; clue.carving = decal.GetComponent<Renderer>();
            clue.pendingObjective = "Find the murals of the old kings. They tell the order of the floor seals ({0}/{1})";
            clue.completeObjective = "Step on the seals of the Hall of Kings in the order the murals tell";
        }

        // ---------------- canyon approach ----------------
        static void BuildApproach(Transform world, Transform gameplay, Transform fx, Material blocks, Material mossy, Material rockMat, Random rng)
        {
            var g = WorldKit.Group("Canyon trail", world);
            // Toppled guardian statues and broken columns line the trail.
            for (int i = 0; i < 8; i++)
            {
                float side = i % 2 == 0 ? -1 : 1, z = -112 + i * 4.5f;
                Vector3 p = G(side * 9, z);
                bool broken = i % 3 != 0;
                WorldKit.Mesh("Trail column", WorldKit.Column(.7f, broken ? 2.5f + (float)rng.NextDouble() * 3 : 7, 14, broken, 300 + i), i % 2 == 0 ? mossy : blocks, g, p - Vector3.up * .2f, Quaternion.identity, Vector3.one, true, true);
            }
            WorldKit.Mesh("Fallen column", WorldKit.Column(.7f, 6, 14, true, 320), blocks, g, G(-6, -98, .7f), Quaternion.Euler(0, 30, 88), Vector3.one, true, true);
            for (int i = 0; i < 40; i++)
            {
                float x = (float)(rng.NextDouble() * 100 - 50), z = (float)(rng.NextDouble() * 60 - 140);
                if (Mathf.Abs(x) < 6 || Ellipse(x, z) > .95f) continue;
                WorldKit.Mesh("Boulder", WorldKit.Rock(600 + i % 20, .35f, .3f), rockMat, g, G(x, z, -.3f), Quaternion.Euler(0, rng.Next(360), 0), Vector3.one * (.8f + (float)rng.NextDouble() * 3), true);
            }
            Rest(gameplay, blocks, "Canyon Shrine", G(4, -96), -90);
            var note = WorldKit.Marker<BoxCollider>("Temple in sight", gameplay, G(0, -86, 2)); note.size = new Vector3(30, 6, 6);
            var ot = note.gameObject.AddComponent<ObjectiveTrigger>();
            ot.objective = "Find a way through the temple's inner gate"; ot.notice = "The Lost Temple"; ot.skipIfFlag = "sun-disc";
        }

        // ---------------- court of the sun ----------------
        static Transform BuildCourt(Transform world, Transform gameplay, Transform fx, Material blocks, Material dressed, Material bronze, Material mirrorMat, Color accent)
        {
            var g = WorldKit.Group("Court of the Sun", world);
            var play = WorldKit.Group("Sun puzzle", gameplay);
            // Outer walls with a ruined south entrance.
            WorldKit.WallRun("Court wall", g, new Vector3(-32, 0, -72), new Vector3(-5, 0, -72), 7, 2.2f, blocks, Flat, 1, .35f, 3);
            WorldKit.WallRun("Court wall", g, new Vector3(5, 0, -72), new Vector3(32, 0, -72), 7, 2.2f, blocks, Flat, 2, .35f, 3);
            WorldKit.WallRun("Court wall", g, new Vector3(-32, 0, -72), new Vector3(-32, 0, -18), 8, 2.2f, blocks, Flat, 3, .25f, 3);
            WorldKit.WallRun("Court wall", g, new Vector3(32, 0, -72), new Vector3(32, 0, -18), 8, 2.2f, blocks, Flat, 4, .25f, 3);
            WorldKit.WallRun("Temple facade", g, new Vector3(-32, 0, -18), new Vector3(-4.6f, 0, -18), 12, 3, blocks, Flat, 5, .05f, 3);
            WorldKit.WallRun("Temple facade", g, new Vector3(4.6f, 0, -18), new Vector3(32, 0, -18), 12, 3, blocks, Flat, 6, .05f, 3);
            // Great gate: jambs, lintel and a stone door that sinks when the sun-disc is lit.
            WorldKit.StoneBlock("Gate jamb", g, new Vector3(-4, 5, -18), Quaternion.identity, new Vector3(2.2f, 10, 3.6f), dressed, 1);
            WorldKit.StoneBlock("Gate jamb", g, new Vector3(4, 5, -18), Quaternion.identity, new Vector3(2.2f, 10, 3.6f), dressed, 2);
            WorldKit.StoneBlock("Gate lintel", g, new Vector3(0, 10.8f, -18), Quaternion.identity, new Vector3(11, 1.8f, 4), dressed, 3);
            var door = WorldKit.StoneBlock("Inner gate", play, new Vector3(0, 4.5f, -18), Quaternion.identity, new Vector3(6, 9, 1), dressed, 4, true, .05f, .02f);
            var md = door.AddComponent<MechanismDoor>(); md.openOffset = new Vector3(0, -9.3f, 0); md.openSpeed = 1.5f; md.requiredPower = 99;
            md.openedObjective = "Cross the Colonnade of Trials. Read the kings' murals on the way.";
            md.openedNotice = "The inner gate sinks into the earth";
            WorldKit.Decal("Gate sun", WorldKit.GlyphDecal("Gate sun", Glyph.Sun, accent * .3f, 0, .2f), door.transform, new Vector3(0, 6, -18.53f), Quaternion.LookRotation(Vector3.forward), 2.4f);
            // Broad steps rise towards the gate: solid blocks from the floor up, the lowest and widest furthest from the gate.
            for (int i = 0; i < 3; i++)
            {
                float h = .3f * (i + 1);
                WorldKit.StoneBlock("Court step", g, new Vector3(0, h * .5f, -23.2f + i * .9f), Quaternion.identity, new Vector3(16 - i * 2, h, 1), dressed, 10 + i, true, .03f, .01f);
            }

            // The sun lens: light pours through a crack in the east wall onto a bronze lens.
            Vector3 lens = new Vector3(-24, 1.6f, -40);
            WorldKit.Mesh("Lens pillar", WorldKit.Column(.55f, 1.3f, 12, false, 40), dressed, g, lens + Vector3.down * 1.6f, Quaternion.identity, Vector3.one, true, true);
            WorldKit.Mesh("Lens ring", WorldKit.Disc(.55f, 24), bronze, g, lens + Vector3.left * .05f, Quaternion.Euler(0, 0, 90), Vector3.one, false);
            var emitterGo = new GameObject("Sunbeam"); emitterGo.transform.SetParent(play, false); emitterGo.transform.position = lens + Vector3.right * .2f; emitterGo.transform.rotation = Quaternion.LookRotation(Vector3.right);
            var line = emitterGo.AddComponent<LineRenderer>(); line.widthMultiplier = .16f; line.numCapVertices = 4;
            line.sharedMaterial = WorldKit.Particle("Sunbeam", new Color(1f, .85f, .5f, .9f), true); line.shadowCastingMode = ShadowCastingMode.Off;
            line.colorGradient = new Gradient { colorKeys = new[] { new GradientColorKey(new Color(1f, .9f, .65f), 0), new GradientColorKey(new Color(1f, .75f, .4f), 1) }, alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.85f, 1) } };
            var emitter = emitterGo.AddComponent<BeamEmitter>();
            emitter.impactLight = WorldKit.PointLight("Beam impact", play, lens, new Color(1f, .8f, .5f), 6, 6);
            WorldKit.DustMotes(fx, lens + new Vector3(-4, 3, 0), new Vector3(6, 6, 2), new Color(1, .9f, .7f, .7f), 50);

            // Three mirrors. Solution yaws: 225, 315, 45 (degrees of the mirror's face normal).
            var mirrors = new List<BeamMirror>();
            void Mirror(string name, Vector3 at, float startYaw)
            {
                var root = WorldKit.Group("Mirror " + name, play); root.position = at;
                WorldKit.Mesh("Mirror base", WorldKit.Column(.75f, .5f, 10, false, 50), dressed, root, at, Quaternion.identity, Vector3.one, true, true);
                var pivot = WorldKit.Group("Pivot", root); pivot.position = at + Vector3.up * .5f; pivot.rotation = Quaternion.Euler(0, startYaw, 0);
                WorldKit.StoneBlock("Mirror frame", pivot, at + Vector3.up * 1.7f + pivot.forward * -.08f, pivot.rotation, new Vector3(1.7f, 2.2f, .14f), bronze, 1, false);
                var face = WorldKit.StoneBlock("Mirror face", pivot, at + Vector3.up * 1.7f, pivot.rotation, new Vector3(1.4f, 1.9f, .06f), mirrorMat, 2, true, .01f, 0);
                WorldKit.Mesh("Mirror post", WorldKit.Column(.08f, 1.2f, 6, false, 1), bronze, pivot, at + Vector3.up * .5f + pivot.forward * -.2f, Quaternion.identity, Vector3.one, false);
                var m = root.gameObject.AddComponent<BeamMirror>(); m.pivot = pivot; m.reflective = face.GetComponent<Collider>();
                var trig = root.gameObject.AddComponent<SphereCollider>(); trig.isTrigger = true; trig.radius = 1.6f; trig.center = Vector3.up;
                mirrors.Add(m);
            }
            Mirror("east", new Vector3(14, 0, -40), 315);
            Mirror("south", new Vector3(14, 0, -60), 135);
            Mirror("west", new Vector3(0, 0, -60), 270);

            // The sun-disc altar before the gate.
            var altar = WorldKit.Group("Sun-disc altar", play); altar.position = new Vector3(0, 0, -25);
            WorldKit.StoneBlock("Altar", g, new Vector3(0, .6f, -25), Quaternion.identity, new Vector3(2.2f, 1.2f, 1.2f), dressed, 60, true);
            var disc = WorldKit.Mesh("Sun disc", WorldKit.Disc(.8f, 32), WorldKit.Glowing("Sun disc", accent, 0), altar, new Vector3(0, 1.75f, -25.3f), Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 0, 0), Vector3.one, false);
            disc.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.back);
            disc.transform.rotation = Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(90, 0, 0);
            var target = WorldKit.StoneBlock("Disc stone", altar, new Vector3(0, 1.75f, -25), Quaternion.identity, new Vector3(1.8f, 1.1f, .5f), bronze, 61, true);
            var recv = altar.gameObject.AddComponent<BeamReceiver>(); recv.receiverId = "sun-disc"; recv.disc = disc.GetComponent<Renderer>(); recv.color = accent;
            recv.glow = WorldKit.PointLight("Disc glow", altar, new Vector3(0, 2.2f, -26), accent, 8, 12);
            recv.targets = new MonoBehaviour[] { md };

            for (int side = -1; side <= 1; side += 2) Brazier(g, fx, bronze, new Vector3(side * 7, 0, -24));
            Clue(gameplay, dressed, "court", Glyph.Star, 1, new Vector3(-30.6f, 0, -30), 90, "First, the star that led the kings across the sand.");
            Rest(gameplay, dressed, "Court of the Sun", new Vector3(-8, 0, -66), 0);
            var note = WorldKit.Marker<BoxCollider>("Court entry", gameplay, new Vector3(0, 2, -68)); note.size = new Vector3(14, 6, 4);
            var ot = note.gameObject.AddComponent<ObjectiveTrigger>();
            ot.objective = "Guide the sunlight to the sun-disc before the inner gate"; ot.skipIfFlag = "sun-disc";
            return g;
        }

        // ---------------- colonnade ----------------
        static void BuildColonnade(Transform world, Transform gameplay, Transform fx, Material blocks, Material dressed, Material wood, Material iron, Random rng)
        {
            var g = WorldKit.Group("Colonnade of Trials", world);
            var play = WorldKit.Group("Colonnade traps", gameplay);
            WorldKit.WallRun("Colonnade wall", g, new Vector3(-6, 0, -18), new Vector3(-6, 0, 62), 9, 2, blocks, Flat, 20, .2f, 3);
            WorldKit.WallRun("Colonnade wall", g, new Vector3(6, 0, -18), new Vector3(6, 0, 62), 9, 2, blocks, Flat, 21, .2f, 3);
            for (float z = -12; z < 62; z += 7)
            {
                if (z > 18 && z < 36) continue;
                for (int side = -1; side <= 1; side += 2)
                    WorldKit.Mesh("Colonnade column", WorldKit.Column(.55f, 8, 16, (int)z % 3 == 0 && side > 0, (int)z + side), dressed, g, new Vector3(side * 4.3f, 0, z), Quaternion.identity, Vector3.one, true, true);
                WorldKit.StoneBlock("Architrave", g, new Vector3(0, 8.4f, z), Quaternion.identity, new Vector3(10, .8f, 1), blocks, (int)z, false);
            }

            // 1. Fire vents: jets of flame cross the lane in a rhythm.
            float[] fz = { -6, 0, 6 };
            for (int i = 0; i < fz.Length; i++)
            {
                var vent = WorldKit.Group("Fire vent", play); vent.position = new Vector3(0, 0, fz[i]);
                WorldKit.StoneBlock("Vent grate", g, new Vector3(0, .02f, fz[i]), Quaternion.identity, new Vector3(8.4f, .1f, 1.3f), iron, 70 + i, false);
                var flames = WorldKit.Particles("Flame jet", vent, vent.position, WorldKit.Particle("Flame jet", new Color(1f, .55f, .2f, .9f), true), ps =>
                {
                    var m = ps.main; m.playOnAwake = false; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .6f); m.startSpeed = new ParticleSystem.MinMaxCurve(5, 8); m.startSize = new ParticleSystem.MinMaxCurve(.5f, 1.1f); m.maxParticles = 600;
                    var e = ps.emission; e.rateOverTime = 260;
                    var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(8, .1f, 1); s.rotation = new Vector3(-90, 0, 0);
                    var c = ps.colorOverLifetime; c.enabled = true; c.color = new Gradient { colorKeys = new[] { new GradientColorKey(new Color(1, .9f, .5f), 0), new GradientColorKey(new Color(1, .35f, .1f), .5f), new GradientColorKey(new Color(.3f, .1f, .05f), 1) }, alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0, 1) } };
                    var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .6f, 1, 1.4f));
                });
                var col = vent.gameObject.AddComponent<BoxCollider>(); col.isTrigger = true; col.center = new Vector3(0, 1.4f, 0); col.size = new Vector3(8.4f, 2.8f, 1.2f);
                var hz = vent.gameObject.AddComponent<Hazard>(); hz.push = 5;
                var th = vent.gameObject.AddComponent<TimedHazard>(); th.period = 3f; th.activeTime = 1.2f; th.phase = i * 1f; th.effect = flames; th.hazard = hz; th.sound = Sfx.TrapWhoosh;
                var light = WorldKit.PointLight("Vent glow", vent, vent.position + Vector3.up * 1.5f, new Color(1f, .55f, .25f), 4, 8);
                light.gameObject.AddComponent<FlickerLight>().amount = .4f;
            }
            Clue(gameplay, dressed, "vents", Glyph.Eye, 2, new Vector3(-4.9f, 0, 12), 90, "Second, the eye that watches over the sleeping kings.");
            Rest(gameplay, dressed, "Burnt Steps", new Vector3(2.5f, 0, 15), -90);

            // 2. The broken floor: tiles over a pit.
            float[] tz = { 22.6f, 27f, 31.4f }, tx = { -1.5f, 1.4f, -.4f };
            for (int i = 0; i < 3; i++)
            {
                var tile = WorldKit.StoneBlock("Loose tile", play, new Vector3(tx[i], -.4f, tz[i]), Quaternion.Euler(0, i * 9, 0), new Vector3(3.4f, .8f, 3.4f), dressed, 80 + i, true, .05f, .03f);
                var cp = tile.AddComponent<CrumblingPlatform>(); cp.warningTime = 2.4f; cp.respawnTime = 3f;
            }
            for (int side = -1; side <= 1; side += 2)
                WorldKit.StoneBlock("Pit edge", g, new Vector3(side * 5.6f, -6, 27), Quaternion.identity, new Vector3(1.2f, 12, 15), blocks, 90 + side, true);
            Clue(gameplay, dressed, "pit", Glyph.Flame, 3, new Vector3(4.9f, 0, 39), -90, "Third, the flame that the priests never let die.");
            Rest(gameplay, dressed, "Far Side", new Vector3(-2.5f, 0, 38), 90);

            // 3. Swinging logs.
            float[] lz = { 44, 49.5f, 55 };
            for (int i = 0; i < lz.Length; i++)
            {
                var pivot = WorldKit.Group("Swinging log", play); pivot.position = new Vector3(0, 8, lz[i]);
                WorldKit.StoneBlock("Log rope", pivot, pivot.position + Vector3.down * 2.8f, Quaternion.identity, new Vector3(.07f, 5.6f, .07f), wood, i, false);
                // A solid, capped log (the old open tube looked hollow from one side).
                WorldKit.Mesh("Log", Resources.GetBuiltinResource<Mesh>("Cylinder.fbx"), wood, pivot, pivot.position + Vector3.down * 6.2f, Quaternion.Euler(0, 0, 90), new Vector3(1, 1.75f, 1), false);
                var col = pivot.gameObject.AddComponent<BoxCollider>(); col.isTrigger = true; col.center = new Vector3(0, -6.2f, 0); col.size = new Vector3(3.6f, 1.1f, 1.1f);
                var rb = pivot.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
                var sw = pivot.gameObject.AddComponent<SwingingObstacle>(); sw.swingAxis = Vector3.right; sw.angle = 50; sw.frequency = .38f; sw.phase = i * .3f; sw.knockback = 10;
            }
            Clue(gameplay, dressed, "logs", Glyph.Sun, 4, new Vector3(-4.9f, 0, 59), 90, "Last the sun, and the kings shall give back the dawn.");
            var note = WorldKit.Marker<BoxCollider>("Colonnade entry", gameplay, new Vector3(0, 2, -14)); note.size = new Vector3(10, 6, 3);
            var ot = note.gameObject.AddComponent<ObjectiveTrigger>(); ot.objective = "@clues";
        }

        // ---------------- hall of kings ----------------
        static void BuildHall(Transform world, Transform gameplay, Transform fx, Material blocks, Material dressed, Material bronze, Color accent, Random rng)
        {
            var g = WorldKit.Group("Hall of Kings", world);
            var play = WorldKit.Group("Kings' seals", gameplay);
            WorldKit.WallRun("Hall wall", g, new Vector3(-20, 0, 62), new Vector3(-3.5f, 0, 62), 12, 2.4f, blocks, Flat, 30, .1f, 3);
            WorldKit.WallRun("Hall wall", g, new Vector3(3.5f, 0, 62), new Vector3(20, 0, 62), 12, 2.4f, blocks, Flat, 31, .1f, 3);
            WorldKit.WallRun("Hall wall", g, new Vector3(-20, 0, 62), new Vector3(-20, 0, 104), 12, 2.4f, blocks, Flat, 32, .15f, 3);
            WorldKit.WallRun("Hall wall", g, new Vector3(20, 0, 62), new Vector3(20, 0, 104), 12, 2.4f, blocks, Flat, 33, .15f, 3);
            WorldKit.WallRun("Hall wall", g, new Vector3(-20, 0, 104), new Vector3(20, 0, 104), 14, 2.4f, blocks, Flat, 34, .05f, 3);
            // Statues of the kings (broken columns as stand-ins for their weathered forms) line the walls.
            for (int i = 0; i < 6; i++)
            {
                float side = i % 2 == 0 ? -1 : 1, z = 70 + (i / 2) * 11;
                WorldKit.StoneBlock("King plinth", g, new Vector3(side * 17, .6f, z), Quaternion.identity, new Vector3(2.4f, 1.2f, 2.4f), dressed, 100 + i);
                WorldKit.Mesh("King column", WorldKit.Column(.7f, 6 + i % 3, 16, i % 2 == 1, 110 + i), blocks, g, new Vector3(side * 17, 1.2f, z), Quaternion.identity, Vector3.one, true, true);
                Brazier(g, fx, bronze, new Vector3(side * 13.5f, 0, z));
            }

            // Six floor seals: two rows of three.
            var puzzle = WorldKit.Group("Seal puzzle", play).gameObject.AddComponent<SequencePuzzle>();
            puzzle.puzzleId = "seals"; puzzle.wrongHurts = true;
            var glyphs = new[] { Glyph.Moon, Glyph.Sun, Glyph.Eye, Glyph.Flame, Glyph.Star, Glyph.Mountain };
            var nodes = new Dictionary<Glyph, SequenceNode>();
            for (int i = 0; i < 6; i++)
            {
                float x = (i % 3 - 1) * 6.5f, z = i < 3 ? 76 : 85;
                var seal = WorldKit.Group("Seal " + glyphs[i], play); seal.position = new Vector3(x, 0, z);
                WorldKit.StoneBlock("Seal slab", g, new Vector3(x, .06f, z), Quaternion.identity, new Vector3(3.4f, .14f, 3.4f), dressed, 120 + i, true, .03f, .01f);
                var decal = WorldKit.Decal("Seal glyph", WorldKit.GlyphDecal("Seal " + glyphs[i], glyphs[i], accent * .3f, 0, .3f), seal, new Vector3(x, .15f, z), Quaternion.LookRotation(Vector3.down), 2.4f);
                var col = seal.gameObject.AddComponent<BoxCollider>(); col.isTrigger = true; col.center = Vector3.up * .6f; col.size = new Vector3(2.6f, 1.2f, 2.6f);
                var node = seal.gameObject.AddComponent<SequenceNode>();
                node.glyph = glyphs[i]; node.puzzle = puzzle; node.activatedByStepping = true; node.runeRenderer = decal.GetComponent<Renderer>();
                node.runeLight = WorldKit.PointLight("Seal light", seal, new Vector3(x, 1.2f, z), accent, 5, 7);
                nodes[glyphs[i]] = node;
            }
            puzzle.solution = new[] { nodes[Glyph.Star], nodes[Glyph.Eye], nodes[Glyph.Flame], nodes[Glyph.Sun] };

            // The crystal rises from the throne dais.
            var dais = new Vector3(0, 0, 97);
            for (int i = 0; i < 3; i++)
                WorldKit.StoneBlock("Dais step", g, dais + new Vector3(0, .2f + i * .4f, -i * .6f), Quaternion.identity, new Vector3(9 - i * 2, .4f, 6 - i * 1.4f), dressed, 130 + i, true, .03f, .01f);
            var shrineGo = WorldKit.Group("Crystal shrine", play); shrineGo.position = dais + Vector3.up * 2.1f;
            WorldKit.Mesh("Pedestal", WorldKit.Column(.55f, 1f, 8, false, 3), dressed, shrineGo, dais + Vector3.up * 1.2f, Quaternion.identity, Vector3.one, true, true);
            var crystalT = WorldKit.Group("Crystal", shrineGo); crystalT.localPosition = new Vector3(0, .9f, 0);
            var cmat = WorldKit.CrystalMaterial("Crystal of Dawn", accent);
            WorldKit.Mesh("Crystal body", WorldKit.CrystalMesh(.3f, 1.5f), cmat, crystalT, crystalT.position, Quaternion.identity, Vector3.one, false);
            WorldKit.Mesh("Crystal shard", WorldKit.CrystalMesh(.12f, .6f), cmat, crystalT, crystalT.position + new Vector3(.3f, -.3f, .05f), Quaternion.Euler(0, 0, -25), Vector3.one, false);
            WorldKit.Mesh("Crystal shard", WorldKit.CrystalMesh(.1f, .5f), cmat, crystalT, crystalT.position + new Vector3(-.26f, -.35f, -.1f), Quaternion.Euler(10, 0, 30), Vector3.one, false);
            var shrine = shrineGo.gameObject.AddComponent<CrystalShrine>();
            shrine.crystal = crystalT; shrine.color = accent;
            shrine.crystalLight = WorldKit.PointLight("Crystal light", shrineGo, crystalT.position + Vector3.up * .5f, accent, 8, 18, true);
            var scol = shrineGo.gameObject.AddComponent<SphereCollider>(); scol.isTrigger = true; scol.radius = 2.5f;
            // Black crows nest on the throne of the kings and defend the crystal.
            CreatureKit.Guardians(play, dais, 0, 3, shrine, 7f);
            var shaft = new GameObject("Dawn shaft").AddComponent<Light>(); shaft.transform.SetParent(g, false);
            shaft.type = LightType.Spot; shaft.transform.position = dais + Vector3.up * 24; shaft.transform.rotation = Quaternion.Euler(90, 0, 0);
            shaft.spotAngle = 26; shaft.range = 34; shaft.intensity = 300; shaft.color = new Color(1f, .85f, .6f); shaft.shadows = LightShadows.Soft;

            puzzle.onSolved = new MonoBehaviour[] { shrine };
            puzzle.focusPoint = WorldKit.Group("Throne focus", play); puzzle.focusPoint.position = dais + Vector3.up * 2;
            puzzle.solvedObjective = "Take the Crystal of Dawn from the throne of the kings";
            puzzle.solvedNotice = "The kings remember. The dawn rises.";
            Rest(gameplay, dressed, "Kings' Threshold", new Vector3(-8, 0, 66), 90);
            var note = WorldKit.Marker<BoxCollider>("Hall entry", gameplay, new Vector3(0, 2, 65)); note.size = new Vector3(8, 6, 3);
            var ot = note.gameObject.AddComponent<ObjectiveTrigger>(); ot.objective = "@clues"; ot.notice = "The Hall of Kings"; ot.skipIfFlag = "seals";
        }

        // ---------------- boundary & vegetation ----------------
        static void Boundary(Transform gameplay)
        {
            var g = WorldKit.Group("Canyon edge (invisible)", gameplay);
            const int n = 80;
            for (int i = 0; i < n; i++)
            {
                float a0 = i / (float)n * Mathf.PI * 2, a1 = (i + 1) / (float)n * Mathf.PI * 2;
                Vector3 p0 = new Vector3(BasinCenter.x + Mathf.Cos(a0) * BasinRx * .97f, 0, BasinCenter.y + Mathf.Sin(a0) * BasinRz * .97f);
                Vector3 p1 = new Vector3(BasinCenter.x + Mathf.Cos(a1) * BasinRx * .97f, 0, BasinCenter.y + Mathf.Sin(a1) * BasinRz * .97f);
                Vector3 mid = (p0 + p1) * .5f; mid.y = Height(mid.x, mid.z) + 10;
                var c = WorldKit.Marker<BoxCollider>("Edge", g, mid);
                c.transform.rotation = Quaternion.LookRotation(p1 - p0); c.size = new Vector3(1, 40, (p1 - p0).magnitude + .5f);
            }
        }

        static void Vegetation(Terrain terrain, Transform world, Material rockMat, Random rng)
        {
            string[] species = { "Forest_TallBeech_A", "Forest_YoungAspen_A", "Forest_SilverBirch_A" };
            var protos = new List<TreePrototype>(); var scales = new List<float>();
            foreach (var sp in species)
            {
                var prefab = WorldKit.Load<GameObject>("Assets/Prefabs/BlenderForestTrees/" + sp + ".prefab"); if (!prefab) continue;
                var b = new Bounds(); bool any = false;
                foreach (var r in prefab.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                protos.Add(new TreePrototype { prefab = prefab }); scales.Add(11f / Mathf.Max(1, b.size.y));
            }
            var data = terrain.terrainData; data.treePrototypes = protos.ToArray();
            var list = new List<TreeInstance>();
            Vector2 oasis = new Vector2(-48, -60);
            for (int n = 0; n < 3000 && list.Count < 140; n++)
            {
                float x = (float)(rng.NextDouble() * 160 - 80), z = (float)(rng.NextDouble() * 250 - 135);
                if (InTemple(x, z) || Ellipse(x, z) > .86f || Mathf.Abs(x) < 7 && z < -70) continue;
                float near = S(30, 8, Vector2.Distance(new Vector2(x, z), oasis));
                if (rng.NextDouble() > .08 + near * .8) continue;
                int idx = rng.Next(protos.Count);
                float s = scales[idx] * (.7f + (float)rng.NextDouble() * .5f);
                list.Add(new TreeInstance { position = new Vector3((x + 250) / 500f, (Height(x, z) + 45) / 160f, (z + 300) / 600f), prototypeIndex = idx, widthScale = s, heightScale = s, rotation = (float)rng.NextDouble() * 6.28f, color = Color.white, lightmapColor = Color.white });
            }
            data.SetTreeInstances(list.ToArray(), true);
            for (int i = 0; i < 70; i++)
            {
                float x = (float)(rng.NextDouble() * 150 - 75), z = (float)(rng.NextDouble() * 240 - 130);
                if (InTemple(x, z) || Ellipse(x, z) > .9f || (Mathf.Abs(x) < 8 && z < -70)) continue;
                WorldKit.Mesh("Desert boulder", WorldKit.Rock(650 + i % 25, .4f, .35f), rockMat, world, G(x, z, -.4f), Quaternion.Euler(0, rng.Next(360), 0), Vector3.one * (1 + (float)rng.NextDouble() * 3.5f), true);
            }
            // Fallen masonry scattered around the temple.
            var blocks = WorldKit.Load<Material>("Assets/LostKingdomGenerated/Materials/Temple blocks.mat");
            for (int i = 0; i < 40; i++)
            {
                float x = (float)(rng.NextDouble() * 76 - 38), z = (float)(rng.NextDouble() * 180 - 76);
                bool lane = Mathf.Abs(x) < 7 || (z > 60 && z < 106 && Mathf.Abs(x) < 21) || (z > -74 && z < -16 && Mathf.Abs(x) < 31);
                if (lane) continue;
                WorldKit.StoneBlock("Fallen block", world, new Vector3(x, .45f, z), Quaternion.Euler(rng.Next(-10, 10), rng.Next(360), rng.Next(-10, 10)), new Vector3(1.8f, .9f, 1.2f) * (.7f + (float)rng.NextDouble() * .8f), blocks, 400 + i);
            }
        }
    }
}
