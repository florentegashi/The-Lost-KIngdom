using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LostKingdom.Editor
{
    /// <summary>Builds standalone Unity prefabs from the new Blender FBXs and replaces every old Level 1 tree placement.</summary>
    public static class BlenderTreeSceneReplacement
    {
        const string ScenePath = "Assets/Scenes/MysticForest.unity";
        const string GroveName = "Mystic Forest outer grove v2"; // Kept for the existing runtime restoration guard.
        const string LegacyGroveName = "Mystic Forest previous pine grove";
        const string ImportedFolder = "Assets/Art/Trees/FBX";
        const string TextureFolder = "Assets/Art/Trees/Textures";
        const string MaterialFolder = "Assets/Art/Trees/Materials";
        const string PrefabFolder = "Assets/Prefabs/BlenderForestTrees";
        // A restrained forest palette prevents cold lighting from washing foliage to gray.
        static readonly Color[] LeafTints = {
            new(.17f,.30f,.14f), new(.19f,.32f,.15f), new(.13f,.25f,.13f), new(.17f,.29f,.15f),
            new(.20f,.31f,.17f), new(.23f,.34f,.17f), new(.19f,.31f,.18f), new(.18f,.29f,.16f),
            new(.92f,.86f,.72f), new(.21f,.30f,.16f), new(.90f,.84f,.70f), new(.22f,.34f,.18f)
        };
        static readonly Color[] BarkTints = {
            new(.73f,.60f,.43f), new(.73f,.60f,.43f), new(.68f,.55f,.40f), new(.68f,.55f,.40f),
            new(.70f,.57f,.42f), new(.70f,.57f,.42f), new(.82f,.79f,.66f), new(.65f,.51f,.37f),
            new(.68f,.53f,.39f), new(.63f,.50f,.36f), new(.65f,.52f,.39f), new(.75f,.72f,.60f)
        };
        static readonly string[] Species = {
            "ScotsPine_A", "ScotsPine_B", "NorwaySpruce_A", "NorwaySpruce_B", "AncientOak_A", "AncientOak_B",
            "SilverBirch_A", "TallBeech_A", "RedMaple_A", "ForestElm_A", "YoungRowan_A", "YoungAspen_A"
        };

        [MenuItem("LostKingdom/Replace Mystic Forest Trees With Blender Models")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ReplaceInScene();
        }

        [MenuItem("LostKingdom/Remove Thin Sapling Trees")]
        public static void RemoveThinSaplingTrees()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var saplings = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t => t && t.name.StartsWith("Blender forest tree ", StringComparison.Ordinal) &&
                    (t.name.IndexOf(" - YoungAspen_A", StringComparison.Ordinal) >= 0 ||
                     t.name.IndexOf(" - YoungRowan_A", StringComparison.Ordinal) >= 0))
                .ToArray();
            foreach (var sapling in saplings)
                if (sapling) Undo.DestroyObjectImmediate(sapling.gameObject);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"Removed {saplings.Length} thin Young Aspen/Rowan tree placements from Mystic Forest.");
        }

        public static void ReplaceInScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EnsureFolder("Assets", "Prefabs"); EnsureFolder("Assets/Prefabs", "BlenderForestTrees");
            EnsureFolder("Assets/Art/Trees", "Materials");
            ConfigureNormalTexture();
            var prefabs = BuildPrefabs();
            if (prefabs.Count != Species.Length)
                throw new InvalidOperationException($"Expected {Species.Length} Blender tree models but built {prefabs.Count}.");

            var grove = FindTransform(GroveName);
            var previous = FindTransform(LegacyGroveName);
            var placements = new List<TreeSite>();
            if (grove)
                foreach (Transform child in grove) placements.Add(new TreeSite(child.position, child.rotation));

            // Keep positions from any remaining visible legacy prefab trees outside the old groups.
            foreach (Transform item in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (!IsLegacyTreeName(item.name) || IsInside(item, grove) || IsInside(item, previous)) continue;
                if (item.GetComponent<MeshRenderer>() || item.GetComponentInChildren<MeshRenderer>())
                    placements.Add(new TreeSite(item.position, item.rotation));
            }

            DestroyTreeContainer(grove);
            DestroyTreeContainer(previous);
            RemoveStandaloneLegacyTrees();
            Physics.SyncTransforms();

            placements = FilterSafeAndUnique(placements);
            AddNaturalClusterSites(placements, 84);
            if (placements.Count < 60)
                throw new InvalidOperationException($"Only {placements.Count} safe tree sites were found; refusing to make a sparse replacement grove.");

            var root = new GameObject(GroveName);
            Undo.RegisterCreatedObjectUndo(root, "Replace Mystic Forest tree models");
            var scene = EditorSceneManager.GetActiveScene();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var random = new System.Random(392781);
            int placed = 0;
            for (int i = 0; i < placements.Count; i++)
            {
                int model = ChooseModel(i, placements[i].Position, random);
                var tree = PrefabUtility.InstantiatePrefab(prefabs[model], scene) as GameObject;
                if (!tree) continue;
                tree.name = "Blender forest tree " + (i + 1).ToString("000") + " - " + Species[model];
                tree.transform.SetParent(root.transform, true);
                Vector3 ground = SampleGround(placements[i].Position);
                tree.transform.SetPositionAndRotation(ground + Vector3.down * .15f, Quaternion.Euler(0, placements[i].Rotation.eulerAngles.y, 0));
                float scale = UnityEngine.Random.Range(.92f, 1.08f);
                if (Species[model].StartsWith("Young", StringComparison.Ordinal)) scale *= UnityEngine.Random.Range(.90f, 1.04f);
                tree.transform.localScale = Vector3.one * scale;
                placed++;
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            int legacyLeft = CountLegacyVisibleTrees(root.transform);
            int withLod = root.GetComponentsInChildren<LODGroup>(true).Length;
            int withSolidTrunkCollider = root.GetComponentsInChildren<CapsuleCollider>(true).Count(c => c.enabled && !c.isTrigger);
            string report = $"Blender tree replacement: {placed} new tree instances, {prefabs.Count} distinct Blender models; {withLod} LOD groups; {withSolidTrunkCollider} solid trunk capsules; {legacyLeft} visible old tree objects remain.";
            File.WriteAllText("Logs/BlenderTreeReplacementAudit.txt", report + Environment.NewLine + string.Join(Environment.NewLine, prefabs.Select(p => AssetDatabase.GetAssetPath(p))));
            if (legacyLeft > 0) Debug.LogError(report); else Debug.Log(report);
        }

        static List<GameObject> BuildPrefabs()
        {
            var result = new List<GameObject>();
            for (int i = 0; i < Species.Length; i++)
            {
                string name = Species[i];
                string modelPath = ImportedFolder + "/" + name + ".fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (!model) { Debug.LogError("Blender tree FBX did not import: " + modelPath); continue; }
                var bark = TreeMaterial(name + "_Bark", "Bark_Albedo.png", "Bark_Normal.png", BarkTints[i], .18f, false);
                bool conifer = name.Contains("Pine") || name.Contains("Spruce");
                string foliageTexture = conifer ? "Needle_Albedo_DarkGreen.png"
                    : name == "RedMaple_A" || name == "YoungRowan_A" ? "Leaf_Albedo_Brown.png" : "Leaf_Albedo_DarkGreen.png";
                var foliage = TreeMaterial(name + "_Foliage", foliageTexture, null, LeafTints[i], conifer ? .23f : .28f, true);
                var instance = PrefabUtility.InstantiatePrefab(model) as GameObject;
                if (!instance) continue;
                instance.name = "Forest_" + name;
                var renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
                foreach (var renderer in renderers)
                {
                    bool isBark = renderer.gameObject.name.IndexOf("Bark", StringComparison.OrdinalIgnoreCase) >= 0;
                    renderer.sharedMaterial = isBark ? bark : foliage;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                    renderer.allowOcclusionWhenDynamic = true;
                }
                float treeHeight = renderers.Select(r => r.bounds.max.y).DefaultIfEmpty(12).Max() - renderers.Select(r => r.bounds.min.y).DefaultIfEmpty(0).Min();
                var collider = instance.GetComponent<CapsuleCollider>();
                if (!collider) collider = instance.AddComponent<CapsuleCollider>();
                collider.direction = 1;
                collider.center = new Vector3(0, treeHeight * .49f, 0);
                collider.height = Mathf.Max(2f, treeHeight * .96f);
                collider.radius = TrunkRadius(name);
                collider.isTrigger = false; collider.enabled = true;
                var lod = instance.GetComponent<LODGroup>();
                if (!lod)
                {
                    Renderer[] lod0 = renderers.Where(r => r.gameObject.name.EndsWith("_LOD0", StringComparison.OrdinalIgnoreCase)).ToArray();
                    Renderer[] lod1 = renderers.Where(r => r.gameObject.name.EndsWith("_LOD1", StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (lod0.Length > 0)
                    {
                        lod = instance.AddComponent<LODGroup>();
                        lod.SetLODs(lod1.Length > 0 ? new[] { new LOD(.46f, lod0), new LOD(.07f, lod1) } : new[] { new LOD(.5f, lod0) });
                        lod.fadeMode = LODFadeMode.CrossFade; lod.animateCrossFading = true; lod.RecalculateBounds();
                    }
                }
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                string prefabPath = PrefabFolder + "/Forest_" + name + ".prefab";
                var saved = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                UnityEngine.Object.DestroyImmediate(instance);
                if (saved) result.Add(saved);
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        static Material TreeMaterial(string name, string albedoName, string normalName, Color tint, float smoothness, bool twoSided)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (!material) { material = new Material(shader) { name = name }; AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + albedoName);
            if (!albedo) throw new InvalidOperationException("Missing original Blender texture: " + albedoName);
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", albedo);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", albedo);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0);
            if (normalName != null)
            {
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + normalName);
                if (normal && material.HasProperty("_BumpMap")) { material.SetTexture("_BumpMap", normal); material.EnableKeyword("_NORMALMAP"); }
            }
            material.SetFloat("_Cull", twoSided ? (float)CullMode.Off : (float)CullMode.Back);
            material.doubleSidedGI = twoSided;
            if (twoSided) { material.SetFloat("_AlphaClip", 0); material.DisableKeyword("_ALPHATEST_ON"); }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static void ConfigureNormalTexture()
        {
            string path = TextureFolder + "/Bark_Normal.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) return;
            if (importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; importer.SaveAndReimport(); }
        }

        static List<TreeSite> FilterSafeAndUnique(List<TreeSite> input)
        {
            var result = new List<TreeSite>();
            foreach (var site in input)
            {
                var p = site.Position;
                if (!IsSafe(p)) continue;
                if (result.Any(existing => (existing.Position - p).sqrMagnitude < 25f)) continue;
                result.Add(site);
            }
            return result;
        }

        static void AddNaturalClusterSites(List<TreeSite> sites, int targetCount)
        {
            Vector2[] centers = { new(-34,8),new(34,14),new(-32,29),new(33,39),new(-35,54),new(34,66),new(-33,81),new(33,91),new(-35,-2),new(35,2),new(-40,117),new(40,124) };
            var rng = new System.Random(59317); int attempts=0;
            while (sites.Count < targetCount && attempts++ < 4500)
            {
                Vector2 c=centers[rng.Next(centers.Length)];
                var p=new Vector3(c.x+(float)(rng.NextDouble()*20-10),0,c.y+(float)(rng.NextDouble()*18-9));
                if (!IsSafe(p) || sites.Any(s=>(s.Position-p).sqrMagnitude<36f)) continue;
                sites.Add(new TreeSite(p,Quaternion.Euler(0,(float)rng.NextDouble()*360,0)));
            }
        }

        static bool IsSafe(Vector3 p)
        {
            if (p.z < -15 || p.z > 185 || Mathf.Abs(p.x)>54) return false;
            if (p.z >= 98 && p.z < 182) return false;
            float pathX=Mathf.Sin(p.z*.048f)*13f;
            if (Mathf.Abs(p.x-pathX)<14f) return false;
            if (OverlapsRockOrFallenTrunk(p)) return false;
            foreach (Transform item in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                string n=item.name.ToLowerInvariant();
                if (!(n.Contains("spawn") || n.Contains("player") || n.Contains("crystal") || n.Contains("portal") || n.Contains("checkpoint") || n.Contains("hazard"))) continue;
                if ((item.position-p).sqrMagnitude < 64f) return false;
            }
            return true;
        }

        static int ChooseModel(int index, Vector3 position, System.Random random)
        {
            // Species are distributed in loose ecological clusters, with a local mix at each boundary.
            int cluster=(Mathf.FloorToInt(Mathf.Abs(position.x)/13f)+Mathf.FloorToInt(Mathf.Abs(position.z)/21f))%4;
            int[] pools = cluster switch {
                0 => new[] {0,1,2,4,5,6},
                1 => new[] {2,3,4,7,9},
                2 => new[] {0,2,5,6,8},
                _ => new[] {1,3,4,7,8,9}
            };
            return pools[random.Next(pools.Length)];
        }

        static Vector3 SampleGround(Vector3 p)
        {
            // The playable forest entrance is a flat floor collider; a raycast against every
            // collider could pick a boulder top and incorrectly plant a tree on the rock.
            if (p.z < 98f)
            {
                var floor = GameObject.Find("Forest entrance ground");
                var floorCollider = floor ? floor.GetComponent<Collider>() : null;
                if (floorCollider && floorCollider.bounds.Contains(new Vector3(p.x, floorCollider.bounds.center.y, p.z)))
                    return new Vector3(p.x, floorCollider.bounds.max.y, p.z);
            }
            if (Physics.Raycast(p + Vector3.up*90f, Vector3.down, out var hit, 180f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return new Vector3(p.x,hit.point.y,p.z);
            return p;
        }

        static bool OverlapsRockOrFallenTrunk(Vector3 position)
        {
            var grove = FindTransform(GroveName);
            var previous = FindTransform(LegacyGroveName);
            foreach (var collider in Physics.OverlapSphere(position + Vector3.up * .65f, 1.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (!collider || IsInside(collider.transform, grove) || IsInside(collider.transform, previous)) continue;
                string name = collider.name.ToLowerInvariant();
                if (name.Contains("stone") || name.Contains("rock") || name.Contains("boulder") || name.Contains("windfallen") || name.Contains("tree trunk"))
                    return true;
            }
            return false;
        }

        static Transform FindTransform(string name) => UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).FirstOrDefault(t=>t.name==name);
        static bool IsInside(Transform item, Transform parent) => item && parent && (item==parent || item.IsChildOf(parent));
        static bool IsLegacyTreeName(string name) => name=="Low-poly pine" || name=="PineTree" || name=="Forest pine variation" || name.StartsWith("Realistic tree specimen",StringComparison.OrdinalIgnoreCase);
        static void DestroyTreeContainer(Transform root) { if (root) Undo.DestroyObjectImmediate(root.gameObject); }
        static void RemoveStandaloneLegacyTrees()
        {
            var all=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            var roots=all.Where(t=>IsLegacyTreeName(t.name) && (!t.parent || !IsLegacyTreeName(t.parent.name))).ToArray();
            foreach(var t in roots) if(t) Undo.DestroyObjectImmediate(t.gameObject);
        }
        static int CountLegacyVisibleTrees(Transform newRoot)
        {
            return UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude)
                .Where(t=>IsLegacyTreeName(t.name) && !IsInside(t,newRoot) && (t.GetComponent<MeshRenderer>() || t.GetComponentInChildren<MeshRenderer>())).Count();
        }
        static float TrunkRadius(string name)
        {
            if (name.Contains("Oak")) return .52f;
            if (name.Contains("Birch")) return .20f;
            if (name.Contains("Spruce")) return .26f;
            if (name.StartsWith("Young")) return .13f;
            if (name.Contains("Beech") || name.Contains("Elm")) return .36f;
            return .30f;
        }
        static void EnsureFolder(string parent,string child) { string path=parent+"/"+child; if(!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent,child); }
        readonly struct TreeSite
        {
            public readonly Vector3 Position; public readonly Quaternion Rotation;
            public TreeSite(Vector3 p,Quaternion r){Position=p;Rotation=r;}
        }
    }
}
