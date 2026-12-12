using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.Editor
{
    public static class MysticForestCheckpointCleanup
    {
        const string ScenePath = "Assets/Scenes/MysticForest.unity";

        [MenuItem("LostKingdom/Remove Old Mystic Forest Checkpoints")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var oldCheckpointRoots = Object.FindObjectsByType<ForestCheckpoint>(FindObjectsInactive.Include)
                .Select(checkpoint => checkpoint.gameObject)
                .Distinct()
                .ToArray();
            int oldCount = oldCheckpointRoots.Length;
            foreach (var root in oldCheckpointRoots)
                if (root) Object.DestroyImmediate(root);

            int leftoverWisps = 0;
            foreach (var transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (transform.name != "Checkpoint wisp") continue;
                Object.DestroyImmediate(transform.gameObject);
                leftoverWisps++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/MysticForestCheckpointCleanup.txt",
                $"Old checkpoint objects removed: {oldCount}\nStray checkpoint sphere markers removed: {leftoverWisps}\nCheckpoint rule: respawn at the latest collected light crystal; use game start until the first crystal is collected.\n");
            Debug.Log($"Mystic Forest checkpoint cleanup: removed {oldCount} old checkpoint objects and {leftoverWisps} remaining sphere markers.");
        }
    }
}
