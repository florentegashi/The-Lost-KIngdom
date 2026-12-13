using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = System.Random;

namespace LostKingdom.EditorTools
{
    /// <summary>
    /// Builds the title scene: the kingdom seen from afar (castle on its hill, the town below, the Mystic Forest,
    /// the mountain of the Ancient Cave and the Lost Temple), lit for both its golden age and its cursed night.
    /// The same vista stages the intro story and the ending.
    /// </summary>
    public static class MainMenuBuilder
    {
        const string Scene = "MainMenu";
        const string Trees = "Assets/Prefabs/BlenderForestTrees/Forest_";
        const float HillTop = 38f;
        static readonly Vector2 ForestAt = new Vector2(-270, 170), CaveAt = new Vector2(265, 205), TempleAt = new Vector2(20, 430);

        static float S(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

/// <summary>The road from the town up to the castle gate.</summary>
        public static float RoadX(float z) => Mathf.Sin(z / 60f) * 12 * S(-32, -75, z);

        public static float Height(float x, float z)
        {
            float r = new Vector2(x, z).magnitude;
            float h = 4 + WorldKit.Fbm2(x / 160f + 20, z / 160f + 20, 4) * 22;
            // Castle hill with a flat crown and steep flanks.
            h = Mathf.Lerp(h, HillTop, S(110, 46, r));
            // Cave mountain to the north-east.
            float dm = Vector2.Distance(new Vector2(x, z), new Vector2(330, 290));
            float ridged = 1 - Mathf.Abs(WorldKit.Fbm2(x / 70f, z / 70f, 4) * 2 - 1);
            float mountain = Mathf.Pow(S(260, 20, dm), 1.4f);
            h += mountain * (110 + ridged * 70) + mountain * WorldKit.Fbm2(x / 22f + 3, z / 22f + 3, 4) * 26;
            // Temple plateau to the north.
            h = Mathf.Lerp(h, 30, S(95, 55, Vector2.Distance(new Vector2(x, z), TempleAt)));
            // Distant ranges close the horizon: broken ridgelines, not a wall.
            float far = S(520, 980, r + WorldKit.Fbm2(x / 220f, z / 220f, 3) * 160);
            float peaks = 1 - Mathf.Abs(WorldKit.Fbm2(x / 130f + 7, z / 130f + 7, 5) * 2 - 1);
            h += far * far * (60 + peaks * peaks * 170);
            return h;
        }

        [MenuItem("The Lost Kingdom/Build/Main Menu")]
        public static void Build()
        {
            WorldKit.EnsureFolders();
            WorldKit.NewScene();
            var rng = new Random(77);

            var sandWall = WorldKit.Surface("large_sandstone_blocks_01", 4f);
            var sand = WorldKit.Surface("sandstone_cracks", 3f);
            var rockMat = WorldKit.Surface("rock_face_03", 8f, null, "Mountain rock");
            var caveDark = WorldKit.Plain("Cave darkness", new Color(.01f, .01f, .012f), 0);

            // ---------------- terrain ----------------
            var layers = new[]
            {
                WorldKit.TerrainLayerFor("forrest_ground_01", 6), WorldKit.TerrainLayerFor("grass_path_2", 5),
                WorldKit.TerrainLayerFor("rock_face_03", 14), WorldKit.TerrainLayerFor("rocky_terrain_02", 6), WorldKit.TerrainLayerFor("sandstone_cracks", 8),
            };
            var terrain = WorldKit.CreateTerrain(new WorldKit.TerrainSpec
            {
                name = "Kingdom terrain", size = new Vector3(2000, 520, 2000), position = new Vector3(-1000, -10, -1000), resolution = 1025, alphaResolution = 1024,
                height = Height, layers = layers,
                splat = (x, z, h, slope) =>
                {
                    float n = WorldKit.Fbm2(x / 40f, z / 40f, 3);
                    float cliff = S(26, 38, slope); float scree = S(16, 26, slope) * (1 - cliff);
                    float desert = S(120, 60, Vector2.Distance(new Vector2(x, z), TempleAt));
                    float road = S(4.5f, 2, Mathf.Abs(x - RoadX(z))) * (z < -32 ? 1 : 0);
                    float rest = Mathf.Max(0, 1 - cliff - scree - road);
                    float high = S(60, 110, h) * (1 - cliff);
                    rest *= 1 - high;
                    return new[] { rest * (1 - desert) * (.6f + n * .4f), road + rest * n * .25f, cliff + high * .5f, scree + high * .5f, rest * desert };
                }
            });
            var data = terrain.terrainData;

            var world = WorldKit.Group("Kingdom");
            var diorama = world.gameObject.AddComponent<KingdomDiorama>();

            // ---------------- castle ----------------
            var pal = KingdomArchitecture.Materials();
            var castle = WorldKit.Group("Castle", world); castle.position = new Vector3(0, HillTop, 0);
            var windows = new List<GameObject>(); var smoke = new List<ParticleSystem>();
            Vector3 Y = Vector3.up * HillTop;
            float FlatTop(float x, float z) => HillTop;
            const int sides = 8; const float ringR = 34, wallH = 11, towerR = 4.4f;
            Vector3 Corner(int i) { float a = (i + .5f) / sides * Mathf.PI * 2; return Y + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * ringR; }
            for (int i = 0; i < sides; i++)
            {
                Vector3 p0 = Corner(i), p1 = Corner(i + 1), mid = (p0 + p1) * .5f, dir = (p1 - p0).normalized;
                Vector3 outward = mid - Y; outward.y = 0; outward.Normalize();
                Vector3 a = p0 + dir * towerR * .7f, b = p1 - dir * towerR * .7f;
                if (i == 5)
                {
                    // The gatehouse faces the town and the road to the south.
                    KingdomArchitecture.CurtainWall(castle, a, mid - dir * 5.6f, wallH, 3, outward, pal, i * 10);
                    KingdomArchitecture.CurtainWall(castle, mid + dir * 5.6f, b, wallH, 3, outward, pal, i * 10 + 5);
                    KingdomArchitecture.Gatehouse(castle, mid, outward, wallH, pal, windows);
                }
                else KingdomArchitecture.CurtainWall(castle, a, b, wallH, 3, outward, pal, i * 10);
                KingdomArchitecture.RoundTower(castle, p0, towerR, wallH + 6 + (i % 3) * 1.5f, pal, windows, i, true, 9 + (i % 2) * 2.5f, i % 2 == 0);
            }
            // The keep: a square donjon with corner turrets, crowned by the high tower that holds the crystals.
            Vector3 keepAt = Y + new Vector3(0, 0, 6);
            KingdomArchitecture.Keep(castle, keepAt, 16, 30, pal, windows);
            KingdomArchitecture.RoundTower(castle, keepAt + Vector3.up * 30, 5.2f, 23, pal, windows, 30, true, 14, true);
            Vector3 anchor = keepAt + Vector3.up * (30 + 23 + 14 + 7);
            var anchorT = WorldKit.Group("Crystal anchor", castle); anchorT.position = anchor;
            KingdomArchitecture.Hall(castle, Y + new Vector3(16, 0, -3), 90, 22, 10, 11, pal, windows, 3);
            KingdomArchitecture.Hall(castle, Y + new Vector3(-17, 0, -1), 90, 15, 8, 9, pal, windows, 4, true);
            var inner = new Random(9);
            foreach (var x in new[] { -15f, 14f })
                KingdomArchitecture.House(castle, Y + new Vector3(x, 0, 21), 180, FlatTop, pal, windows, inner, 900 + (int)x, smoke);
            // Courtyard well.
            WorldKit.Mesh("Well", KingdomArchitecture.Cylinder(1.3f, 1.3f, 1.1f, 20), pal.stone, castle, Y + new Vector3(0, 0, -12), Quaternion.identity, Vector3.one, false);
            WorldKit.Mesh("Well roof", KingdomArchitecture.ConeRoof(1.9f, 1.6f, 6), pal.shingle, castle, Y + new Vector3(0, 2.8f, -12), Quaternion.identity, Vector3.one, false);
            for (int k = -1; k <= 1; k += 2) KingdomArchitecture.Box("Well post", castle, Y + new Vector3(k * 1.1f, 1.5f, -12), Quaternion.identity, new Vector3(.18f, 3f, .18f), pal.timber);

            // ---------------- town ----------------
            // Houses line the road that winds down from the gate, two rows deep in the market quarter, with farms beyond.
            var town = WorldKit.Group("Town", world);
            var trng = new Random(11); var placed = new List<Vector2>(); int houses = 0;
            bool Free(Vector2 p, float gap) { foreach (var q in placed) if ((q - p).sqrMagnitude < gap * gap) return false; return true; }
            float Steep(Vector2 p) => data.GetSteepness((p.x + 1000) / data.size.x, (p.y + 1000) / data.size.z);
            for (float z = -58; z > -230; z -= 10.5f + (float)trng.NextDouble() * 3)
            {
                float rx = RoadX(z);
                var tangent = new Vector2(Mathf.Cos(z / 60f) * 12 / 60f, 1).normalized; var normal = new Vector2(tangent.y, -tangent.x);
                int rowsHere = z < -85 && z > -175 ? 2 : 1;
                for (int side = -1; side <= 1; side += 2)
                    for (int row = 0; row < rowsHere; row++)
                    {
                        if (trng.NextDouble() < .12) continue;
                        float off = 9.5f + row * 14 + (float)trng.NextDouble() * 2.5f;
                        var p = new Vector2(rx, z) + normal * side * off + tangent * ((float)trng.NextDouble() - .5f) * 3;
                        if (p.magnitude < 62 || Steep(p) > 22 || !Free(p, 11)) continue;
                        var face = -normal * side;
                        float yaw = Mathf.Atan2(face.x, face.y) * Mathf.Rad2Deg + ((float)trng.NextDouble() - .5f) * 6;
                        KingdomArchitecture.House(town, new Vector3(p.x, 0, p.y), yaw, Height, pal, windows, trng, 100 + houses, smoke);
                        placed.Add(p); houses++;
                    }
            }
            // Outlying farmsteads with fenced yards.
            for (int i = 0; i < 300 && houses < 58; i++)
            {
                float ang = (float)(trng.NextDouble() * Mathf.PI * .9 + Mathf.PI * 1.05), r = 150 + (float)trng.NextDouble() * 110;
                var p = new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r);
                if (Steep(p) > 16 || !Free(p, 30) || Mathf.Abs(p.x - RoadX(p.y)) < 12) continue;
                float yaw = (float)trng.NextDouble() * 360;
                KingdomArchitecture.House(town, new Vector3(p.x, 0, p.y), yaw, Height, pal, windows, trng, 100 + houses, smoke);
                var q = Quaternion.Euler(0, yaw, 0);
                Vector3 c = new Vector3(p.x, 0, p.y) + q * new Vector3(0, 0, 10);
                Vector3[] yard = { c + q * new Vector3(-9, 0, -6), c + q * new Vector3(9, 0, -6), c + q * new Vector3(9, 0, 8), c + q * new Vector3(-9, 0, 8) };
                for (int k = 0; k < 4; k++) if (k != 0) KingdomArchitecture.Fence(town, yard[k], yard[(k + 1) % 4], Height, pal);
                placed.Add(p); houses++;
            }
            Debug.Log("LKTEST menu houses " + houses);
            // A gravel road from the gate down through the town.
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                float dist = 0; Vector3 prev = Vector3.zero;
                for (float z = -33; z >= -262; z -= 1.5f)
                {
                    float cx = RoadX(z), dx = (RoadX(z - .5f) - RoadX(z + .5f));
                    var side = new Vector3(1, 0, dx).normalized;
                    var c = new Vector3(cx, 0, z); if (v.Count > 0) dist += Vector3.Distance(c, prev); prev = c;
                    float w = z > -70 ? 2.2f : 2.6f;
                    foreach (int e in new[] { -1, 1 })
                    {
                        var p = c + side * (w * e); p.y = Height(p.x, p.z) + .14f;
                        v.Add(p); uv.Add(new Vector2(e * w, dist));
                    }
                    int n = v.Count;
                    if (n >= 4) tri.AddRange(new[] { n - 4, n - 2, n - 3, n - 3, n - 2, n - 1 });
                }
                var road = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; road.SetVertices(v); road.SetUVs(0, uv); road.SetTriangles(tri, 0); road.RecalculateNormals();
                var nn = road.normals; if (nn[0].y < 0) { for (int i = 0; i < tri.Count; i += 3) { int t2 = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = t2; } road.SetTriangles(tri, 0); road.RecalculateNormals(); }
                var roadMat = WorldKit.Surface("rocky_terrain_02", 3f, new Color(1.45f, 1.32f, 1.12f), "Town road"); roadMat.SetFloat("_Smoothness", .12f);
                WorldKit.Mesh("Town road", WorldKit.SaveMesh(road, "TownRoad"), roadMat, world, Vector3.zero, Quaternion.identity, Vector3.one, false);
            }
            // The castle rises from living rock: outcrops break through the turf round the crown.
            var cragMat = WorldKit.Surface("mossy_rock", 4f, new Color(.78f, .8f, .78f), "Castle crag");
            var crag = WorldKit.Group("Castle crags", world);
            for (int k = 0; k < 16; k++)
            {
                if (trng.NextDouble() < .3) continue;
                float ang = k / 16f * Mathf.PI * 2 + (float)trng.NextDouble() * .2f;
                if (Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, -90)) < 16) continue;
                float rr = 40 + (float)trng.NextDouble() * 9, sc = 2.5f + (float)trng.NextDouble() * 4.5f;
                float x = Mathf.Cos(ang) * rr, z = Mathf.Sin(ang) * rr;
                WorldKit.Mesh("Crag", WorldKit.Rock(600 + k, .3f, .45f), cragMat, crag, new Vector3(x, Height(x, z) - sc * .5f, z), Quaternion.Euler((float)trng.NextDouble() * 30, (float)trng.NextDouble() * 360, 0), new Vector3(sc * 1.4f, sc, sc * 1.2f), false);
            }

            // ---------------- landmarks ----------------
            var landmarks = new Transform[3]; var beacons = new GameObject[3];
            Vector3 L(Vector2 p) => new Vector3(p.x, Height(p.x, p.y), p.y);
            landmarks[0] = WorldKit.Group("Mystic Forest", world); landmarks[0].position = L(ForestAt);
            landmarks[1] = WorldKit.Group("Ancient Cave", world); landmarks[1].position = L(CaveAt);
            landmarks[2] = WorldKit.Group("Lost Temple", world); landmarks[2].position = L(TempleAt);
            for (int i = 0; i < 3; i++)
            {
                var oak = WorldKit.Prefab(Trees + "AncientOak_A.prefab", landmarks[0], landmarks[0].position + new Vector3(i * 9 - 9, -.5f, (i % 2) * 7), Quaternion.Euler(0, i * 120, 0));
                if (oak) oak.transform.localScale = Vector3.one * (2.2f + i * .3f);
            }
            // Cave mouth: a ring of huge boulders around a dark opening in the mountain's flank.
            {
                var c = landmarks[1].position; Vector3 face = (new Vector3(0, 0, 0) - c); face.y = 0; face.Normalize();
                var rot = Quaternion.LookRotation(face);
                for (int k = 0; k < 9; k++)
                {
                    float a = Mathf.Lerp(-10, 190, k / 8f) * Mathf.Deg2Rad;
                    Vector3 p = c + rot * new Vector3(Mathf.Cos(a) * 14, Mathf.Sin(a) * 13 + 2, -2);
                    WorldKit.Mesh("Cave arch rock", WorldKit.Rock(400 + k, .35f, .2f), rockMat, landmarks[1], p, Quaternion.Euler(k * 37, k * 53, 0), Vector3.one * (7 + k % 3 * 2), false);
                }
                WorldKit.Mesh("Cave darkness", WorldKit.Disc(11, 32), caveDark, landmarks[1], c + Vector3.up * 8 + face * 1.5f, rot * Quaternion.Euler(-90, 0, 0), new Vector3(1, 1, 1.05f), false);
            }
            // Temple: four stepped tiers with a pillared shrine on top.
            {
                var c = landmarks[2].position;
                for (int t = 0; t < 4; t++)
                {
                    float s = 44 - t * 9;
                    WorldKit.StoneBlock("Temple tier", landmarks[2], c + Vector3.up * (t * 6 + 3), Quaternion.Euler(0, 8, 0), new Vector3(s, 6, s), sandWall, t, false, .3f, .08f);
                }
                for (int k = 0; k < 8; k++)
                {
                    float a = k / 8f * Mathf.PI * 2;
                    WorldKit.Mesh("Shrine pillar", WorldKit.Column(.8f, 8, 12, k % 3 == 1, k), sand, landmarks[2], c + Vector3.up * 24 + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 6, Quaternion.identity, Vector3.one, false);
                }
                WorldKit.StoneBlock("Shrine roof", landmarks[2], c + Vector3.up * 32.5f, Quaternion.Euler(0, 8, 0), new Vector3(15, 1.2f, 15), sand, 3, false);
            }
            for (int i = 0; i < 3; i++)
            {
                var accent = Levels.All[i].Accent;
                var beacon = WorldKit.Group("Beacon", landmarks[i]); beacon.position = landmarks[i].position;
                WorldKit.Mesh("Light pillar", WorldKit.Column(1.6f, 260, 4, false, 0), WorldKit.Particle("Beacon " + i, new Color(accent.r, accent.g, accent.b, .35f), true), beacon, beacon.position + Vector3.up * 4, Quaternion.identity, Vector3.one, false);
                var bl = WorldKit.PointLight("Beacon light", beacon, beacon.position + Vector3.up * 12, accent, 18, 90); bl.shadows = LightShadows.None;
                beacons[i] = beacon.gameObject;
            }

            // ---------------- crystals ----------------
            var crystals = new Transform[3]; var lights = new Light[3]; var trails = new ParticleSystem[3];
            for (int i = 0; i < 3; i++)
            {
                var accent = Levels.All[i].Accent;
                float a = (i / 3f * 360 + 90) * Mathf.Deg2Rad;
                var t = WorldKit.Group("Crystal " + (i + 1), world); t.position = anchor + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 5;
                WorldKit.Mesh("Crystal body", WorldKit.CrystalMesh(.9f, 4.4f), WorldKit.CrystalMaterial("Menu crystal " + i, accent), t, t.position, Quaternion.identity, Vector3.one, false);
                lights[i] = WorldKit.PointLight("Crystal light", t, t.position, accent, 6, 14);
                trails[i] = WorldKit.Particles("Trail", t, t.position, WorldKit.Particle("Crystal trail " + i, accent, true), ps =>
                {
                    var m = ps.main; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startLifetime = 1.6f; m.startSpeed = .5f; m.startSize = new ParticleSystem.MinMaxCurve(.6f, 1.6f); m.maxParticles = 400;
                    var e = ps.emission; e.rateOverTime = 0; e.rateOverDistance = 3;
                    var c = ps.colorOverLifetime; c.enabled = true; c.color = new Gradient { colorKeys = new[] { new GradientColorKey(accent, 0), new GradientColorKey(Color.white, 1) }, alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) } };
                });
                crystals[i] = t;
            }

            // The crystals fly during the story: they must not be static-batched.
            foreach (var t in crystals) foreach (var tr in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(tr.gameObject, 0);

            // ---------------- vegetation ----------------
            PlantTrees(terrain, rng, placed);

            // ---------------- light, sky, grading ----------------
            var sun = WorldKit.Sun(new Vector3(24, 60, 0), new Color(1f, .82f, .6f), 2.1f);
            var moonGo = new GameObject("Moon"); var moon = moonGo.AddComponent<Light>(); moon.type = LightType.Directional; moon.color = new Color(.55f, .65f, 1f); moon.intensity = .55f; moon.shadows = LightShadows.Soft; moonGo.transform.rotation = Quaternion.Euler(40, -120, 0);
            var sky = WorldKit.Sky("Kingdom sky", new Color(.6f, .55f, .5f), new Color(.38f, .33f, .27f), 1.1f, 1.05f, .05f);
            WorldKit.Atmosphere(sky, new Color(.68f, .72f, .76f), .0012f, new Color(.56f, .57f, .58f), new Color(.5f, .5f, .48f), new Color(.2f, .19f, .17f));
            var golden = WorldKit.GlobalVolume("Golden age grade", WorldKit.Profile("Kingdom golden", new WorldKit.Grade { exposure = .1f, contrast = 14, saturation = 6, bloom = .7f, bloomThreshold = 1f, vignette = .3f, temperature = 5, highlights = new Color(1.05f, 1f, .92f), depthOfField = false }));
            var cursed = WorldKit.GlobalVolume("Cursed grade", WorldKit.Profile("Kingdom cursed", new WorldKit.Grade { exposure = .35f, contrast = 18, saturation = -30, bloom = 1.1f, bloomThreshold = .8f, vignette = .42f, temperature = -25, tint = 10, shadows = new Color(.9f, .95f, 1.1f) }), 0);
            var storm = WorldKit.Particles("Curse storm", world, new Vector3(0, 90, 0), WorldKit.Particle("Curse smoke", new Color(.1f, .05f, .14f, .55f), false), ps =>
            {
                var m = ps.main; m.playOnAwake = false; m.startLifetime = 8; m.startSpeed = 4; m.startSize = new ParticleSystem.MinMaxCurve(30, 70); m.maxParticles = 600; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var e = ps.emission; e.rateOverTime = 70;
                var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 140; s.radiusThickness = .3f;
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.orbitalY = .25f;
                var c = ps.colorOverLifetime; c.enabled = true; c.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, alphaKeys = new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .3f), new GradientAlphaKey(0, 1) } };
            });
            WorldKit.FallingLeaves(world, new Vector3(-60, 60, -120), new Vector3(120, 20, 120), new Color(.8f, .6f, .3f, .9f), 40);

            // ---------------- the adventurer at the edge of the kingdom ----------------
            Vector3 advStart = new Vector3(-18, 0, -300); advStart.y = Height(advStart.x, advStart.z);
            var adv = WorldKit.Prefab(AdventurerBuilder.PrefabPath, world, advStart, Quaternion.LookRotation(new Vector3(18, 0, 300)));
            var pathEnd = WorldKit.Group("Adventurer path end", world); Vector3 pe = advStart + adv.transform.forward * 13; pe.y = Height(pe.x, pe.z); pathEnd.position = pe;

            // ---------------- camera & menu ----------------
            var menuCam = WorldKit.Group("Menu camera point", world); menuCam.position = new Vector3(-120, 62, -175);
            var lookAt = WorldKit.Group("Menu look at", world); lookAt.position = new Vector3(10, 60, 10);
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>(); cam.farClipPlane = 3000; cam.nearClipPlane = .3f; cam.fieldOfView = 42;
            var cdata = camGo.AddComponent<UniversalAdditionalCameraData>(); cdata.renderPostProcessing = true; cdata.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = menuCam.position; camGo.transform.LookAt(lookAt);

            diorama.sun = sun; diorama.moon = moon; diorama.goldenVolume = golden; diorama.cursedVolume = cursed; diorama.skybox = sky;
            diorama.castle = castle; diorama.castleCrystalAnchor = anchorT; diorama.crystals = crystals; diorama.crystalLights = lights;
            diorama.landmarks = landmarks; diorama.landmarkBeacons = beacons; diorama.curseStorm = storm; diorama.crystalTrails = trails;
            diorama.castleWindowLights = windows.ToArray(); diorama.adventurer = adv.transform; diorama.adventurerAnimator = adv.GetComponent<Animator>();
            diorama.adventurerPathEnd = pathEnd; diorama.menuCamera = menuCam; diorama.menuLookAt = lookAt;

            var menu = new GameObject("Main menu").AddComponent<MainMenuController>();
            menu.world = diorama; menu.cam = cam;
            menu.story = menu.gameObject.AddComponent<KingdomStory>();

            WorldKit.SaveScene(Scene);
            Debug.Log("LKTEST main menu built");
        }

        static void PlantTrees(Terrain terrain, Random rng, List<Vector2> houses)
        {
            string[] species = { "AncientOak_A", "AncientOak_B", "ForestElm_A", "TallBeech_A", "RedMaple_A", "SilverBirch_A", "NorwaySpruce_A", "ScotsPine_A" };
            float[] target = { 17, 16, 18, 21, 14, 16, 24, 20 };
            var protos = new List<TreePrototype>(); var scale = new List<float>();
            for (int i = 0; i < species.Length; i++)
            {
                var prefab = WorldKit.Load<GameObject>(Trees + species[i] + ".prefab"); if (!prefab) continue;
                var b = new Bounds(); bool any = false;
                foreach (var r in prefab.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                protos.Add(new TreePrototype { prefab = prefab }); scale.Add(target[i] / Mathf.Max(1, b.size.y));
            }
            var data = terrain.terrainData; data.treePrototypes = protos.ToArray();
            var list = new List<TreeInstance>();
            for (int n = 0; n < 26000 && list.Count < 7000; n++)
            {
                float x = (float)(rng.NextDouble() * 1500 - 750), z = (float)(rng.NextDouble() * 1500 - 750);
                float r = new Vector2(x, z).magnitude; if (r < 50) continue;
                // Round the castle and the town: scattered trees on the hill and in gardens, never on the road or a house.
                bool near = r < 160 && z < 40;
                if (near)
                {
                    if (z < -28 && Mathf.Abs(x - RoadX(z)) < 10) continue;
                    bool blocked = false; foreach (var hp in houses) if ((hp - new Vector2(x, z)).sqrMagnitude < 100) { blocked = true; break; }
                    if (blocked || rng.NextDouble() > (r < 115 ? .22f : .1f)) continue;
                }
                float forest = S(230, 60, Vector2.Distance(new Vector2(x, z), ForestAt));
                float desert = S(140, 70, Vector2.Distance(new Vector2(x, z), TempleAt));
                float density = .06f + forest * .9f + WorldKit.Fbm2(x / 90f, z / 90f, 3) * .25f - desert;
                if (rng.NextDouble() > density) continue;
                float u = (x + 1000) / 2000f, v = (z + 1000) / 2000f;
                if (data.GetSteepness(u, v) > 32) continue;
                float h = Height(x, z); if (h > 200) continue;
                int idx = h > 90 ? 6 + rng.Next(2) : rng.Next(protos.Count);
                if (near) idx = new[] { 2, 4, 5, 3 }[rng.Next(4)] % protos.Count;
                float s = scale[idx] * (.8f + (float)rng.NextDouble() * .5f) * (near ? .7f : 1);
                list.Add(new TreeInstance { position = new Vector3(u, (h + 10) / data.size.y, v), prototypeIndex = idx, widthScale = s, heightScale = s, rotation = (float)rng.NextDouble() * 6.28f, color = Color.white, lightmapColor = Color.white });
            }
            data.SetTreeInstances(list.ToArray(), true);
            terrain.treeDistance = 2000; terrain.treeBillboardDistance = 250;
            Debug.Log("LKTEST menu trees " + list.Count);
        }
    }
}
