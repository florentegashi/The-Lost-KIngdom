using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.EditorTools
{
    /// <summary>Renders still previews in batch mode (run with graphics) so visual work can be checked.</summary>
    public static class LostKingdomPreview
    {
        public static void Capture(Camera cam, string file, int w = 1600, int h = 900)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            // The first render after loading compiles shader variants and can show placeholders: render twice.
            cam.Render(); cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev; cam.targetTexture = null;
            Directory.CreateDirectory("Logs/Previews");
            File.WriteAllBytes("Logs/Previews/" + file, tex.EncodeToPNG());
            Object.DestroyImmediate(rt);
        }

        public static void Adventurer()
        {
            AdventurerBuilder.Build();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AdventurerBuilder.PrefabPath);
            var a = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var clip = System.Array.Find(AssetDatabase.LoadAllAssetsAtPath("Assets/ExternalAssets/Character/Quaternius/Animations/UAL1_Standard.fbx"), o => o is AnimationClip c && c.name == "Armature|Idle_Loop") as AnimationClip;
            if (clip) clip.SampleAnimation(a, .5f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.transform.localScale = Vector3.one * 2;
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.6f; sun.transform.rotation = Quaternion.Euler(35, 150, 0); sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.45f, .45f, .5f);
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.2f, .22f, .25f); cam.fieldOfView = 30;
            void Shot(Vector3 pos, Vector3 look, string name) { cam.transform.position = pos; cam.transform.LookAt(look); Capture(cam, name, 900, 1100); }
            Shot(new Vector3(0, 1.3f, 4.2f), new Vector3(0, 1f, 0), "adventurer_front.png");
            Shot(new Vector3(2.8f, 1.5f, -3f), new Vector3(0, 1f, 0), "adventurer_back.png");
            Shot(new Vector3(0, 1.72f, .9f), new Vector3(0, 1.62f, 0), "adventurer_face.png");
            Debug.Log("LKTEST previews written");
        }

        static Camera PreviewCamera()
        {
            var cam = new GameObject("Preview camera").AddComponent<Camera>();
            cam.fieldOfView = 55; cam.nearClipPlane = .1f; cam.farClipPlane = 1500;
            var data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = true;
            data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return cam;
        }

        static void Shot(Camera cam, Vector3 pos, Vector3 look, string file)
        {
            cam.transform.position = pos; cam.transform.LookAt(look);
            Capture(cam, file, 1600, 900);
        }

        public static void Forest()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MysticForest.unity");
            var cam = PreviewCamera();
            float H(float x, float z) => ForestBuilder.Height(x, z);
            Shot(cam, new Vector3(2, H(2, -114) + 2.2f, -114), new Vector3(0, H(0, -80) + 3, -80), "forest_spawn.png");
            Shot(cam, new Vector3(-60, 170, -60), new Vector3(0, 0, 40), "forest_aerial.png");
            Shot(cam, new Vector3(4, H(4, 80) + 2.5f, 80), new Vector3(0, 8, 100), "forest_gate.png");
            Shot(cam, new Vector3(-6, H(-6, 44) + 2.5f, 44), new Vector3(0, 3, 62), "forest_circle.png");
            Shot(cam, new Vector3(6, H(6, 112) + 3, 112), new Vector3(0, 4, 130), "forest_sanctuary.png");
            Shot(cam, new Vector3(50, H(50, -62) + 2.5f, -62), new Vector3(66, 3, -48), "forest_ruins.png");
            Shot(cam, new Vector3(-70, H(-70, -2) + 3, -2), new Vector3(-100, 8, -16), "forest_falls.png");
            Shot(cam, new Vector3(-6, H(-6, -30) + 2, -30), new Vector3(0, 2, -9), "forest_bridge.png");
            Shot(cam, new Vector3(-52, H(-52, 40) + 2.5f, 40), new Vector3(-64, 6, 58), "forest_grove.png");
            var map = Object.FindAnyObjectByType<LevelMap>();
            if (map && map.illustration) File.Copy(AssetDatabase.GetAssetPath(map.illustration), "Logs/Previews/forest_map.png", true);
            Debug.Log("LKTEST forest previews written");
        }

        public static void Menu()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
            var d = Object.FindAnyObjectByType<KingdomDiorama>();
            var cam = Camera.main; cam.fieldOfView = 42;
            d.SetGolden(1); d.SetCrystalsVisible(true);
            Shot(cam, d.menuCamera.position, d.menuLookAt.position, "menu_golden.png");
            Vector3 c = d.castle.position;
            Shot(cam, c + new Vector3(-70, 42, -105), c + Vector3.up * 26, "menu_castle.png");
            Shot(cam, c + new Vector3(0, 190, -230), c + new Vector3(0, -10, 60), "menu_overview.png");
            Shot(cam, c + new Vector3(-150, 70, -190), c + Vector3.up * 20, "menu_intro_start.png");
            Shot(cam, c + new Vector3(-210, 90, -230), c + Vector3.up * 40, "menu_ending_last.png");
            Shot(cam, new Vector3(-45, 48, -175), new Vector3(8, 22, -105), "menu_town.png");
            Shot(cam, new Vector3(-12, 44, -88), new Vector3(0, 46, -30), "menu_gate.png");
            for (int i = 0; i < 3; i++) { var l = d.landmarks[i].position; Vector3 dir = l - c; dir.y = 0; dir.Normalize(); Vector3 side = Vector3.Cross(Vector3.up, dir); Shot(cam, l - dir * 50 - side * 8 + Vector3.up * 22, l + Vector3.up * 8, "menu_landmark" + i + ".png"); }
            var a = d.adventurer; Shot(cam, a.position - a.forward * 5f + a.right * 1.2f + Vector3.up * 2.1f, a.position + a.forward * 40 + Vector3.up * 6, "menu_adventurer.png");
            d.SetGolden(0); d.SetCrystalsVisible(false);
            Shot(cam, d.menuCamera.position, d.menuLookAt.position, "menu_cursed.png");
            Debug.Log("LKTEST menu previews written");
        }

        /// <summary>Lists renderers whose material is missing or uses a shader that fails to compile (renders magenta).</summary>
        public static void AuditShaders()
        {
            foreach (var scene in new[] { "MysticForest", "MainMenu", "AncientCave", "LostTemple" })
            {
                string path = "Assets/Scenes/" + scene + ".unity";
                if (!System.IO.File.Exists(path)) continue;
                EditorSceneManager.OpenScene(path);
                var seen = new System.Collections.Generic.HashSet<string>();
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                    foreach (var m in r.sharedMaterials)
                    {
                        string key = m ? m.name : "<null> on " + r.name;
                        if (!seen.Add(key + r.GetType().Name)) continue;
                        bool bad = !m || !m.shader || !m.shader.isSupported || ShaderUtil.ShaderHasError(m.shader);
                        if (bad) Debug.Log("LKTEST bad material in " + scene + ": " + key + " (" + (m && m.shader ? m.shader.name : "no shader") + ") renderer " + r.name + " " + r.GetType().Name);
                    }
                var t = Object.FindAnyObjectByType<Terrain>();
                if (t)
                {
                    foreach (var d in t.terrainData.detailPrototypes) Debug.Log("LKTEST detail " + scene + ": " + (d.prototype ? d.prototype.name : d.prototypeTexture ? d.prototypeTexture.name : "?") + " mode " + d.renderMode + " valid " + d.Validate(out string err) + " " + err);
                    Debug.Log("LKTEST terrain " + scene + " detailDist " + t.detailObjectDistance + " density " + t.detailObjectDensity + " material " + (t.materialTemplate ? t.materialTemplate.shader.name : "none"));
                }
            }
            Debug.Log("LKTEST shader audit done");
        }

        public static void GrassTest()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MysticForest.unity");
            var cam = PreviewCamera(); var t = Object.FindAnyObjectByType<Terrain>();
            Vector3 p = new Vector3(2, ForestBuilder.Height(2, -114) + 1.6f, -114), look = new Vector3(4, ForestBuilder.Height(4, -104), -104);
            long total = 0; var dd = t.terrainData; for (int l = 0; l < dd.detailPrototypes.Length; l++) { var m = dd.GetDetailLayer(0, 0, dd.detailWidth, dd.detailHeight, l); foreach (var v in m) total += v; }
            int cx = (int)((p.x - t.transform.position.x) / dd.size.x * dd.detailWidth), cz = (int)((p.z - t.transform.position.z) / dd.size.z * dd.detailHeight);
            var near = dd.GetDetailLayer(Mathf.Max(0, cx - 20), Mathf.Max(0, cz - 20), 40, 40, 0); long nearSum = 0; foreach (var v in near) nearSum += v;
            Debug.Log("LKTEST grass total " + total + " near camera " + nearSum + " res " + dd.detailWidth);
            Shot(cam, p, look, "grass_on.png");
            t.detailObjectDistance = 0; Shot(cam, p, look, "grass_off.png");
            Debug.Log("LKTEST grass test done");
        }

        public static void Cave()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/AncientCave.unity");
            var cam = PreviewCamera();
            float H(float x, float z) => CaveBuilder.Height(x, z);
            Shot(cam, new Vector3(0, H(0, -9) + 2.4f, -9), new Vector3(0, 2, 14), "cave_entrance.png");
            Shot(cam, new Vector3(-3, 3.2f, 46), new Vector3(0, -1, 70), "cave_chasm.png");
            Shot(cam, new Vector3(0, 2.4f, 103), new Vector3(0, 2, 125), "cave_blades.png");
            Shot(cam, new Vector3(-10, 4.5f, 158), new Vector3(0, 1, 184), "cave_weights.png");
            Shot(cam, new Vector3(0, 3, 210), new Vector3(0, 1, 245), "cave_grotto.png");
            var ceiling = GameObject.Find("Cave ceiling"); if (ceiling) ceiling.SetActive(false);
            RenderSettings.fog = false;
            var top = new GameObject("Preview sun").AddComponent<Light>(); top.type = LightType.Directional; top.intensity = 1.5f; top.transform.rotation = Quaternion.Euler(55, 30, 0);
            Shot(cam, new Vector3(-90, 160, 40), new Vector3(0, 0, 120), "cave_overview.png");
            var map = Object.FindAnyObjectByType<LevelMap>();
            File.Copy("Assets/LostKingdomGenerated/Maps/AncientCave_Map.png", "Logs/Previews/cave_map.png", true);
            Debug.Log("LKTEST cave previews written");
        }

        public static void Temple()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LostTemple.unity");
            var cam = PreviewCamera();
            float H(float x, float z) => TempleBuilder.Height(x, z);
            Shot(cam, new Vector3(0, H(0, -125) + 2.4f, -125), new Vector3(0, 6, -60), "temple_approach.png");
            Shot(cam, new Vector3(-12, 5, -68), new Vector3(4, 1.5f, -40), "temple_court.png");
            Shot(cam, new Vector3(0, 2.6f, -14), new Vector3(0, 1.5f, 10), "temple_vents.png");
            Shot(cam, new Vector3(0, 3, 16), new Vector3(0, -1, 30), "temple_pit.png");
            Shot(cam, new Vector3(0, 2.6f, 38), new Vector3(0, 3, 56), "temple_logs.png");
            Shot(cam, new Vector3(0, 6, 66), new Vector3(0, 1, 92), "temple_hall.png");
            Shot(cam, new Vector3(-120, 140, -120), new Vector3(0, 0, -10), "temple_aerial.png");
            File.Copy("Assets/LostKingdomGenerated/Maps/LostTemple_Map.png", "Logs/Previews/temple_map.png", true);
            Debug.Log("LKTEST temple previews written");
        }
    }
}
