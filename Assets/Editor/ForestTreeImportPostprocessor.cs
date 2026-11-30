using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LostKingdom.Editor
{
    /// <summary>Prepares generated Blender tree FBXs without touching gameplay scenes.</summary>
    public sealed class ForestTreeImportPostprocessor : AssetPostprocessor
    {
        bool IsTreeAsset => assetPath.StartsWith("Assets/Art/Trees/", StringComparison.OrdinalIgnoreCase) ||
                            assetPath.StartsWith("Assets/ExternalAssets/Trees/", StringComparison.OrdinalIgnoreCase);

        void OnPreprocessModel()
        {
            if (!IsTreeAsset) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialSearch = ModelImporterMaterialSearch.Everywhere;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.isReadable = false;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!IsTreeAsset) return;

            // The small downward offset embeds the imported root slightly into uneven ground.
            root.transform.localPosition += Vector3.down * .2f;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Renderer[] lod0 = RenderersFor(renderers, "_LOD0");
            Renderer[] lod1 = RenderersFor(renderers, "_LOD1");
            Renderer[] lod2 = RenderersFor(renderers, "_LOD2");
            if (lod0.Length > 0)
            {
                var group = root.GetComponent<LODGroup>() ?? root.AddComponent<LODGroup>();
                var lods = lod1.Length > 0 && lod2.Length > 0
                    ? new[] { new LOD(.52f, lod0), new LOD(.2f, lod1), new LOD(.065f, lod2) }
                    : lod1.Length > 0
                        ? new[] { new LOD(.45f, lod0), new LOD(.08f, lod1) }
                        : new[] { new LOD(.5f, lod0) };
                group.fadeMode = LODFadeMode.CrossFade;
                group.animateCrossFading = true;
                group.SetLODs(lods);
                group.RecalculateBounds();
            }

            // A single capsule on the prefab root approximates the trunk and keeps
            // branches and foliage non-solid. The imported tree meshes remain static.
            if (renderers.Length > 0 && !root.GetComponent<CapsuleCollider>())
            {
                var bounds = renderers.Where(r => r && r.enabled).Select(r => r.bounds)
                    .Aggregate((a, b) => { a.Encapsulate(b); return a; });
                float rootScale = Mathf.Max(.001f, Mathf.Abs(root.transform.lossyScale.y));
                float horizontalScale = Mathf.Max(.001f, Mathf.Max(Mathf.Abs(root.transform.lossyScale.x), Mathf.Abs(root.transform.lossyScale.z)));
                var collider = root.AddComponent<CapsuleCollider>();
                collider.direction = 1;
                collider.center = root.transform.InverseTransformPoint(bounds.center);
                collider.height = Mathf.Max(.5f, bounds.size.y / rootScale);
                collider.radius = TrunkRadius(root.name) / horizontalScale;
            }
        }

        void OnPostprocessMaterial(Material material)
        {
            if (!IsTreeAsset) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return;

            Texture baseTexture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
            if (!baseTexture && material.HasProperty("_MainTex")) baseTexture = material.GetTexture("_MainTex");
            Texture normalTexture = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
            Color tint = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
            bool foliage = material.name.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           material.name.IndexOf("needle", StringComparison.OrdinalIgnoreCase) >= 0;

            material.shader = shader;
            material.enableInstancing = true;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", baseTexture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (normalTexture && material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normalTexture);
                material.EnableKeyword("_NORMALMAP");
            }
            if (!foliage) return;

            material.SetFloat("_Surface", 0f);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", .48f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest + 20;
        }

        static Renderer[] RenderersFor(Renderer[] renderers, string suffix)
            => renderers.Where(r => r && r.gameObject.name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)).ToArray();

        static float TrunkRadius(string treeName)
        {
            string name = treeName.ToLowerInvariant();
            if (name.Contains("birch")) return .17f;
            if (name.Contains("young")) return .09f;
            if (name.Contains("oak") || name.Contains("widecanopy")) return .48f;
            if (name.Contains("spruce")) return .24f;
            return .3f;
        }
    }
}
