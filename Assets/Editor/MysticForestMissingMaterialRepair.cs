using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.Editor
{
    /// <summary>Repairs the stale bark references on the hand-authored windfallen trunks.</summary>
    public static class MysticForestMissingMaterialRepair
    {
        const string ScenePath = "Assets/Scenes/MysticForest.unity";
        const string BarkPath = "Assets/Art/Trees/Materials/AncientOak_A_Bark.mat";

        [MenuItem("LostKingdom/Repair Mystic Forest Missing Tree Materials")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            var bark = AssetDatabase.LoadAssetAtPath<Material>(BarkPath);
            if (!bark) throw new FileNotFoundException("The replacement bark material is missing.", BarkPath);

            int repaired = 0;
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                if (renderer.gameObject.name != "Windfallen mossed tree trunk") continue;
                var materials = renderer.sharedMaterials;
                bool hasMissingSlot = materials.Length == 0;
                foreach (var material in materials) hasMissingSlot |= !material;
                if (!hasMissingSlot) continue;

                renderer.sharedMaterial = bark;
                EditorUtility.SetDirty(renderer);
                repaired++;
            }

            if (repaired > 0)
            {
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            }

            Color emission = bark.HasProperty("_EmissionColor") ? bark.GetColor("_EmissionColor") : Color.black;
            File.WriteAllText("Logs/MysticForestMissingMaterialRepair.txt",
                $"Windfallen trunks repaired: {repaired}\nMaterial: {BarkPath}\nEmission: {emission}\n");
            Debug.Log($"Mystic Forest missing tree materials repaired: {repaired} windfallen trunks now use {bark.name}.");
        }
    }
}
