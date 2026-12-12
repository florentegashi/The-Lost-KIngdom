using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LostKingdom.EditorTools
{
    /// <summary>
    /// Assembles the playable adventurer from the CC0 Quaternius assets:
    /// base body (head and hands kept), ranger outfit rebound to the same skeleton, beard,
    /// URP materials, and an Animator Controller built from the Universal Animation Library.
    /// Output: Assets/Prefabs/Adventurer.prefab and Assets/Animations/Adventurer.controller.
    /// </summary>
    public static class AdventurerBuilder
    {
        const string Q = "Assets/ExternalAssets/Character/Quaternius/";
        const string Out = "Assets/LostKingdomGenerated/Character/";
        public const string PrefabPath = "Assets/Prefabs/Adventurer.prefab";
        public const string ControllerPath = "Assets/Animations/Adventurer.controller";

        [MenuItem("The Lost Kingdom/Build/Adventurer Character")]
        public static void Build()
        {
            Directory.CreateDirectory(Out);
            Directory.CreateDirectory("Assets/Animations");
            var controller = BuildController();

            var bodyModel = AssetDatabase.LoadAssetAtPath<GameObject>(Q + "Models/Superhero_Male_FullBody.fbx");
            var outfitModel = AssetDatabase.LoadAssetAtPath<GameObject>(Q + "Models/Male_Ranger.fbx");
            var beardModel = AssetDatabase.LoadAssetAtPath<GameObject>(Q + "Hair/Hair_Beard.fbx");
            var hairModel = AssetDatabase.LoadAssetAtPath<GameObject>(Q + "Hair/Hair_SimpleParted.fbx");

            var root = (GameObject)Object.Instantiate(bodyModel);
            root.name = "Adventurer";
            var bones = root.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());

            var skin = MakeLit("Adventurer skin", Q + "Textures/T_Superhero_Male_Light.png", Q + "Textures/T_Superhero_Male_Normal.png", roughness: Q + "Textures/T_Superhero_Male_Roughness.png");
            var cloth = MakeLit("Adventurer ranger outfit", Q + "Textures/T_Ranger_BaseColor.png", Q + "Textures/T_Ranger_Normal.png", orm: Q + "Textures/T_Ranger_ORM.png", tint: new Color(.8f, .82f, .76f));
            var hair = MakeLit("Adventurer hair", Q + "Textures/T_Hair_1_BaseColor.png", Q + "Textures/T_Hair_1_Normal.png", smoothness: .25f, alphaClip: true, tint: new Color(.32f, .22f, .14f));
            var eye = MakeLit("Adventurer eyes", Q + "Textures/T_Eye_Brown.png", Q + "Textures/T_Eye_Normal.png", smoothness: .85f);

            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.name.ToLowerInvariant();
                if (n.Contains("eyebrow")) smr.sharedMaterial = hair;
                else if (n.Contains("eye")) smr.sharedMaterial = eye;
                else
                {
                    smr.sharedMesh = KeepExposedSkin(smr);
                    smr.sharedMaterial = skin;
                }
                smr.updateWhenOffscreen = false;
            }

            var outfitInstance = (GameObject)Object.Instantiate(outfitModel);
            foreach (var part in outfitInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var copy = Rebind(part, root.transform, bones);
                copy.sharedMaterial = cloth;
                int size = copy.sharedMesh.GetBlendShapeIndex("Size");
                if (size >= 0) copy.SetBlendShapeWeight(size, 100);
            }
            Object.DestroyImmediate(outfitInstance);

            foreach (var model in new[] { beardModel })
            {
                if (!model) continue;
                var inst = (GameObject)Object.Instantiate(model);
                foreach (var part in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Rebind(part, root.transform, bones).sharedMaterial = hair;
                Object.DestroyImmediate(inst);
            }

            var animator = root.GetComponent<Animator>();
            if (!animator) animator = root.AddComponent<Animator>();
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(Q + "Models/Superhero_Male_FullBody.fbx").OfType<Avatar>().First();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            AttachSword(bones);

            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true; }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("LKTEST Adventurer prefab built: " + PrefabPath);
        }

