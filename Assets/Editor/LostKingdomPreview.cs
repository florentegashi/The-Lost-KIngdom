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
            cam.Render();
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
    }
}
