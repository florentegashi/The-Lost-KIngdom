using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.EditorTools
{
    /// <summary>
    /// Runs the automated play-through (LostKingdom.Testing.PlaythroughDriver) from the title scene in play mode.
    /// Batch: Tools/unity-batch.ps1 -Method LostKingdom.EditorTools.PlaythroughTest.Run -Log Playtest -Graphics -NoQuit
    /// Editor: The Lost Kingdom/Test/Automated play-through. Results: Logs/Playtest/report.txt and screenshots.
    /// </summary>
    [InitializeOnLoad]
    public static class PlaythroughTest
    {
        const string Flag = "LostKingdom.PlaythroughTest.Active", ExitFlag = "LostKingdom.PlaythroughTest.Exit";

        static PlaythroughTest() { EditorApplication.playModeStateChanged += OnPlayMode; }

        [MenuItem("The Lost Kingdom/Test/Automated play-through")]
        public static void RunInEditor() => Start(false);

        public static void Run() => Start(true);

        static void Start(bool exitWhenDone)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
            SessionState.SetString(Online.PlayerSessionManager.TestSlotKey, "playthrough");
            SessionState.SetBool(Flag, true); SessionState.SetBool(ExitFlag, exitWhenDone);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode) SessionState.EraseString(Online.PlayerSessionManager.TestSlotKey);
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Flag, false)) return;
            SessionState.SetBool(Flag, false);
            bool exit = SessionState.GetBool(ExitFlag, false);
            Testing.PlaythroughDriver.OnFinished = failures =>
            {
                if (!exit) return;
                EditorApplication.delayCall += () => EditorApplication.Exit(failures == 0 ? 0 : 3);
            };
            new GameObject("Playthrough driver").AddComponent<Testing.PlaythroughDriver>();
        }
    }
}
