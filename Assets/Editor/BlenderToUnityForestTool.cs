using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostKingdom;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LostKingdom.Editor
{
    /// <summary>Syncs Blender tree exports, creates prefabs, and scatters them on Mystic Forest ground.</summary>
    public sealed class BlenderToUnityForestTool : EditorWindow
    {
        const string ExportFolder = @"C:\LostKingdom_Exports\Trees";
        const string ScenePath = "Assets/Scenes/MysticForest.unity";
        const string GeneratedGroupName = "Environment_RealisticTrees";
        const int RandomSeed = 20481;
        static readonly string[] PreferredTrees = { "Tree_MysticOak_01", "Tree_AncientForest_02", "Tree_TallTimber_03" };
        int treeCount = 80;
        int randomSeed = RandomSeed;

        [MenuItem("LostKingdom/Import & Populate Forest Trees")]
        public static void ImportAndPopulate() => RunPipeline(80, RandomSeed);

        [MenuItem("LostKingdom/Forest Tree Tools")]
        static void OpenWindow()
        {
            var tool = GetWindow<BlenderToUnityForestTool>(true, "Mystic Forest Trees");
            tool.minSize = new Vector2(390, 190);
            tool.Show();
        }

        [MenuItem("LostKingdom/Clear Generated Trees")]
        public static void ClearFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            ClearGeneratedTrees(true);
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Blender → Unity Mystic Forest", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Source", ExportFolder);
            EditorGUILayout.LabelField("Level 1", ScenePath);
            treeCount = EditorGUILayout.IntSlider("Tree count", treeCount, 60, 100);
            randomSeed = EditorGUILayout.IntField("Random seed", randomSeed);
            EditorGUILayout.Space(8);
            if (GUILayout.Button("Import & Populate Forest Trees", GUILayout.Height(32))) RunPipeline(treeCount, randomSeed);
            if (GUILayout.Button("Clear Generated Trees")) ClearFromMenu();
            EditorGUILayout.HelpBox("Generated instances are saved under Environment_RealisticTrees. Clear and re-run to replace the scatter.", MessageType.Info);
        }

        static void RunPipeline(int requestedCount, int seed)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Exit Play Mode, then run LostKingdom > Import & Populate Forest Trees again.");
                return;
            }
            EnsureFolder("Assets", "Models");
            EnsureFolder("Assets/Models", "Trees");
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets/Prefabs", "Trees");

            int copied = SyncExports();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string[] modelPaths = AssetDatabase.FindAssets("t:Model", new[] { TreeAssetImporter.ModelFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).ToArray();
            int prefabsBuilt = TreeAssetImporter.EnsureTreePrefabs(modelPaths);
            TreeAssetImporter.ConfigureTreeMaterials();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            int placed = PopulateScene(requestedCount, seed);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log($"Tree pipeline complete: copied {copied} source files, prepared {prefabsBuilt} FBX prefabs, placed {placed}/{requestedCount} trees in Mystic Forest.");
        }

        static int SyncExports()
        {
            if (!Directory.Exists(ExportFolder))
            {
                Debug.LogWarning("Blender export folder not found: " + ExportFolder + ". Continuing with any tree FBXs already in Assets/Models/Trees.");
                return 0;
            }
            int copied = 0;
            foreach (string source in Directory.GetFiles(ExportFolder, "*", SearchOption.TopDirectoryOnly)
                         .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".png", StringComparison.OrdinalIgnoreCase)))
            {
                string destination = Path.Combine(TreeAssetImporter.ModelFolder, Path.GetFileName(source)).Replace('\\', '/');
                bool shouldCopy = !File.Exists(destination) || new FileInfo(source).Length != new FileInfo(destination).Length ||
                                  File.GetLastWriteTimeUtc(source) > File.GetLastWriteTimeUtc(destination);
                if (!shouldCopy) continue;
                File.Copy(source, destination, true);
                copied++;
            }
            return copied;
        }

        static int PopulateScene(int requestedCount, int seed)
        {
            ClearGeneratedTrees(false);
            Scene scene = EditorSceneManager.GetActiveScene();
            var prefabs = LoadPreferredPrefabs();
            if (prefabs.Length == 0)
            {
                Debug.LogError("No tree prefabs found in " + TreeAssetImporter.PrefabFolder + ". Import at least one FBX tree first.");
                return 0;
            }
            if (prefabs.Length < PreferredTrees.Length)
                Debug.LogWarning("One or more preferred tree prefabs are missing. The scatter will use the available tree prefabs.");

            var surfaces = GatherGroundSurfaces();
            if (surfaces.Count == 0)
            {
                Debug.LogError("Could not find the Mystic Forest Terrain or a large ground/shelf collider to place trees on.");
                return 0;
            }

            var root = new GameObject(GeneratedGroupName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Populate Mystic Forest trees");
            var existingTrees = FindExistingTrees();
            var forbiddenPoints = FindExclusionPoints();
            var spawned = new List<Vector3>(requestedCount);
            Bounds totalBounds = surfaces[0].Collider.bounds;
            for (int i = 1; i < surfaces.Count; i++) totalBounds.Encapsulate(surfaces[i].Collider.bounds);

            UnityEngine.Random.State oldState = UnityEngine.Random.state;
            UnityEngine.Random.InitState(seed);
            int attempts = 0;
            try
            {
                while (spawned.Count < requestedCount && attempts++ < requestedCount * 180)
                {
                    float x = UnityEngine.Random.Range(totalBounds.min.x, totalBounds.max.x);
                    float z = UnityEngine.Random.Range(totalBounds.min.z, totalBounds.max.z);
                    if (!IsForestPlacementZone(x, z) || IsNearPath(x, z) || IsNearExclusion(x, z, forbiddenPoints, 4f)) continue;
                    if (!TrySampleGround(surfaces, x, z, out RaycastHit hit) || hit.normal.y < .55f) continue;
                    Vector3 position = hit.point + Vector3.down * .15f;
                    if (IsNearExclusion(position.x, position.z, forbiddenPoints, 4f)) continue;
                    if (IsNearAny(position, spawned, 5f) || IsNearAny(position, existingTrees, 4.2f)) continue;

                    GameObject prefab = prefabs[UnityEngine.Random.Range(0, prefabs.Length)];
                    var instance = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
                    if (!instance) continue;
                    instance.transform.SetParent(root.transform, true);
                    instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0));
                    float scale = UnityEngine.Random.Range(.85f, 1.25f);
                    instance.transform.localScale = Vector3.one * scale;
                    Undo.RegisterCreatedObjectUndo(instance, "Place realistic Mystic Forest tree");
                    spawned.Add(position);
                }
            }
            finally
            {
                UnityEngine.Random.state = oldState;
                foreach (var surface in surfaces) if (surface.TemporaryCollider) UnityEngine.Object.DestroyImmediate(surface.TemporaryCollider);
                Physics.SyncTransforms();
            }
            Selection.activeGameObject = root;
            return spawned.Count;
        }

        static GameObject[] LoadPreferredPrefabs()
        {
            var all = AssetDatabase.FindAssets("t:Prefab", new[] { TreeAssetImporter.PrefabFolder })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .Where(p => p).ToArray();
            var preferred = new List<GameObject>();
            foreach (string name in PreferredTrees)
            {
                var match = all.FirstOrDefault(p => string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase));
                if (match) preferred.Add(match);
            }
            return preferred.Count == PreferredTrees.Length ? preferred.ToArray() : all;
        }

        sealed class GroundSurface
        {
            public Collider Collider;
            public MeshCollider TemporaryCollider;
        }

        static List<GroundSurface> GatherGroundSurfaces()
        {
            var surfaces = new List<GroundSurface>();
            foreach (Terrain terrain in UnityEngine.Object.FindObjectsByType<Terrain>())
            {
                if (!terrain.gameObject.activeInHierarchy || !terrain.terrainData) continue;
                var collider = terrain.GetComponent<TerrainCollider>();
                if (collider && collider.enabled) surfaces.Add(new GroundSurface { Collider = collider });
            }

            foreach (Collider collider in UnityEngine.Object.FindObjectsByType<Collider>())
            {
                if (!collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy || !IsGroundName(collider.name)) continue;
                if (collider.bounds.size.x < 8f || collider.bounds.size.z < 8f || surfaces.Any(s => s.Collider == collider)) continue;
                surfaces.Add(new GroundSurface { Collider = collider });
            }

            // Generated level floors use rendered mesh overlays without colliders; query those exact meshes temporarily.
            foreach (MeshRenderer renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || !IsGroundName(renderer.name) ||
                    renderer.bounds.size.x < 8f || renderer.bounds.size.z < 8f) continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh || surfaces.Any(s => s.Collider && s.Collider.gameObject == renderer.gameObject)) continue;
                var temporary = renderer.gameObject.AddComponent<MeshCollider>();
                temporary.sharedMesh = filter.sharedMesh;
                surfaces.Add(new GroundSurface { Collider = temporary, TemporaryCollider = temporary });
            }
            Physics.SyncTransforms();
            return surfaces;
        }

        static bool IsGroundName(string value)
        {
            string name = value.ToLowerInvariant();
            return name.Contains("ground") || name.Contains("shelf") || name.Contains("terrain") || name.Contains("floor");
        }

        static bool TrySampleGround(List<GroundSurface> surfaces, float x, float z, out RaycastHit bestHit)
        {
            bestHit = default;
            bool found = false;
            var ray = new Ray(new Vector3(x, 1000f, z), Vector3.down);
            foreach (var surface in surfaces)
            {
                if (!surface.Collider || !surface.Collider.Raycast(ray, out RaycastHit hit, 2000f)) continue;
                if (!found || hit.point.y > bestHit.point.y) { bestHit = hit; found = true; }
            }
            return found;
        }

        static bool IsForestPlacementZone(float x, float z)
        {
            if (z >= 98f && z < 164f) return false; // The ravine is a traversal route, not a forest floor.
            if (z >= 164f && z < 182f && Mathf.Abs(x) < 12f) return false; // Keep the shrine approach and chasm clear.
            if (z >= 182f && Mathf.Abs(x) < 5f) return false; // Keep the north exit lane open.
            return true;
        }

        static bool IsNearPath(float x, float z)
        {
            if (z < 0f || z > 98f) return false;
            float center = Mathf.Sin(z * .048f) * 13f + (Mathf.PerlinNoise(z * .035f, 31f) - .5f) * .9f;
            return Mathf.Abs(x - center) < 7.8f; // Road half-width plus a clear four-metre shoulder.
        }

        static List<Vector3> FindExclusionPoints()
        {
            var points = new List<Vector3>();
            foreach (Transform item in UnityEngine.Object.FindObjectsByType<Transform>())
            {
                string name = item.name.ToLowerInvariant();
                if (name == "aren" || name.Contains("player spawn") || name.Contains("checkpoint") ||
                    name.Contains("crystal") || name.Contains("portal") || name.Contains("poison") ||
                    name.Contains("swamp") || name.Contains("hazard")) points.Add(item.position);
            }
            return points;
        }

        static List<Vector3> FindExistingTrees()
        {
            var result = new List<Vector3>();
            foreach (Transform item in UnityEngine.Object.FindObjectsByType<Transform>())
            {
                string name = item.name.ToLowerInvariant();
                if (name.Contains("tree") || name.Contains("pine")) result.Add(item.position);
            }
            return result;
        }

        static bool IsNearExclusion(float x, float z, List<Vector3> points, float radius)
        {
            float sqr = radius * radius;
            foreach (Vector3 point in points)
                if ((point - new Vector3(x, point.y, z)).sqrMagnitude < sqr) return true;
            return false;
        }
        static bool IsNearAny(Vector3 point, List<Vector3> others, float radius)
        {
            float sqr = radius * radius;
            foreach (Vector3 other in others)
                if ((point - other).sqrMagnitude < sqr) return true;
            return false;
        }

        static void ClearGeneratedTrees(bool saveScene)
        {
            GameObject root = GameObject.Find(GeneratedGroupName);
            if (!root) return;
            var scene = root.scene;
            Undo.DestroyObjectImmediate(root);
            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene && scene == EditorSceneManager.GetActiveScene()) EditorSceneManager.SaveScene(scene);
        }

        static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, child);
        }
    }

}
