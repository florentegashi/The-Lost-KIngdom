using System.IO;
using System.Linq;
using LostKingdom;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.Editor
{
    public static class MysticForestPhysicsRepair
    {
        const string ScenePath = "Assets/Scenes/MysticForest.unity";

        [MenuItem("LostKingdom/Repair Mystic Forest Rock Collisions")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Repair Mystic Forest rock collisions");
            BlenderTreeSceneReplacement.ReplaceInScene();
            MysticForestVisualRedesign.UpgradePlayerAppearance();
            ForestLevelUpgrade.RepairSolidRockColliders();
            ConfigurePlayerCollision();
            AssetDatabase.SaveAssets();

            int rocks = CountSceneRocks();
            int withoutSolidColliders = Object.FindObjectsByType<Transform>()
                .Where(IsRockVisual)
                .Count(t => !t.GetComponent<Collider>() || !t.GetComponent<Collider>().enabled || t.GetComponent<Collider>().isTrigger);
            int treeInstances = GameObject.Find("Mystic Forest outer grove v2")?.transform.childCount ?? 0;
            int treeVariants = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/BlenderForestTrees" }).Length;
            var player = GameObject.Find("Aren"); var controller = player ? player.GetComponent<CharacterController>() : null;
            var (directionsChecked, directionsBlocked) = AuditRockApproaches(controller);
            bool playerLayerIgnored = player && Physics.GetIgnoreLayerCollision(player.layer, 0);
            string report = $"Mystic Forest repair: {rocks} rocks inspected; {withoutSolidColliders} missing/trigger/disabled colliders; capsule casts blocked {directionsBlocked}/{directionsChecked} rock approaches; player layer ignored by rock layer: {playerLayerIgnored}; {treeInstances} tree instances refreshed from {treeVariants} variants; adventurer details refreshed.";
            if (withoutSolidColliders > 0) Debug.LogError(report);
            else Debug.Log(report);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            File.WriteAllText("Logs/RockCollisionAudit.txt", report + System.Environment.NewLine +
                $"Player collision layer: {player?.layer ?? -1}; overlap recovery: {controller && controller.enableOverlapRecovery}; layer 0 collisions ignored: {Physics.GetIgnoreLayerCollision(player ? player.layer : 2, 0)}");
        }

        static void ConfigurePlayerCollision()
        {
            var player = GameObject.Find("Aren");
            if (!player) return;
            var controller = player.GetComponent<CharacterController>();
            if (!controller) return;
            controller.detectCollisions = true;
            controller.enableOverlapRecovery = true;
            controller.minMoveDistance = 0f;
            controller.skinWidth = Mathf.Max(controller.skinWidth, .06f);
            EditorUtility.SetDirty(controller);
        }

        static int CountSceneRocks() => Object.FindObjectsByType<Transform>().Count(IsRockVisual);

        static (int checkedApproaches, int blockedApproaches) AuditRockApproaches(CharacterController controller)
        {
            if (!controller) return (0, 0);
            Physics.SyncTransforms();
            int checkedApproaches = 0, blockedApproaches = 0;
            Vector3[] directions = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            foreach (Transform rock in Object.FindObjectsByType<Transform>().Where(IsRockVisual))
            {
                var target = rock.GetComponent<Collider>(); if (!target || !target.enabled || target.isTrigger) continue;
                Bounds bounds = target.bounds;
                // Probe at the rock's mid-height. Pebbles shorter than the controller radius are
                // still validated as solid colliders, but aren't meaningful standing-height blocks.
                if (bounds.size.y < Mathf.Max(.25f, controller.radius)) continue;
                foreach (Vector3 direction in directions)
                {
                    float projectedExtent = Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z;
                    Vector3 outside = bounds.center + direction * (projectedExtent + controller.radius + .2f);
                    Vector3 root = new Vector3(outside.x, bounds.center.y - controller.center.y, outside.z);
                    Vector3 center = root + controller.center;
                    float halfSegment = Mathf.Max(0, controller.height * .5f - controller.radius);
                    Vector3 p0 = center - Vector3.up * halfSegment;
                    Vector3 p1 = center + Vector3.up * halfSegment;
                    float castRadius = Mathf.Max(.05f, controller.radius - controller.skinWidth * .5f);
                    checkedApproaches++;
                    if (Physics.CapsuleCastAll(p0, p1, castRadius, -direction, castRadius + .45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(hit => hit.collider == target))
                        blockedApproaches++;
                }
            }
            return (checkedApproaches, blockedApproaches);
        }

        static bool IsRockVisual(Transform item)
        {
            if (!item) return false;
            string name = item.name.ToLowerInvariant();
            if (!(name.Contains("rock") || name.Contains("stone") || name.Contains("boulder") || name.Contains("outcrop"))) return false;
            if (name.Contains("ledge") || name.Contains("shelf") || name.Contains("door") || name.Contains("rune")) return false;
            return item.GetComponent<MeshFilter>() && item.GetComponent<MeshRenderer>() && item.GetComponent<MeshRenderer>().enabled;
        }
    }
}
