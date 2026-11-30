using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.Editor
{
    /// <summary>Normalizes the stale crystal-count labels left by the earlier three-crystal layout.</summary>
    public static class MysticForestTextCleanup
    {
        const string ScenePath = "Assets/Scenes/MysticForest.unity";

        [MenuItem("LostKingdom/Clean Mystic Forest Stale Text")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            int counters = 0;
            int completions = 0;
            int introductions = 0;
            foreach (var label in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            {
                if (label.text == "Crystals Collected: 0/3")
                {
                    label.text = "Crystal of Light: 0/1";
                    label.gameObject.name = label.text;
                    EditorUtility.SetDirty(label);
                    counters++;
                }
                else if (label.text.StartsWith("Crystal of Light Collected – 1/3"))
                {
                    label.text = "Crystal of Light Collected – 1/1\n\nMystic Forest has been restored.";
                    label.gameObject.name = "Crystal of Light Collected – 1/1";
                    EditorUtility.SetDirty(label);
                    completions++;
                }
                else if (label.text.Contains("Heart of Eldoria is broken"))
                {
                    label.text = "An ancient curse has plunged the kingdom into darkness. Recover five Light Fragments, awaken the Crystal of Light, and restore the Mystic Forest.";
                    label.gameObject.name = "Mystic Forest introduction";
                    EditorUtility.SetDirty(label);
                    introductions++;
                }
            }

            if (counters + completions + introductions > 0)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            }

            File.WriteAllText("Logs/MysticForestTextCleanup.txt",
                $"Legacy crystal counters corrected: {counters}\nCompletion labels corrected: {completions}\nIntroduction labels corrected: {introductions}\n");
            Debug.Log($"Mystic Forest stale text corrected: {counters + completions + introductions} labels.");
        }
    }
}
