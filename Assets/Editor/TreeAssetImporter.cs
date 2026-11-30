using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LostKingdom.Editor
{
    /// <summary>Imports exported Mystic Forest trees, tunes their materials, and creates collider prefabs.</summary>
    public sealed class TreeAssetImporter : AssetPostprocessor
    {
        public const string ModelFolder = "Assets/Models/Trees";
        public const string PrefabFolder = "Assets/Prefabs/Trees";
        static readonly HashSet<string> PendingModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool callbackQueued;

        bool IsTreeModel => assetPath.StartsWith(ModelFolder + "/", StringComparison.OrdinalIgnoreCase);

        void OnPreprocessModel()
        {
            if (!IsTreeModel) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.generateSecondaryUV = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.External;
            importer.materialSearch = ModelImporterMaterialSearch.Everywhere;
            importer.meshCompression = ModelImporterMeshCompression.Off;
        }

        void OnPreprocessTexture()
        {
            if (!IsTreeModel) return;
            var importer = (TextureImporter)assetImporter;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            if (name.IndexOf("normal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("bump", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.EndsWith("_nor", StringComparison.OrdinalIgnoreCase))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
            }
            else if (name.IndexOf("albedo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("diffuse", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
            }
        }

        void OnPostprocessMaterial(Material material)
        {
            if (IsTreeModel) ConfigureTreeMaterial(material);
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!IsTreeModel) return;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i]) ConfigureTreeMaterial(materials[i]);
                renderer.sharedMaterials = materials;
            }
        }

        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            foreach (string path in importedAssets.Concat(movedAssets))
                if (path.StartsWith(ModelFolder + "/", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(Path.GetExtension(path), ".fbx", StringComparison.OrdinalIgnoreCase))
                    PendingModels.Add(path);

            if (PendingModels.Count == 0 || callbackQueued) return;
            callbackQueued = true;
            EditorApplication.delayCall += ProcessPendingModels;
        }

        static void ProcessPendingModels()
        {
            callbackQueued = false;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                callbackQueued = true;
                EditorApplication.delayCall += ProcessPendingModels;
                return;
            }
            string[] pending = PendingModels.ToArray();
            PendingModels.Clear();
            EnsureTreePrefabs(pending);
            ConfigureTreeMaterials();
        }

        /// <summary>Creates/updates one prefab for each FBX path. Also called by the one-click sync tool.</summary>
        public static int EnsureTreePrefabs(IEnumerable<string> modelPaths)
        {
            EnsureFolder("Assets", "Models");
            EnsureFolder("Assets/Models", "Trees");
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder(PrefabFolder.Substring(0, PrefabFolder.LastIndexOf('/')), "Trees");

            int created = 0;
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (string modelPath in modelPaths.Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)))
                {
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                    if (!model) continue;
                    string prefabPath = PrefabFolder + "/" + SafeName(Path.GetFileNameWithoutExtension(modelPath)) + ".prefab";
                    GameObject instance = PrefabUtility.InstantiatePrefab(model, previewScene) as GameObject;
                    if (!instance)
                    {
                        instance = UnityEngine.Object.Instantiate(model);
                        SceneManager.MoveGameObjectToScene(instance, previewScene);
                    }
                    instance.name = SafeName(Path.GetFileNameWithoutExtension(modelPath));

                    foreach (Collider oldCollider in instance.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(oldCollider);
                    var trunk = instance.AddComponent<CapsuleCollider>();
                    trunk.direction = 1;
                    trunk.radius = .35f;
                    trunk.center = new Vector3(0, 2.5f, 0);
                    trunk.height = 5f;

                    PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                    UnityEngine.Object.DestroyImmediate(instance);
                    created++;
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(previewScene); }
            AssetDatabase.SaveAssets();
            return created;
        }

        public static void ConfigureTreeMaterials()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { ModelFolder }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material) ConfigureTreeMaterial(material);
            }
            AssetDatabase.SaveAssets();
        }

        static void ConfigureTreeMaterial(Material material)
        {
            string name = material.name;
            bool bark = name.IndexOf("bark", StringComparison.OrdinalIgnoreCase) >= 0;
            bool leaves = name.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          name.IndexOf("leaves", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          name.IndexOf("foliage", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!bark && !leaves) return;

            Shader shader = FindPipelineShader();
            if (shader && material.shader != shader) material.shader = shader;
            string folder = ModelFolder;
            Texture2D albedo = FindTexture(folder, bark ? "Bark_Albedo" : "Leaf_Albedo", bark ? "bark_albedo" : "leaf_albedo");
            Texture2D normal = bark ? FindTexture(folder, "Bark_Normal", "bark_bump") : null;

            SetTexture(material, albedo, "_BaseMap", "_BaseColorMap", "_MainTex");
            SetTexture(material, normal, "_BumpMap", "_NormalMap");
            Color tint = bark ? new Color(.29f, .245f, .16f, 1) : new Color(.28f, .48f, .2f, 1);
            SetColor(material, tint, "_BaseColor", "_Color");
            SetFloat(material, bark ? .15f : .35f, "_Smoothness", "_Glossiness");
            material.enableInstancing = true;

            if (leaves)
            {
                material.doubleSidedGI = true;
                SetFloat(material, 0f, "_Cull", "_CullMode");
                SetFloat(material, 1f, "_AlphaClip", "_AlphaCutoffEnable");
                SetFloat(material, .4f, "_Cutoff", "_AlphaCutoff");
                material.EnableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_DOUBLESIDED_ON");
                if (material.HasProperty("_DoubleSidedEnable")) material.SetFloat("_DoubleSidedEnable", 1f);
                if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 0f);
                material.renderQueue = (int)RenderQueue.AlphaTest + 20;
            }
            if (normal) material.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
        }

        static Shader FindPipelineShader()
        {
            string pipeline = GraphicsSettings.currentRenderPipeline ? GraphicsSettings.currentRenderPipeline.GetType().Name : string.Empty;
            string shaderName = pipeline.IndexOf("HDRenderPipeline", StringComparison.OrdinalIgnoreCase) >= 0
                ? "HDRP/Lit"
                : GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset
                    ? "Universal Render Pipeline/Lit"
                    : "Standard";
            return Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }

        static Texture2D FindTexture(string root, params string[] names)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileNameWithoutExtension(path);
                foreach (string requested in names)
                    if (string.Equals(file, requested, StringComparison.OrdinalIgnoreCase) ||
                        file.StartsWith(requested + "_", StringComparison.OrdinalIgnoreCase))
                        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return null;
        }

        static void SetTexture(Material mat, Texture value, params string[] props)
        {
            if (!value) return;
            foreach (string prop in props) if (mat.HasProperty(prop)) { mat.SetTexture(prop, value); return; }
        }
        static void SetColor(Material mat, Color value, params string[] props)
        {
            foreach (string prop in props) if (mat.HasProperty(prop)) { mat.SetColor(prop, value); return; }
        }
        static void SetFloat(Material mat, float value, params string[] props)
        {
            foreach (string prop in props) if (mat.HasProperty(prop)) { mat.SetFloat(prop, value); return; }
        }
        static string SafeName(string value)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
            return value.Trim();
        }
        static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, child);
        }
    }
}
