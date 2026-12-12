using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostKingdom;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LostKingdom.Editor
{
    /// <summary>Builds and bakes a cohesive, optimized visual upgrade into Level 1 without replacing gameplay.</summary>
    public static class MysticForestVisualRedesign
    {
        const string ScenePath = "Assets/Scenes/MysticForest.unity";
        const string TreeGroupName = "Mystic Forest outer grove v2";
        const string DetailGroupName = "Mystic Forest natural detail pass";
        const string DetailFolder = "Assets/Generated/MysticForest/RealisticTreeLibrary";
        static bool applying;

        [MenuItem("LostKingdom/Remove Thin Trail Root Artifacts")]
        public static void RemoveThinTrailRootArtifacts()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var artifactGroup = GameObject.Find("Forest trail edge roots");
            if (!artifactGroup) return;
            Undo.DestroyObjectImmediate(artifactGroup);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Removed the 18 thin bark-colored trail root artifacts from Mystic Forest.");
        }

        [MenuItem("LostKingdom/Apply Level 1 Visual Redesign")]
        public static void Apply()
        {
            if (applying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            applying = true;
            try
            {
                if (EditorSceneManager.GetActiveScene().path != ScenePath)
                {
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
                // The existing setup creates a URP volume and the SSAO renderer feature.
                MysticForestEnvironmentSetup.Setup();
                BlenderTreeSceneReplacement.ReplaceInScene();
                UpgradeGroundMaterials();
                BuildNaturalDetails();
                UpgradePlayerAppearance();
                BrightenForestLighting();
                FrameFloatingPlatformsWithFog();
                PolishSceneHud();
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
                ValidateLevelOne();
                Debug.Log("Mystic Forest visual redesign saved. Tree species, PBR ground, forest details, adventurer gear, lighting, abyss fog, and HUD were upgraded.");
            }
            finally { applying = false; }
        }

        static Vector3 SampleGround(Vector3 position)
        {
            if (Physics.Raycast(position + Vector3.up * 80f, Vector3.down, out RaycastHit hit, 160f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > .45f)
                return new Vector3(position.x, hit.point.y, position.z);
            return position;
        }

        static void UpgradeGroundMaterials()
        {
            EnsureFolder("Assets", "Generated"); EnsureFolder("Assets/Generated", "MysticForest");
            EnsureFolder("Assets/Generated/MysticForest", "RealisticTreeLibrary"); EnsureFolder(DetailFolder, "Textures"); EnsureFolder(DetailFolder, "Materials");
            Texture2D forestAlbedo = LoadOrMakeTexture("ForestFloor_PBR_Albedo.asset", 512, MakeForestFloorTexture);
            Texture2D soilAlbedo = LoadOrMakeTexture("TrailSoil_PBR_Albedo.asset", 512, MakeSoilTexture);
            Texture2D normal = LoadOrMakeTexture("ForestFloor_PBR_Normal.asset", 256, MakeGroundNormal);
            Texture2D rockAlbedo = LoadOrMakeTexture("WetStone_PBR_Albedo.asset", 256, MakeRockTexture);
            var moss = MakeMaterial("Moss grass PBR", new Color(.52f, .65f, .4f), forestAlbedo, normal, .17f);
            var soil = MakeMaterial("Forest trail soil PBR", new Color(.72f, .56f, .36f), soilAlbedo, normal, .12f);
            var litter = MakeMaterial("Leaf litter moss PBR", new Color(.47f, .55f, .3f), forestAlbedo, normal, .16f);
            var stone = MakeMaterial("Weathered ravine stone PBR", new Color(.65f, .69f, .59f), rockAlbedo, normal, .2f);
            var trail = MakeMaterial("Lantern trail soil PBR", new Color(.71f, .57f, .41f), soilAlbedo, normal, .1f);

            foreach (MeshRenderer renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
            {
                string name = renderer.name.ToLowerInvariant();
                if (name.Contains("natural surface")) renderer.sharedMaterials = new[] { moss, soil, litter };
                else if (name == "continuous winding forest path" || name.Contains("winding forest path mesh")) renderer.sharedMaterial = trail;
                else if (name.Contains("ravine climbing ledge") || name.Contains("shrine ascent ledge") || name.Contains("gate approach ledge") || name.Contains("double jump cliff shelf") || name.Contains("mushroom shelf"))
                {
                    if (!name.Contains("moss")) renderer.sharedMaterial = stone;
                }
            }
            AssetDatabase.SaveAssets();
        }

        static void BuildNaturalDetails()
        {
            var previous = GameObject.Find(DetailGroupName);
            if (previous) UnityEngine.Object.DestroyImmediate(previous);
            var root = new GameObject(DetailGroupName).transform;
            var scene = EditorSceneManager.GetActiveScene(); SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            var mossMat = LoadMaterial("Moss grass PBR");
            var flowerMat = CreateOrLoadMat("Woodland wildflower petals", new Color(.78f, .76f, .56f), .24f);
            var grassMat = CreateOrLoadMat("Forest grass blades", new Color(.24f, .39f, .18f), .2f);
            var pebbleMat = LoadMaterial("Weathered ravine stone PBR");
            var water = MakeWaterMaterial();
            Mesh[] grassMeshes = new Mesh[6];
            for (int i = 0; i < grassMeshes.Length; i++) grassMeshes[i] = LoadOrMakeMesh("UnderstoryGrass_" + i + ".asset", () => MakeGrassMesh(715 + i * 97));
            Mesh[] rockMeshes = new Mesh[6];
            for (int i = 0; i < rockMeshes.Length; i++) rockMeshes[i] = LoadOrMakeMesh("ForestBoulder_" + i + ".asset", () => MakeRockMesh(116 + i * 227));
            var random = new System.Random(42518);
            int grasses = 0, rocks = 0, flowers = 0;
            for (int i = 0; i < 230; i++)
            {
                float z = RandomRange(random, 2f, 96f);
                float center = TrailX(z);
                float side = random.NextDouble() < .5 ? -1f : 1f;
                float x = center + side * RandomRange(random, 7.2f, 21f);
                if (Mathf.Abs(x) > 46f) continue;
                Vector3 position = SampleGround(new Vector3(x, 0, z)) + Vector3.up * .015f;
                var grass = new GameObject("Natural grass clump"); grass.transform.SetParent(root, false); grass.transform.SetPositionAndRotation(position, Quaternion.Euler(0, RandomRange(random, 0, 360), 0));
                grass.transform.localScale = Vector3.one * RandomRange(random, .72f, 1.6f);
                grass.AddComponent<MeshFilter>().sharedMesh = grassMeshes[random.Next(grassMeshes.Length)];
                var grassRenderer = grass.AddComponent<MeshRenderer>(); grassRenderer.sharedMaterial = grassMat; grassRenderer.shadowCastingMode = ShadowCastingMode.Off;
                grasses++;
                if (i % 3 == 0)
                {
                    var flower = new GameObject("Woodland flower patch"); flower.transform.SetParent(root, false); flower.transform.SetPositionAndRotation(position, Quaternion.Euler(0, RandomRange(random, 0, 360), 0));
                    flower.transform.localScale = Vector3.one * RandomRange(random, .65f, 1.15f);
                    flower.AddComponent<MeshFilter>().sharedMesh = LoadOrMakeMesh("WildflowerPatch.asset", () => MakeFlowerMesh());
                    var fr = flower.AddComponent<MeshRenderer>(); fr.sharedMaterial = flowerMat; fr.shadowCastingMode = ShadowCastingMode.Off;
                    flowers++;
                }
                if (i % 5 == 0)
                {
                    var rock = new GameObject("Moss-edged forest stone"); rock.transform.SetParent(root, false);
                    rock.transform.SetPositionAndRotation(position, Quaternion.Euler(RandomRange(random, -8, 8), RandomRange(random, 0, 360), RandomRange(random, -8, 8)));
                    rock.transform.localScale = new Vector3(RandomRange(random, .35f, .95f), RandomRange(random, .18f, .48f), RandomRange(random, .35f, .9f));
                    rock.AddComponent<MeshFilter>().sharedMesh = rockMeshes[random.Next(rockMeshes.Length)];
                    var rr = rock.AddComponent<MeshRenderer>(); rr.sharedMaterial = pebbleMat; rr.shadowCastingMode = ShadowCastingMode.On;
                    rocks++;
                }
            }
            AddFallenLogs(root, random);
            AddCreek(root, water);
            Debug.Log($"Natural detail pass created {grasses} grass clumps, {flowers} flower patches, {rocks} ground stones, windfallen logs, and a shallow side creek.");
        }

        static void AddFallenLogs(Transform root, System.Random random)
        {
            var bark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Trees/Materials/AncientOak_A_Bark.mat");
            if (!bark) return;
            for (int i = 0; i < 12; i++)
            {
                float z = RandomRange(random, 7, 91);
                float side = i % 2 == 0 ? -1 : 1;
                float x = TrailX(z) + side * RandomRange(random, 9f, 19f);
                Vector3 pos = SampleGround(new Vector3(x, 0, z)) + new Vector3(0, .18f, 0);
                var log = new GameObject("Windfallen mossed tree trunk"); log.transform.SetParent(root, false);
                log.transform.SetPositionAndRotation(pos, Quaternion.Euler(RandomRange(random, -5, 5), RandomRange(random, 0, 360), 90 + RandomRange(random, -4, 4)));
                log.transform.localScale = new Vector3(RandomRange(random, 2.4f, 4.3f), RandomRange(random, .18f, .29f), RandomRange(random, .18f, .29f));
                log.AddComponent<MeshFilter>().sharedMesh = CylinderMesh(18);
                var renderer = log.AddComponent<MeshRenderer>(); renderer.sharedMaterial = bark; renderer.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        static void AddCreek(Transform root, Material water)
        {
            var stream = new GameObject("Silverfern side creek", typeof(MeshFilter), typeof(MeshRenderer)); stream.transform.SetParent(root, false);
            var mesh = new Mesh { name = "Silverfern creek ribbon" };
            const int steps = 56; var vertices = new Vector3[(steps + 1) * 2]; var uv = new Vector2[vertices.Length]; var triangles = new int[steps * 6];
            for (int i = 0; i <= steps; i++)
            {
                float z = 4f + 91f * i / steps;
                float x = -28f + Mathf.Sin(z * .052f) * 2.1f;
                float width = 1.2f + Mathf.PerlinNoise(z * .09f, 12f) * .65f;
                vertices[i * 2] = new Vector3(x - width, .045f, z); vertices[i * 2 + 1] = new Vector3(x + width, .045f, z);
                uv[i * 2] = new Vector2(0, z * .11f); uv[i * 2 + 1] = new Vector2(1, z * .11f);
                if (i == steps) continue;
                int t = i * 6, v = i * 2;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            stream.GetComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, "Silverfern creek ribbon.asset");
            var renderer = stream.GetComponent<MeshRenderer>(); renderer.sharedMaterial = water; renderer.shadowCastingMode = ShadowCastingMode.Off;
            var fall = new GameObject("Creek veil into the ravine", typeof(MeshFilter), typeof(MeshRenderer)); fall.transform.SetParent(root, false); fall.transform.position = new Vector3(-28f, -4.2f, 96.2f);
            var fallMesh = new Mesh(); fallMesh.name = "Soft waterfall veil";
            fallMesh.vertices = new[] { new Vector3(-1.4f, 4.3f, 0), new Vector3(1.4f, 4.3f, 0), new Vector3(-1.8f, -4.3f, .1f), new Vector3(1.8f, -4.3f, .1f) };
            fallMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            fallMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 }; fallMesh.RecalculateNormals(); fallMesh.RecalculateBounds();
            fall.GetComponent<MeshFilter>().sharedMesh = SaveMesh(fallMesh, "Silverfern waterfall veil.asset");
            fall.GetComponent<MeshRenderer>().sharedMaterial = water;
        }

        public static void UpgradePlayerAppearance()
        {
            GameObject player = GameObject.Find("Aren");
            if (!player) return;
            var existing = player.transform.Find("Field-worn adventurer kit");
            if (existing) UnityEngine.Object.DestroyImmediate(existing.gameObject);
            var gear = new GameObject("Field-worn adventurer kit").transform; gear.SetParent(player.transform, false);
            var leather = CreateOrLoadMat("Aren oiled leather PBR", new Color(.22f,.105f,.055f), .24f);
            var cloth = CreateOrLoadMat("Aren forest wool PBR", new Color(.18f,.28f,.24f), .19f);
            var trim = CreateOrLoadMat("Aren brass hardware PBR", new Color(.68f,.47f,.17f), .58f);
            var accent = CreateOrLoadMat("Aren cloak lining PBR", new Color(.52f,.28f,.13f), .18f);
            var skin = CreateOrLoadMat("Aren warm skin PBR", new Color(.71f,.49f,.34f), .2f);
            var hair = CreateOrLoadMat("Aren chestnut hair PBR", new Color(.16f,.075f,.04f), .18f);
            var flask = CreateOrLoadMat("Aren water flask enamel", new Color(.24f,.42f,.39f), .58f);
            RemoveNamedChild(player.transform.Find("Left sleeve"), "Left bracer");
            RemoveNamedChild(player.transform.Find("Right sleeve"), "Right bracer");
            ApplyCharacterTexture(leather, "Aren leather grain albedo.asset", MakeLeatherTexture);
            ApplyCharacterTexture(cloth, "Aren wool weave albedo.asset", MakeWoolTexture);
            ApplyCharacterTexture(accent, "Aren wool weave albedo.asset", MakeWoolTexture);
            void ShapeOn(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 size, Material mat, Vector3 euler)
            {
                var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = size; go.transform.localRotation = Quaternion.Euler(euler);
                var col = go.GetComponent<Collider>(); if (col) UnityEngine.Object.DestroyImmediate(col);
                go.GetComponent<Renderer>().sharedMaterial = mat;
            }
            void Shape(string name, PrimitiveType type, Vector3 pos, Vector3 size, Material mat, Vector3 euler) => ShapeOn(gear, name, type, pos, size, mat, euler);
            // A strapped expedition pack, rolled bedroll, water flask, and stitched pockets add readable silhouette detail.
            Shape("Structured leather travel pack", PrimitiveType.Cube, new Vector3(0, 1.18f, -.36f), new Vector3(.56f,.72f,.31f), leather, new Vector3(4,0,0));
            Shape("Rolled bedroll", PrimitiveType.Capsule, new Vector3(0, 1.62f, -.5f), new Vector3(.62f,.16f,.16f), accent, new Vector3(0,0,90));
            Shape("Pack side water flask", PrimitiveType.Capsule, new Vector3(.35f,1.12f,-.34f), new Vector3(.14f,.12f,.34f), flask, new Vector3(0,0,0));
            Shape("Left front pack strap", PrimitiveType.Cube, new Vector3(-.17f,1.18f,.19f), new Vector3(.07f,.77f,.04f), leather, new Vector3(0,0,-5));
            Shape("Right front pack strap", PrimitiveType.Cube, new Vector3(.17f,1.18f,.19f), new Vector3(.07f,.77f,.04f), leather, new Vector3(0,0,5));
            Shape("Brass pack buckle", PrimitiveType.Cube, new Vector3(0,1.03f,.218f), new Vector3(.14f,.11f,.035f), trim, Vector3.zero);
            Shape("Left hip pouch", PrimitiveType.Cube, new Vector3(-.32f,.79f,.02f), new Vector3(.22f,.23f,.19f), leather, new Vector3(0,0,-8));
            Shape("Right hip pouch", PrimitiveType.Cube, new Vector3(.32f,.79f,.02f), new Vector3(.22f,.23f,.19f), leather, new Vector3(0,0,8));
            Shape("Travel belt clasp", PrimitiveType.Cube, new Vector3(0,.79f,.19f), new Vector3(.15f,.1f,.045f), trim, Vector3.zero);
            var leftBracer = GameObject.CreatePrimitive(PrimitiveType.Cylinder); leftBracer.name = "Left bracer"; leftBracer.transform.SetParent(player.transform.Find("Left sleeve") ?? gear, false); leftBracer.transform.localPosition = new Vector3(0,-.34f,0); leftBracer.transform.localScale = new Vector3(.16f,.17f,.16f); leftBracer.GetComponent<Renderer>().sharedMaterial = leather; UnityEngine.Object.DestroyImmediate(leftBracer.GetComponent<Collider>());
            var rightBracer = GameObject.CreatePrimitive(PrimitiveType.Cylinder); rightBracer.name = "Right bracer"; rightBracer.transform.SetParent(player.transform.Find("Right sleeve") ?? gear, false); rightBracer.transform.localPosition = new Vector3(0,-.34f,0); rightBracer.transform.localScale = new Vector3(.16f,.17f,.16f); rightBracer.GetComponent<Renderer>().sharedMaterial = leather; UnityEngine.Object.DestroyImmediate(rightBracer.GetComponent<Collider>());
            var leftBoot = player.transform.Find("Left boot"); var rightBoot = player.transform.Find("Right boot");
            var leftLeg = player.transform.Find("Left trouser leg"); var rightLeg = player.transform.Find("Right trouser leg");
            if (leftBoot && leftLeg) leftBoot.SetParent(leftLeg, true);
            if (rightBoot && rightLeg) rightBoot.SetParent(rightLeg, true);
            RemoveNamedChild(leftLeg, "Left boot welt and sole"); RemoveNamedChild(rightLeg, "Right boot welt and sole");
            if (leftLeg) ShapeOn(leftLeg, "Left boot welt and sole", PrimitiveType.Cube, new Vector3(0,-.39f,.12f), new Vector3(.32f,.055f,.45f), leather, Vector3.zero);
            if (rightLeg) ShapeOn(rightLeg, "Right boot welt and sole", PrimitiveType.Cube, new Vector3(0,-.39f,.12f), new Vector3(.32f,.055f,.45f), leather, Vector3.zero);
            Shape("Left ear", PrimitiveType.Sphere, new Vector3(-.192f,1.68f,-.015f), new Vector3(.07f,.11f,.07f), skin, Vector3.zero);
            Shape("Right ear", PrimitiveType.Sphere, new Vector3(.192f,1.68f,-.015f), new Vector3(.07f,.11f,.07f), skin, Vector3.zero);
            Shape("Left iris", PrimitiveType.Sphere, new Vector3(-.075f,1.72f,.198f), new Vector3(.025f,.03f,.018f), hair, Vector3.zero);
            Shape("Right iris", PrimitiveType.Sphere, new Vector3(.075f,1.72f,.198f), new Vector3(.025f,.03f,.018f), hair, Vector3.zero);
            Shape("Left brow", PrimitiveType.Capsule, new Vector3(-.077f,1.795f,.183f), new Vector3(.085f,.024f,.025f), hair, new Vector3(0,0,90));
            Shape("Right brow", PrimitiveType.Capsule, new Vector3(.077f,1.795f,.183f), new Vector3(.085f,.024f,.025f), hair, new Vector3(0,0,90));
            Shape("Short beard", PrimitiveType.Sphere, new Vector3(0,1.575f,.144f), new Vector3(.19f,.13f,.12f), hair, Vector3.zero);
            Shape("Coat button 1", PrimitiveType.Sphere, new Vector3(0,1.14f,.202f), Vector3.one*.045f, trim, Vector3.zero);
            Shape("Coat button 2", PrimitiveType.Sphere, new Vector3(0,1.29f,.211f), Vector3.one*.045f, trim, Vector3.zero);
            Shape("Coat button 3", PrimitiveType.Sphere, new Vector3(0,1.43f,.194f), Vector3.one*.045f, trim, Vector3.zero);
            Shape("Cloak shoulder clasp", PrimitiveType.Sphere, new Vector3(0,1.48f,.17f), new Vector3(.12f,.12f,.07f), trim, Vector3.zero);
            Mesh cape = MakeCapeMesh();
            var cloak = new GameObject("Split-tail weather cloak"); cloak.transform.SetParent(gear, false); cloak.transform.localPosition = new Vector3(0,1.28f,-.17f);
            cloak.AddComponent<MeshFilter>().sharedMesh = SaveMesh(cape, "Aren weather cloak mesh.asset");
            var cloakMat = CreateOrLoadMat("Aren weather cloak fabric", new Color(.2f,.29f,.24f), .16f);
            var cloakRenderer = cloak.AddComponent<MeshRenderer>(); cloakRenderer.sharedMaterial = cloakMat; cloakRenderer.shadowCastingMode = ShadowCastingMode.On;
            var looseTrim = CreateOrLoadMat("Aren cloak copper trim", new Color(.53f,.32f,.15f), .14f);
            Shape("Cloak collar", PrimitiveType.Cube, new Vector3(0,1.45f,-.17f), new Vector3(.61f,.16f,.12f), looseTrim, new Vector3(-8,0,0));

            foreach (Renderer renderer in player.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name == "Face and head" || renderer.name == "Left hand" || renderer.name == "Right hand" || renderer.name == "Nose") renderer.sharedMaterial = skin;
                else if (renderer.name == "Hair") renderer.sharedMaterial = hair;
                else if (renderer.name == "Tailored adventurer jacket" || renderer.name == "Left sleeve" || renderer.name == "Right sleeve") renderer.sharedMaterial = cloth;
                else if (renderer.name == "Leather travel pack" || renderer.name == "Left boot" || renderer.name == "Right boot") renderer.sharedMaterial = leather;
            }
        }

        static void RemoveNamedChild(Transform parent, string childName)
        {
            if (!parent) return;
            var child = parent.Find(childName);
            if (child) UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        static void ApplyCharacterTexture(Material material, string name, Func<int, Color[]> makePixels)
        {
            string path = DetailFolder + "/Textures/" + name;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!texture)
            {
                texture = new Texture2D(256, 256, TextureFormat.RGB24, true, false) { name = Path.GetFileNameWithoutExtension(name), wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                texture.SetPixels(makePixels(256)); texture.Apply(true, false); AssetDatabase.CreateAsset(texture, path);
            }
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            EditorUtility.SetDirty(material);
        }

        static Color[] MakeLeatherTexture(int size)
        {
            var pixels = new Color[size * size];
            for (int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                float grain = Mathf.PerlinNoise(x*.095f, y*.012f)*.13f + Mathf.PerlinNoise(x*.31f+7,y*.17f)*.045f;
                float seam = Mathf.Pow(Mathf.Max(0,Mathf.Sin((x+y*.22f)*.24f)),18f)*.045f;
                float value = .76f+grain+seam;
                pixels[y*size+x] = new Color(value,value,value);
            }
            return pixels;
        }

        static Color[] MakeWoolTexture(int size)
        {
            var pixels = new Color[size * size];
            for (int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                float weave = ((x%8==0)||(y%8==0)) ? -.075f : .025f*Mathf.PerlinNoise(x*.12f,y*.12f);
                float grain = Mathf.PerlinNoise(x*.21f+4,y*.19f+2)*.12f;
                float value = .82f+grain+weave;
                pixels[y*size+x] = new Color(value,value,value);
            }
            return pixels;
        }

        static Mesh MakeCapeMesh()
        {
            const int across = 8, rows = 7;
            var v = new Vector3[(across + 1) * (rows + 1)]; var uv = new Vector2[v.Length]; var tris = new int[across * rows * 6];
            for (int y = 0; y <= rows; y++) for (int x = 0; x <= across; x++)
            {
                float u = x / (float)across, t = y / (float)rows;
                float width = Mathf.Lerp(.32f, .57f, t);
                float fold = Mathf.Sin(u * Mathf.PI * 10f + t * 2f) * .035f * t;
                v[y * (across + 1) + x] = new Vector3((u - .5f) * 2f * width, -.12f - t * .95f + Mathf.Sin(u * Mathf.PI * 2) * .06f, -.1f - t * .43f + fold);
                uv[y * (across + 1) + x] = new Vector2(u, t);
            }
            int ti=0; for (int y=0;y<rows;y++) for (int x=0;x<across;x++)
            { int a=y*(across+1)+x,b=a+1,c=a+across+1,d=c+1; tris[ti++]=a;tris[ti++]=c;tris[ti++]=b;tris[ti++]=b;tris[ti++]=c;tris[ti++]=d; }
            var mesh = new Mesh { name="Split-tail cloak woven mesh" }; mesh.vertices=v;mesh.uv=uv;mesh.triangles=tris;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        static void BrightenForestLighting()
        {
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex("899B83"); RenderSettings.fogDensity = .0037f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.48f,.58f,.47f);
            RenderSettings.ambientEquatorColor = new Color(.34f,.42f,.32f);
            RenderSettings.ambientGroundColor = new Color(.16f,.18f,.12f);
            RenderSettings.ambientIntensity = 1.18f;
            var keyObject = GameObject.Find("Moon / restored sunlight");
            var key = keyObject ? keyObject.GetComponent<Light>() : null;
            if (!key)
            {
                keyObject = new GameObject("Mystic Forest warm canopy sunlight"); keyObject.transform.rotation = Quaternion.Euler(48, -32, 0); key = keyObject.AddComponent<Light>();
            }
            key.type = LightType.Directional; key.color = new Color(1f,.91f,.75f); key.intensity = 1.48f; key.shadows = LightShadows.Soft; key.shadowStrength = .78f;
            RenderSettings.sun = key;
            var rim = GameObject.Find("Mystic Forest leaf rim fill");
            if (!rim) { rim = new GameObject("Mystic Forest leaf rim fill"); rim.transform.rotation = Quaternion.Euler(145, 142, 0); }
            Light fill = rim.GetComponent<Light>(); if (!fill) fill = Undo.AddComponent<Light>(rim);
            fill.type = LightType.Directional; fill.color = new Color(.73f,.86f,.7f); fill.intensity = .28f; fill.shadows = LightShadows.None;
            CreateOrUpdateCanopyCookie(key);
            ConfigureSkybox();
            ConfigureVolume();
            ConfigurePipelineShadows();

            var atmosphere = UnityEngine.Object.FindAnyObjectByType<ForestAtmosphereManager>();
            if (atmosphere)
            {
                atmosphere.keyLight = key; atmosphere.rimLight = fill;
                atmosphere.cursedFog = Hex("899B83"); atmosphere.restoredFog = Hex("FFE6A4");
                atmosphere.cursedDensity = .0037f; atmosphere.restoredDensity = .0024f;
                atmosphere.restoredLightIntensity = 1.8f;
                EditorUtility.SetDirty(atmosphere);
            }
            var manager = UnityEngine.Object.FindAnyObjectByType<GameManager>(); if (manager) EditorUtility.SetDirty(manager);
        }

        static void ConfigureSkybox()
        {
            string path = DetailFolder + "/Materials/Mystic Forest daylight sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!sky)
            {
                Shader shader = Shader.Find("Skybox/Procedural"); if (!shader) return;
                sky = new Material(shader) { name = "Mystic Forest daylight sky" }; AssetDatabase.CreateAsset(sky, path);
            }
            if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(.72f,.8f,.68f));
            if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(.3f,.38f,.27f));
            if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 1.05f);
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.15f);
            if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", .035f);
            EditorUtility.SetDirty(sky); RenderSettings.skybox = sky; DynamicGI.UpdateEnvironment();
        }

        static void ConfigureVolume()
        {
            var volume = UnityEngine.Object.FindAnyObjectByType<Volume>();
            if (!volume || !volume.sharedProfile) return;
            var profile = volume.sharedProfile;
            if (profile.TryGet<Tonemapping>(out var tone)) { tone.active = true; tone.mode.Override(TonemappingMode.ACES); }
            if (profile.TryGet<Bloom>(out var bloom)) { bloom.active = true; bloom.threshold.Override(1.05f); bloom.intensity.Override(.38f); bloom.scatter.Override(.65f); }
            if (profile.TryGet<Vignette>(out var vignette)) { vignette.active = true; vignette.intensity.Override(.14f); vignette.smoothness.Override(.48f); }
            if (profile.TryGet<ColorAdjustments>(out var color))
            {
                color.active = true; color.postExposure.Override(.25f); color.contrast.Override(5f); color.saturation.Override(-5f);
                color.colorFilter.Override(new Color(1f, .99f, .94f));
            }
            EditorUtility.SetDirty(profile);
        }

        static void ConfigurePipelineShadows()
        {
            var ids = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" });
            foreach (string id in ids)
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (!pipeline) continue;
                var so = new SerializedObject(pipeline);
                var distance = so.FindProperty("m_ShadowDistance"); if (distance != null) distance.floatValue = path.Contains("Mobile") ? 45f : 85f;
                var resolution = so.FindProperty("m_MainLightShadowmapResolution"); if (resolution != null) resolution.intValue = path.Contains("Mobile") ? 1024 : 4096;
                so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(pipeline);
            }
        }

        static void CreateOrUpdateCanopyCookie(Light light)
        {
            string path = DetailFolder + "/Textures/Canopy_Dapple_Cookie.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!texture)
            {
                const int size=256; texture=new Texture2D(size,size,TextureFormat.R8,false,true){name="Canopy Dapple Cookie",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
                var pixels=new Color[size*size]; for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    float n=Mathf.PerlinNoise(x*.034f+7,y*.025f+13)*.65f+Mathf.PerlinNoise(x*.08f+2,y*.06f+4)*.35f;
                    float edge=Mathf.SmoothStep(.28f,.76f,n); pixels[y*size+x]=Color.white*edge;
                }
                texture.SetPixels(pixels);texture.Apply(false,false);AssetDatabase.CreateAsset(texture,path);
            }
            light.cookie=texture;light.cookieSize2D=Vector2.one*46f;
        }

        static void FrameFloatingPlatformsWithFog()
        {
            foreach (Transform detail in UnityEngine.Object.FindObjectsByType<Transform>())
                if (detail.name == "Floating island vegetation") detail.gameObject.SetActive(false);
            Transform root = GameObject.Find("Mystic Forest abyss atmosphere v2")?.transform;
            if (!root) return;
            Material fogMat = null;
            var existing = root.GetComponentInChildren<ParticleSystemRenderer>();
            if (existing) fogMat = existing.sharedMaterial;
            foreach (string side in new[] { "left", "right" })
            {
                string name = "Abyss fog " + side + " flank";
                Transform current = root.Find(name);
                if (current) UnityEngine.Object.DestroyImmediate(current.gameObject);
                var go = new GameObject(name); go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(side == "left" ? -9f : 9f, 2.35f, 145f);
                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main; main.loop = true; main.playOnAwake = true; main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.maxParticles = 190; main.startLifetime = new ParticleSystem.MinMaxCurve(22, 34); main.startSpeed = new ParticleSystem.MinMaxCurve(.018f,.085f);
                main.startSize = new ParticleSystem.MinMaxCurve(3.1f,7.6f); main.startColor = new Color(.68f,.8f,.72f,.065f);
                var emission = ps.emission; emission.rateOverTime = 7f;
                var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(8.5f,2.2f,82f);
                var velocity = ps.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
                velocity.x = new ParticleSystem.MinMaxCurve(-.08f,.08f); velocity.y = new ParticleSystem.MinMaxCurve(-.014f,.014f); velocity.z = new ParticleSystem.MinMaxCurve(-.045f,.045f);
                var noise = ps.noise; noise.enabled = true; noise.strength = .08f; noise.frequency = .06f; noise.scrollSpeed = .035f;
                var renderer = ps.GetComponent<ParticleSystemRenderer>(); renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard; renderer.sharedMaterial = fogMat; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                ps.useAutoRandomSeed = false; ps.randomSeed = side == "left" ? 18341u : 29873u; ps.Play();
            }
            // Existing low fog remains underneath; reduce its opacity so jump silhouettes stay readable.
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>())
            {
                if (ps.gameObject.name.Contains("flank")) continue;
                var main = ps.main;
                if (ps.gameObject.name.Contains("near")) main.startColor = new Color(.46f,.66f,.59f,.095f);
                else main.startColor = new Color(.4f,.56f,.63f,.075f);
            }
        }

        static void PolishSceneHud()
        {
            StylePanel("Journey", new Vector2(24,-22), new Vector2(300,122), new Vector2(0,1), new Vector2(0,1), new Color(.012f,.035f,.03f,.78f));
            StylePanel("Objective", new Vector2(0,-22), new Vector2(500,94), new Vector2(.5f,1), new Vector2(.5f,1), new Color(.012f,.035f,.03f,.76f));
            GameObject controls = FindSceneObject("Interaction and guidance");
            if (controls)
            {
                var rect=controls.GetComponent<RectTransform>(); if(rect){rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.pivot=new Vector2(.5f,0);rect.sizeDelta=new Vector2(800,58);rect.anchoredPosition=new Vector2(0,22);}
                StyleImage(controls, new Color(.012f,.035f,.03f,.58f)); AddSoftOutline(controls, new Color(.37f,.56f,.38f,.55f));
                foreach (TMP_Text text in controls.GetComponentsInChildren<TMP_Text>(true))
                {
                    var tr=text.rectTransform; tr.anchorMin=tr.anchorMax=new Vector2(.5f,.5f);tr.pivot=new Vector2(.5f,.5f);tr.anchoredPosition=Vector2.zero;tr.sizeDelta=new Vector2(780,48);
                    text.fontSize=text.text.Contains("WASD")?15:18;text.color=new Color(.88f,.86f,.71f);text.alignment=TextAlignmentOptions.Center;
                }
            }
            var hud=FindSceneObject("HUD");
            if (hud)
            {
                foreach (Transform child in hud.transform)
                    if (child.name.Contains("Mystic Forest minimap"))
                    {
                        var frame=child.GetComponent<Image>();if(frame)frame.color=new Color(.012f,.035f,.03f,.84f);
                        var outline=child.GetComponent<Outline>();if(outline)outline.effectColor=new Color(.56f,.68f,.44f,.88f);
                    }
            }
            foreach (TMP_Text text in UnityEngine.Object.FindObjectsByType<TMP_Text>())
            {
                if (text.name == "WASD  Move     Mouse  Look     Shift  Sprint     Space  Jump     E  Interact     Esc  Pause")
                { text.text="WASD Move  ·  Mouse Look  ·  Shift Sprint  ·  Space Jump  ·  E Interact  ·  Esc Pause"; text.fontSize=15; text.characterSpacing=.5f; }
            }
            var manager=UnityEngine.Object.FindAnyObjectByType<UIManager>(); if(manager) EditorUtility.SetDirty(manager);
        }

        static void StylePanel(string name, Vector2 position, Vector2 size, Vector2 anchors, Vector2 pivot, Color color)
        {
            var go=FindSceneObject(name); if(!go)return;
            var rect=go.GetComponent<RectTransform>();if(rect){rect.anchorMin=rect.anchorMax=anchors;rect.pivot=pivot;rect.sizeDelta=size;rect.anchoredPosition=position;}
            StyleImage(go,color);AddSoftOutline(go,new Color(.56f,.65f,.43f,.62f));
            foreach(TMP_Text text in go.GetComponentsInChildren<TMP_Text>(true))
            {
                text.color=new Color(.91f,.9f,.78f); if(text.text.Contains("Crystal"))text.color=new Color(.64f,.84f,1f); text.fontSize=Mathf.Clamp(text.fontSize,15,20);
                if (name == "Journey")
                {
                    text.rectTransform.sizeDelta = new Vector2(270, 30);
                    text.alignment = TextAlignmentOptions.Center;
                    text.fontSize = text.text.Contains("MYSTIC") ? 16 : 15;
                }
            }
        }
        static void StyleImage(GameObject go,Color color){var image=go.GetComponent<Image>();if(image){image.color=color;image.raycastTarget=false;}}
        static void AddSoftOutline(GameObject go,Color color){var outline=go.GetComponent<Outline>()??go.AddComponent<Outline>();outline.effectColor=color;outline.effectDistance=new Vector2(1,-1);outline.useGraphicAlpha=true;}
        static GameObject FindSceneObject(string name) => Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(go => go && go.scene.IsValid() && go.name == name);

        static void ValidateLevelOne()
        {
            var player=GameObject.Find("Aren");
            int fragments=UnityEngine.Object.FindObjectsByType<LightFragment>().Length;
            int checkpoints=UnityEngine.Object.FindObjectsByType<ForestCheckpoint>().Length;
            int platforms=Resources.FindObjectsOfTypeAll<GameObject>().Count(g=>g && g.scene.IsValid() && (g.name.Contains("Ravine climbing ledge")||g.name.Contains("Shrine ascent ledge")||g.name.Contains("Gate approach ledge")||g.GetComponent<CrumblingPlatform>()));
            if (!player || !player.GetComponent<CharacterController>() || !player.GetComponent<PlayerMovement>()) Debug.LogError("Visual redesign validation: player controller or CharacterController missing.");
            if (fragments < 5) Debug.LogError("Visual redesign validation: expected five LightFragment objects; found " + fragments);
            if (checkpoints < 4) Debug.LogError("Visual redesign validation: expected four forest checkpoints; found " + checkpoints);
            var sceneObjects = Resources.FindObjectsOfTypeAll<GameObject>().Where(g => g && g.scene.IsValid()).ToArray();
            bool hasCrystal = sceneObjects.Any(g => g.name == "Crystal of Light" || g.GetComponent<CrystalCollectible>());
            bool hasPortal = sceneObjects.Any(g => g.name == "Exit" || g.GetComponent<LevelExitPortal>());
            bool hasGate = sceneObjects.Any(g => g.name == "Ancient magical gate" || g.GetComponent<MagicalGate>());
            if (!hasCrystal || !hasPortal || !hasGate) Debug.LogError("Visual redesign validation: crystal, exit portal, or gate component is missing.");
            if (platforms < 8) Debug.LogError("Visual redesign validation: floating platform route may be incomplete.");
            var treeGroup=GameObject.Find(TreeGroupName);
            if (!treeGroup || treeGroup.transform.childCount<60) Debug.LogError("Visual redesign validation: tree grove has fewer than 60 species instances.");
            else Debug.Log("Level 1 validation: player, crystal, fragments, checkpoints, gate, portal, platforms, and " + treeGroup.transform.childCount + " trees are present.");
        }

        static Material MakeMaterial(string name, Color color, Texture albedo, Texture normal, float smoothness)
        {
            string path=DetailFolder+"/Materials/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};AssetDatabase.CreateAsset(mat,path);}
            if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",albedo);if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",smoothness);if(normal&&mat.HasProperty("_BumpMap")){mat.SetTexture("_BumpMap",normal);mat.EnableKeyword("_NORMALMAP");}
            mat.enableInstancing=true;EditorUtility.SetDirty(mat);return mat;
        }
        static Material CreateOrLoadMat(string name,Color color,float smoothness)
        {
            string path=DetailFolder+"/Materials/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};AssetDatabase.CreateAsset(mat,path);}
            if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);if(mat.HasProperty("_Color"))mat.SetColor("_Color",color);
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",smoothness);mat.enableInstancing=true;EditorUtility.SetDirty(mat);return mat;
        }
        static Material LoadMaterial(string name)=>AssetDatabase.LoadAssetAtPath<Material>(DetailFolder+"/Materials/"+name+".mat");
        static Material MakeWaterMaterial()
        {
            string path=DetailFolder+"/Materials/Silverfern creek water.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Silverfern creek water"};AssetDatabase.CreateAsset(mat,path);}
            if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",new Color(.19f,.36f,.34f,.68f));
            if(mat.HasProperty("_Surface"))mat.SetFloat("_Surface",1);if(mat.HasProperty("_Blend"))mat.SetFloat("_Blend",0);if(mat.HasProperty("_ZWrite"))mat.SetFloat("_ZWrite",0);
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.84f);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.renderQueue=3000;return mat;
        }

        static Texture2D LoadOrMakeTexture(string name,int size,Func<int,Color[]> build)
        {
            string path=DetailFolder+"/Textures/"+name;var t=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(t)return t;
            t=new Texture2D(size,size,TextureFormat.RGB24,true,false){name=Path.GetFileNameWithoutExtension(name),wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=8};t.SetPixels(build(size));t.Apply(true,false);AssetDatabase.CreateAsset(t,path);return t;
        }
        static Color[] MakeForestFloorTexture(int size)
        {
            var px=new Color[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=x/(float)size,v=y/(float)size;float broad=Mathf.PerlinNoise(u*9f+2,v*9f+5),moss=Mathf.PerlinNoise(u*28f+31,v*25f+12),grain=Mathf.PerlinNoise(u*103f+4,v*91f+18);
                float leaf=Mathf.Pow(Mathf.PerlinNoise(u*47f+9,v*37f+14),5f);float val=.67f+broad*.25f+(grain-.5f)*.28f;
                Color c=Color.Lerp(new Color(.12f,.16f,.075f),new Color(.36f,.43f,.21f),moss);c=Color.Lerp(c,new Color(.29f,.21f,.12f),leaf*.6f);px[y*size+x]=c*val;
            }return px;
        }
        static Color[] MakeSoilTexture(int size)
        {
            var px=new Color[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {float u=x/(float)size,v=y/(float)size;float n=Mathf.PerlinNoise(u*17f+8,v*13f+2),g=Mathf.PerlinNoise(u*117f+3,v*96f+11);float leaf=Mathf.Pow(Mathf.PerlinNoise(u*49f+2,v*40f+15),7f);px[y*size+x]=Color.Lerp(new Color(.21f,.14f,.085f),new Color(.41f,.3f,.17f),n)*(.72f+g*.27f)+new Color(.06f,.075f,.04f)*leaf;}return px;
        }
        static Color[] MakeGroundNormal(int size)
        {
            var px=new Color[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {float u=x/(float)size,v=y/(float)size;float l=Mathf.PerlinNoise((x-1)*.043f,(y)*.039f),r=Mathf.PerlinNoise((x+1)*.043f,y*.039f),d=Mathf.PerlinNoise(x*.043f,(y-1)*.039f),up=Mathf.PerlinNoise(x*.043f,(y+1)*.039f);Vector3 n=new Vector3((l-r)*1.7f,(d-up)*1.7f,1).normalized;px[y*size+x]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f);}return px;
        }
        static Color[] MakeRockTexture(int size)
        {
            var px=new Color[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {float u=x/(float)size,v=y/(float)size;float n=Mathf.PerlinNoise(u*21f+1,v*18f+9),fine=Mathf.PerlinNoise(u*117f,v*88f);float moss=Mathf.PerlinNoise(u*9f+18,v*8f+5);px[y*size+x]=Color.Lerp(new Color(.23f,.26f,.22f),new Color(.49f,.49f,.4f),n)*(.74f+fine*.31f)+new Color(.03f,.065f,.025f)*Mathf.SmoothStep(.66f,.9f,moss);}return px;
        }
        static Mesh LoadOrMakeMesh(string name,Func<Mesh> create)
        {string path=DetailFolder+"/Meshes/"+name;var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(m)return m;m=create();m.name=Path.GetFileNameWithoutExtension(name);AssetDatabase.CreateAsset(m,path);return m;}
        static Mesh SaveMesh(Mesh mesh,string name)
        {string path=DetailFolder+"/Meshes/"+name;var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old){EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(old);return old;}AssetDatabase.CreateAsset(mesh,path);return mesh;}
        static Mesh MakeGrassMesh(int seed)
        {
            var r=new System.Random(seed);var v=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();int blades=11+r.Next(0,8);
            for(int b=0;b<blades;b++){float a=(float)r.NextDouble()*Mathf.PI*2,reach=(float)r.NextDouble()*.28f,h=.24f+(float)r.NextDouble()*.55f;Vector3 side=new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a))*.035f;Vector3 basep=new Vector3(Mathf.Cos(a)*reach,0,Mathf.Sin(a)*reach),bend=new Vector3(Mathf.Cos(a)*reach*1.4f,h*.56f,Mathf.Sin(a)*reach*1.4f),tip=new Vector3(Mathf.Cos(a)*reach*1.65f,h,Mathf.Sin(a)*reach*1.65f);int o=v.Count;v.Add(basep-side*.25f);v.Add(basep+side*.25f);v.Add(bend-side);v.Add(bend+side);v.Add(tip);uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(new Vector2(0,.55f));uv.Add(new Vector2(1,.55f));uv.Add(Vector2.up);tri.AddRange(new[]{o,o+2,o+1,o+1,o+2,o+3,o+2,o+4,o+3});}
            var m=new Mesh();m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(tri,0);m.RecalculateNormals();m.RecalculateBounds();return m;
        }
        static Mesh MakeRockMesh(int seed)
        {
            var r=new System.Random(seed);const int sides=9,rings=5;var v=new Vector3[sides*rings];var uv=new Vector2[v.Length];var tri=new int[(rings-1)*sides*6];
            for(int y=0;y<rings;y++)for(int x=0;x<sides;x++){float a=x*Mathf.PI*2/sides;float py=y/(float)(rings-1);float radius=(.83f+(float)r.NextDouble()*.34f)*Mathf.Sin(Mathf.Lerp(.17f,Mathf.PI-.17f,py));v[y*sides+x]=new Vector3(Mathf.Cos(a)*radius,py*2-1,Mathf.Sin(a)*radius);uv[y*sides+x]=new Vector2(x/(float)sides,py);}
            int ti=0;for(int y=0;y<rings-1;y++)for(int x=0;x<sides;x++){int a=y*sides+x,b=y*sides+(x+1)%sides,c=a+sides,d=b+sides;tri[ti++]=a;tri[ti++]=c;tri[ti++]=b;tri[ti++]=b;tri[ti++]=c;tri[ti++]=d;}
            var mesh=new Mesh();mesh.vertices=v;mesh.uv=uv;mesh.triangles=tri;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static Mesh CylinderMesh(int sides)
        {
            var v=new Vector3[sides*2];var uv=new Vector2[v.Length];var t=new int[sides*6];for(int i=0;i<sides;i++){float a=i*Mathf.PI*2/sides;v[i]=new Vector3(Mathf.Cos(a),-.5f,Mathf.Sin(a));v[sides+i]=new Vector3(Mathf.Cos(a),.5f,Mathf.Sin(a));uv[i]=new Vector2(i/(float)sides,0);uv[sides+i]=new Vector2(i/(float)sides,1);int n=(i+1)%sides,k=i*6;t[k]=i;t[k+1]=sides+i;t[k+2]=n;t[k+3]=n;t[k+4]=sides+i;t[k+5]=sides+n;}var mesh=new Mesh();mesh.vertices=v;mesh.uv=uv;mesh.triangles=t;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static Mesh MakeFlowerMesh()
        {
            var v=new List<Vector3>();var uv=new List<Vector2>();var t=new List<int>();
            for(int i=0;i<5;i++){float a=i*Mathf.PI*2/5;Vector3 dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));Vector3 side=new Vector3(-dir.z,0,dir.x)*.075f;Vector3 center=dir*.1f+Vector3.up*.27f;int o=v.Count;v.Add(center-side);v.Add(center+side);v.Add(center+dir*.16f+Vector3.up*.015f);uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.up);t.Add(o);t.Add(o+1);t.Add(o+2);t.Add(o+2);t.Add(o+1);t.Add(o);}
            var mesh=new Mesh();mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static float TrailX(float z)=>Mathf.Sin(z*.048f)*13f;
        static float RandomRange(System.Random r,float min,float max)=>min+(float)r.NextDouble()*(max-min);
        static Color Hex(string code){ColorUtility.TryParseHtmlString("#"+code,out var c);return c;}
        static void EnsureFolder(string parent,string child){string path=parent+"/"+child;if(!AssetDatabase.IsValidFolder(path))AssetDatabase.CreateFolder(parent,child);}
    }
}
