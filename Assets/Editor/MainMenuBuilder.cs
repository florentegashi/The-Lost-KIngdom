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

            var wallMat = WorldKit.Surface("castle_wall_slates", 4f, new Color(.62f, .62f, .62f), "Castle stone");
            var stone = WorldKit.Surface("rock_face_03", 3f, new Color(.8f, .8f, .76f), "Dressed stone");
            var sandWall = WorldKit.Surface("large_sandstone_blocks_01", 4f);
            var sand = WorldKit.Surface("sandstone_cracks", 3f);
            var rockMat = WorldKit.Surface("rock_face_03", 8f, null, "Mountain rock");
            var roof = WorldKit.Plain("Slate roof", new Color(.17f, .19f, .24f), .35f);
            var redRoof = WorldKit.Plain("Clay roof", new Color(.36f, .17f, .12f), .2f);
            var plaster = WorldKit.Plain("Plaster", new Color(.78f, .72f, .6f), .1f);
            var windowGlow = WorldKit.Glowing("Window glow", new Color(1f, .62f, .28f), 1.6f);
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
                    float road = S(5, 2, Mathf.Abs(x - Mathf.Sin(z / 60f) * 12)) * (z < -40 ? 1 : 0);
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
            var castle = WorldKit.Group("Castle", world); castle.position = new Vector3(0, HillTop, 0);
            var windows = new List<GameObject>();
            float Flat(float x, float z) => HillTop;
            const int sides = 8; const float ringR = 34;
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i + .5f) / sides * Mathf.PI * 2, a1 = (i + 1.5f) / sides * Mathf.PI * 2;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * ringR, p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * ringR;
                if (i == 5) { WallRunSplit(castle, p0, p1, wallMat); }
                else WorldKit.WallRun("Curtain wall", castle, p0, p1, 11, 3, wallMat, Flat, i, 0, 3.2f);
                // Crenellations.
                for (int k = 1; k < 9; k += 2)
                {
                    Vector3 m = Vector3.Lerp(p0, p1, k / 9f);
                    WorldKit.StoneBlock("Merlon", castle, m + Vector3.up * (HillTop + 11.6f), Quaternion.LookRotation(p1 - p0), new Vector3(2.9f, 1.2f, 1.4f), wallMat, k, false);
                }
                Tower(castle, p0 + Vector3.up * (HillTop - 1), 4.2f, 19, wallMat, roof, windowGlow, windows, i);
            }
            // Gatehouse facing south.
            Vector3 gate = new Vector3(0, HillTop, -ringR);
            Tower(castle, gate + new Vector3(-6, -1, 0), 3.6f, 17, wallMat, roof, windowGlow, windows, 20);
            Tower(castle, gate + new Vector3(6, -1, 0), 3.6f, 17, wallMat, roof, windowGlow, windows, 21);
            // Keep.
            WorldKit.StoneBlock("Great hall", castle, new Vector3(0, HillTop + 9, 6), Quaternion.identity, new Vector3(26, 18, 20), wallMat, 1, true, .2f, .05f);
            WorldKit.Mesh("Hall roof", WorldKit.GableRoof(28, 22, 9), roof, castle, new Vector3(0, HillTop + 18, 6), Quaternion.Euler(0, 90, 0), Vector3.one, false);
            for (int k = 0; k < 6; k++)
            {
                windows.Add(WorldKit.Decal("Hall window", windowGlow, castle, new Vector3(-10 + k * 4, HillTop + 10, 6 - 10.05f), Quaternion.LookRotation(Vector3.forward), 1.2f));
            }
            Tower(castle, new Vector3(0, HillTop + 17, 6), 6.5f, 36, wallMat, roof, windowGlow, windows, 30, 14);
            Vector3 anchor = new Vector3(0, HillTop + 17 + 36 + 14 + 7, 6);
            var anchorT = WorldKit.Group("Crystal anchor", castle); anchorT.position = anchor;

            // ---------------- town ----------------
            var town = WorldKit.Group("Town", world);
            int houses = 0;
            for (int i = 0; i < 400 && houses < 46; i++)
            {
                float a = (float)(rng.NextDouble() * Mathf.PI * 1.2 + Mathf.PI * 1.4), r = 62 + (float)rng.NextDouble() * 90;
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                if (Mathf.Abs(x - Mathf.Sin(z / 60f) * 12) < 8) continue;
                var u = (x - terrain.transform.position.x) / data.size.x; var v = (z - terrain.transform.position.z) / data.size.z;
                terrain.transform.position.ToString();
                if (data.GetSteepness(u, v) > 18) continue;
                float y = Height(x, z);
                Vector3 toRoad = new Vector3(-x, 0, -z).normalized;
                var rot = Quaternion.LookRotation(toRoad);
                float w = 5 + (float)rng.NextDouble() * 3, l = 7 + (float)rng.NextDouble() * 4, h = 4 + (float)rng.NextDouble() * 3;
                WorldKit.StoneBlock("House", town, new Vector3(x, y + h * .5f - .5f, z), rot, new Vector3(w, h, l), rng.NextDouble() < .3 ? stone : plaster, i, false, .1f, .02f);
                WorldKit.Mesh("House roof", WorldKit.GableRoof(w + 1, l + 1, 3 + (float)rng.NextDouble()), rng.NextDouble() < .5 ? redRoof : roof, town, new Vector3(x, y + h - .5f, z), rot, Vector3.one, false);
                if (rng.NextDouble() < .7) windows.Add(WorldKit.Decal("House window", windowGlow, town, new Vector3(x, y + h * .45f, z) + rot * Vector3.forward * (l * .5f + .03f), rot * Quaternion.Euler(0, 180, 0), .9f));
                houses++;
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

            // ---------------- vegetation ----------------
            PlantTrees(terrain, rng);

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

        static void WallRunSplit(Transform castle, Vector3 p0, Vector3 p1, Material mat)
        {
            float Flat(float x, float z) => HillTop;
            Vector3 mid = (p0 + p1) * .5f, dir = (p1 - p0).normalized;
            WorldKit.WallRun("Curtain wall", castle, p0, mid - dir * 4.5f, 11, 3, mat, Flat, 50, 0, 3.2f);
            WorldKit.WallRun("Curtain wall", castle, mid + dir * 4.5f, p1, 11, 3, mat, Flat, 51, 0, 3.2f);
            WorldKit.StoneBlock("Gate arch", castle, mid + Vector3.up * (HillTop + 9), Quaternion.LookRotation(dir), new Vector3(3.4f, 4, 9.2f), mat, 2, false);
        }

        static void Tower(Transform parent, Vector3 basePos, float radius, float height, Material wall, Material roofMat, Material glow, List<GameObject> windows, int seed, float roofHeight = 0)
        {
            WorldKit.Mesh("Tower", WorldKit.Column(radius, height, 8, false, seed % 5), wall, parent, basePos, Quaternion.Euler(0, seed * 23, 0), Vector3.one, false);
            float rh = roofHeight > 0 ? roofHeight : radius * 2.1f;
            WorldKit.Mesh("Tower roof", WorldKit.Cone(radius * 1.25f, rh, 20), roofMat, parent, basePos + Vector3.up * (height - .2f), Quaternion.identity, Vector3.one, false);
            for (int k = 0; k < 3; k++)
            {
                float a = (seed * 47 + k * 120) * Mathf.Deg2Rad; Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                windows.Add(WorldKit.Decal("Tower window", glow, parent, basePos + Vector3.up * (height * (.55f + k * .12f)) + dir * (radius * .93f + .05f), Quaternion.LookRotation(-dir), .9f));
            }
        }

        static void PlantTrees(Terrain terrain, Random rng)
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
                float r = new Vector2(x, z).magnitude; if (r < 160 && z < 40) continue; if (r < 60) continue;
                float forest = S(230, 60, Vector2.Distance(new Vector2(x, z), ForestAt));
                float desert = S(140, 70, Vector2.Distance(new Vector2(x, z), TempleAt));
                float density = .06f + forest * .9f + WorldKit.Fbm2(x / 90f, z / 90f, 3) * .25f - desert;
                if (rng.NextDouble() > density) continue;
                float u = (x + 1000) / 2000f, v = (z + 1000) / 2000f;
                if (data.GetSteepness(u, v) > 32) continue;
                float h = Height(x, z); if (h > 200) continue;
                int idx = h > 90 ? 6 + rng.Next(2) : rng.Next(protos.Count);
                float s = scale[idx] * (.8f + (float)rng.NextDouble() * .5f);
                list.Add(new TreeInstance { position = new Vector3(u, (h + 10) / data.size.y, v), prototypeIndex = idx, widthScale = s, heightScale = s, rotation = (float)rng.NextDouble() * 6.28f, color = Color.white, lightmapColor = Color.white });
            }
            data.SetTreeInstances(list.ToArray(), true);
            terrain.treeDistance = 2000; terrain.treeBillboardDistance = 250;
            Debug.Log("LKTEST menu trees " + list.Count);
        }
    }
}
