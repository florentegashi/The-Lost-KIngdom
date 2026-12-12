using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.Editor
{
    // Local file bridge lets an already-open editor execute explicit project tooling requests.
    [InitializeOnLoad]
    public static class DemoAutomation
    {
        const string Request = "Logs/DemoCommand.txt";
        static DemoAutomation() { EditorApplication.update += Update; }
        static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Request)) return;
            string command;
            try { command = File.ReadAllText(Request).Trim(); File.Delete(Request); }
            catch (IOException) { return; }
            try
            {
                if (command == "generate") LostKingdomSetup.Generate();
                else if (command == "verify") Verify();
                else if (command == "bake-mystic-forest") MysticForestSceneBaker.Bake();
                else if (command == "bake-mystic-forest-road") MysticForestSceneBaker.BakeRoadSurface();
                else if (command == "redesign-mystic-forest") MysticForestVisualRedesign.Apply();
                else if (command == "preview-mystic-forest") DemoPreview.Capture();
                else if (command == "repair-mystic-forest-rocks") MysticForestPhysicsRepair.Apply();
                else if (command == "replace-mystic-forest-trees") BlenderTreeSceneReplacement.Apply();
                else if (command == "remove-mystic-forest-thin-saplings") BlenderTreeSceneReplacement.RemoveThinSaplingTrees();
                else if (command == "upgrade-mystic-forest-player") ArenCharacterRedesign.Apply();
                else if (command == "diagnose-mystic-forest-visuals") MysticForestVisualDiagnostics.Diagnose();
                else if (command == "repair-mystic-forest-mushrooms") MushroomCollectionSceneRepair.Apply();
                else if (command == "remove-mystic-forest-checkpoints") MysticForestCheckpointCleanup.Apply();
                else if (command == "remove-mystic-forest-stick-artifacts") MysticForestVisualRedesign.RemoveThinTrailRootArtifacts();
                else if (command == "repair-mystic-forest-tree-materials") MysticForestMissingMaterialRepair.Apply();
                else if (command == "clean-mystic-forest-text") MysticForestTextCleanup.Apply();
                else if (command == "apply-mystic-forest-leaf-colors") MysticForestFoliagePalette.Apply();
                File.WriteAllText("Logs/DemoCommandResult.txt", "OK: " + command);
            }
            catch (System.Exception error) { Debug.LogException(error); File.WriteAllText("Logs/DemoCommandResult.txt", error.ToString()); }
        }
        [MenuItem("The Lost Kingdom/Run Play Mode Smoke Test")]
        public static void Verify()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MysticForest.unity");
            SessionState.SetBool("LostKingdomSmokeTest", true);
            EditorApplication.isPlaying = true;
        }
    }
}