/// <summary>A plain arming sword held in the right fist: the blade leaves the fist on the thumb side.</summary>
        static void AttachSword(Dictionary<string, Transform> bones)
        {
            if (!bones.TryGetValue("hand_r", out var hand) || !bones.TryGetValue("index_01_r", out var index) || !bones.TryGetValue("pinky_01_r", out var pinky) || !bones.TryGetValue("middle_01_r", out var middle)) { Debug.LogWarning("LKTEST sword: hand bones missing"); return; }
            Vector3 blade = (index.position - pinky.position).normalized;
            Vector3 fingers = (middle.position - hand.position).normalized;
            var sword = new GameObject("Sword").transform;
            sword.position = Vector3.Lerp(hand.position, middle.position, .75f) + Vector3.Cross(fingers, blade).normalized * -.025f;
            sword.rotation = Quaternion.LookRotation(fingers, blade);
            sword.SetParent(hand, true);
            var steel = WorldKit.Plain("Sword steel", new Color(.62f, .64f, .66f), .72f, .9f);
            var leather = WorldKit.Plain("Sword grip", new Color(.18f, .11f, .07f), .25f);
            var brass = WorldKit.Plain("Sword brass", new Color(.55f, .42f, .22f), .55f, .8f);
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var cyl = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx"); var ball = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            void Part(string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
            {
                var go = new GameObject(name); go.transform.SetParent(sword, false); go.transform.localPosition = pos; go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            Part("Grip", cyl, leather, new Vector3(0, .02f, 0), new Vector3(.032f, .075f, .032f));
            Part("Pommel", ball, brass, new Vector3(0, -.065f, 0), Vector3.one * .05f);
            Part("Crossguard", cube, brass, new Vector3(0, .105f, 0), new Vector3(.03f, .028f, .2f));
            Part("Blade", cube, steel, new Vector3(0, .5f, 0), new Vector3(.012f, .76f, .05f));
            Part("Blade tip", cube, steel, new Vector3(0, .89f, 0), new Vector3(.01f, .05f, .03f));
        }

        static SkinnedMeshRenderer Rebind(SkinnedMeshRenderer source, Transform root, Dictionary<string, Transform> bones)
        {
            var go = new GameObject(source.name);
            go.transform.SetParent(root, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = source.sharedMesh;
            smr.bones = source.bones.Select(b => b && bones.TryGetValue(b.name, out var t) ? t : null).ToArray();
            smr.rootBone = source.rootBone && bones.TryGetValue(source.rootBone.name, out var rb) ? rb : root;
            smr.localBounds = source.localBounds;
            return smr;
        }

        /// <summary>Removes body triangles hidden under the outfit so the skin never pokes through clothing.</summary>
        static Mesh KeepExposedSkin(SkinnedMeshRenderer smr)
        {
            var source = smr.sharedMesh;
            var path = Out + "Adventurer_ExposedSkin.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var mesh = Object.Instantiate(source);
            mesh.name = "Adventurer exposed skin";
            var weights = source.boneWeights;
            var boneNames = smr.bones.Select(b => b ? b.name.ToLowerInvariant() : "").ToArray();
            string[] keep = { "head", "neck", "hand", "thumb", "index", "middle", "ring", "pinky", "jaw", "eye" };
            bool Keep(int v)
            {
                var w = weights[v];
                int b = w.boneIndex0;
                string n = b < boneNames.Length ? boneNames[b] : "";
                return keep.Any(k => n.Contains(k));
            }
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = source.GetTriangles(s);
                var kept = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                    if (Keep(tris[i]) || Keep(tris[i + 1]) || Keep(tris[i + 2])) { kept.Add(tris[i]); kept.Add(tris[i + 1]); kept.Add(tris[i + 2]); }
                mesh.SetTriangles(kept, s);
            }
            if (existing) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); return existing; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Material MakeLit(string name, string albedo, string normal, string orm = null, string roughness = null, float smoothness = .35f, bool alphaClip = false, Color? tint = null)
        {
            var path = Out + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
            mat.SetColor("_BaseColor", tint ?? Color.white);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
            if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", 1); }
            mat.SetFloat("_Smoothness", smoothness);
            string packed = orm != null ? PackFromORM(orm, name) : roughness != null ? PackFromRoughness(roughness, name) : null;
            if (packed != null)
            {
                mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(packed));
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Smoothness", 1);
            }
            if (orm != null)
            {
                var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(Out + name + "_AO.png");
                if (ao) { mat.SetTexture("_OcclusionMap", ao); mat.EnableKeyword("_OCCLUSIONMAP"); mat.SetFloat("_OcclusionStrength", 1); }
            }
            if (alphaClip) { mat.SetFloat("_AlphaClip", 1); mat.SetFloat("_Cutoff", .4f); mat.EnableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 0); }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // URP Lit reads metallic from R and smoothness from A of _MetallicGlossMap, and occlusion from G of _OcclusionMap.
        static string PackFromORM(string ormPath, string name)
        {
            var src = ReadableCopy(ormPath);
            int w = src.width, h = src.height;
            var px = src.GetPixels();
            var mg = new Color[px.Length]; var ao = new Color[px.Length];
            for (int i = 0; i < px.Length; i++) { mg[i] = new Color(px[i].b, 0, 0, 1 - px[i].g); ao[i] = new Color(px[i].r, px[i].r, px[i].r, 1); }
            string mgPath = Out + name + "_MetalGloss.png", aoPath = Out + name + "_AO.png";
            WriteLinear(mgPath, w, h, mg); WriteLinear(aoPath, w, h, ao);
            return mgPath;
        }

        static string PackFromRoughness(string roughPath, string name)
        {
            var src = ReadableCopy(roughPath);
            var px = src.GetPixels();
            var mg = new Color[px.Length];
            for (int i = 0; i < px.Length; i++) mg[i] = new Color(0, 0, 0, 1 - px[i].r);
            string mgPath = Out + name + "_MetalGloss.png";
            WriteLinear(mgPath, src.width, src.height, mg);
            return mgPath;
        }

        static Texture2D ReadableCopy(string path)
        {
            var bytes = File.ReadAllBytes(path);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            tex.LoadImage(bytes);
            if (tex.width > 1024)
            {
                var rt = RenderTexture.GetTemporary(1024, 1024, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(tex, rt);
                var small = new Texture2D(1024, 1024, TextureFormat.RGBA32, false, true);
                var prev = RenderTexture.active; RenderTexture.active = rt; small.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); small.Apply(); RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                return small;
            }
            return tex;
        }

        static void WriteLinear(string path, int w, int h, Color[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false; importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        // ---------------- animator ----------------
        static AnimationClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(Q + "Animations/UAL1_Standard.fbx").OfType<AnimationClip>().FirstOrDefault(c => c.name == "Armature|" + name);
            if (!clip) Debug.LogError("Missing animation clip " + name);
            return clip;
        }

        public static AnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ac.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            foreach (var t in new[] { "Jump", "Land", "Interact", "Collect", "Hit", "Attack" }) ac.AddParameter(t, AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ac.parameters = ac.parameters.Select(p => { if (p.name == "Grounded") p.defaultBool = true; return p; }).ToArray();

            var sm = ac.layers[0].stateMachine;
            var locomotion = ac.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed";
            tree.AddChild(Clip("Idle_Loop"), 0f);
            tree.AddChild(Clip("Walk_Loop"), .35f);
            tree.AddChild(Clip("Jog_Fwd_Loop"), .72f);
            tree.AddChild(Clip("Sprint_Loop"), 1f);
            sm.defaultState = locomotion;

            var jumpStart = sm.AddState("Jump Start"); jumpStart.motion = Clip("Jump_Start"); jumpStart.speed = 1.6f;
            var air = sm.AddState("Airborne"); air.motion = Clip("Jump_Loop");
            var land = sm.AddState("Land"); land.motion = Clip("Jump_Land"); land.speed = 1.5f;
            var interact = sm.AddState("Interact"); interact.motion = Clip("Interact"); interact.speed = 1.5f;
            var collect = sm.AddState("Collect"); collect.motion = Clip("PickUp_Table"); collect.speed = 1f;
            var hit = sm.AddState("Hit"); hit.motion = Clip("Hit_Chest");
            var death = sm.AddState("Death"); death.motion = Clip("Death01");
            var attack = sm.AddState("Sword attack"); attack.motion = Clip("Sword_Attack"); attack.speed = 1.7f;

            AnimatorStateTransition T(AnimatorState from, AnimatorState to, float duration, bool exit = false, float exitTime = .9f)
            {
                var tr = from.AddTransition(to); tr.duration = duration; tr.hasExitTime = exit; tr.exitTime = exitTime; tr.hasFixedDuration = true; return tr;
            }

            var any = sm.AddAnyStateTransition(jumpStart); any.duration = .08f; any.hasExitTime = false; any.AddCondition(AnimatorConditionMode.If, 0, "Jump"); any.canTransitionToSelf = false;
            T(jumpStart, air, .15f, true, .6f);
            var fall = T(locomotion, air, .22f); fall.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded"); fall.AddCondition(AnimatorConditionMode.Less, -3.5f, "VerticalSpeed");
            var toLand = T(air, land, .08f); toLand.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            var jsLand = T(jumpStart, land, .1f); jsLand.AddCondition(AnimatorConditionMode.If, 0, "Land");
            var landMove = T(land, locomotion, .18f); landMove.AddCondition(AnimatorConditionMode.Greater, .2f, "Speed");
            T(land, locomotion, .2f, true, .55f);
            var toInteract = T(locomotion, interact, .15f); toInteract.AddCondition(AnimatorConditionMode.If, 0, "Interact");
            T(interact, locomotion, .25f, true, .7f);
            var toCollect = sm.AddAnyStateTransition(collect); toCollect.duration = .15f; toCollect.hasExitTime = false; toCollect.AddCondition(AnimatorConditionMode.If, 0, "Collect"); toCollect.canTransitionToSelf = false;
            T(collect, locomotion, .3f, true, .85f);
            var toHit = sm.AddAnyStateTransition(hit); toHit.duration = .08f; toHit.hasExitTime = false; toHit.AddCondition(AnimatorConditionMode.If, 0, "Hit"); toHit.canTransitionToSelf = false;
            T(hit, locomotion, .2f, true, .8f);
            var toAttack = sm.AddAnyStateTransition(attack); toAttack.duration = .06f; toAttack.hasExitTime = false; toAttack.AddCondition(AnimatorConditionMode.If, 0, "Attack"); toAttack.canTransitionToSelf = true;
            T(attack, locomotion, .2f, true, .8f);
            var toDeath = sm.AddAnyStateTransition(death); toDeath.duration = .2f; toDeath.hasExitTime = false; toDeath.AddCondition(AnimatorConditionMode.If, 0, "Dead"); toDeath.canTransitionToSelf = false;
            var revive = T(death, locomotion, .3f); revive.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");

            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            return ac;
        }
    }
}
