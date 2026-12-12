using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.Editor
{
    public static class MushroomCollectionSceneRepair
    {
        [MenuItem("LostKingdom/Repair Mystic Forest Mushroom Collection")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            const string scenePath = "Assets/Scenes/MysticForest.unity";
            if (EditorSceneManager.GetActiveScene().path != scenePath)
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            var roots = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t => t.name == "Glowing poisonous mushroom cluster" || t.name.StartsWith("Forest poison patch "))
                .ToArray();
            int repaired = 0;
            foreach (var root in roots)
            {
                var go = root.gameObject;
                Undo.RegisterCompleteObjectUndo(go, "Repair poison mushroom interaction");
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                if (!go.GetComponent<PoisonMushroom>()) go.AddComponent<PoisonMushroom>();
                var trigger = go.GetComponent<SphereCollider>();
                if (!trigger) trigger = go.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.center = Vector3.up * .47f;
                trigger.radius = .82f;
                var body = go.GetComponent<Rigidbody>();
                if (!body) body = go.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                repaired++;
            }

            ForestLevelUpgrade.UpgradePoisonMushroomVisuals();
            Physics.SyncTransforms();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            int targets = Object.FindObjectsByType<PoisonMushroom>(FindObjectsInactive.Include).Length;
            Debug.Log($"Mystic Forest mushroom repair: {repaired} clusters checked, {targets} poison contact triggers saved.");
            System.IO.File.WriteAllText("Logs/MysticForestMushroomRepair.txt", $"Clusters checked: {repaired}\nPoison contact triggers: {targets}\nControls required: none; poison is applied on contact.\n");
        }
    }
}
