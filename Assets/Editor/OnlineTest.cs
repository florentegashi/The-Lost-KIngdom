using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.EditorTools
{
    /// <summary>
    /// Runs the automated account and cloud save test against the local Firebase emulators.
    /// Start them in the Firebase folder with "npx firebase-tools@14 emulators:start --project demo-lostkingdom --only auth,firestore"
    /// and run Tools/online-tests/fault-proxy.mjs in a second terminal. Batch: Tools/unity-batch.ps1 -Method LostKingdom.EditorTools.OnlineTest.Run -Log OnlineTest -Graphics -NoQuit
    /// </summary>
    [InitializeOnLoad]
    public static class OnlineTest
    {
        const string Flag = "LostKingdom.OnlineTest.Active", ExitFlag = "LostKingdom.OnlineTest.Exit", HttpKey = "LostKingdom.OnlineTest.Http";
        const string Emulators = "{\"apiKey\":\"emulator\",\"projectId\":\"demo-lostkingdom\",\"authEmulator\":\"127.0.0.1:9099\",\"firestoreEmulator\":\"127.0.0.1:8081\"}";

        static OnlineTest() { EditorApplication.playModeStateChanged += OnPlayMode; }

        [MenuItem("The Lost Kingdom/Test/Accounts and cloud saves (local emulators)")]
        public static void RunInEditor() => Start(false);
        public static void Run() => Start(true);

        static void Start(bool exitWhenDone)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
            SessionState.SetBool(Flag, true); SessionState.SetBool(ExitFlag, exitWhenDone);
            SessionState.SetString(Online.FirebaseConfig.TestConfigKey, Emulators);
            // The emulators speak plain HTTP on this computer. The project setting (HTTPS only) is put back afterwards.
            SessionState.SetInt(HttpKey, (int)PlayerSettings.insecureHttpOption);
            PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly;
            EditorApplication.EnterPlaymode();
        }

        static void Restore()
        {
            if (SessionState.GetString(Online.FirebaseConfig.TestConfigKey, "").Length == 0) return;
            SessionState.EraseString(Online.FirebaseConfig.TestConfigKey);
            PlayerSettings.insecureHttpOption = (InsecureHttpOption)SessionState.GetInt(HttpKey, 0);
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode) Restore();
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Flag, false)) return;
            SessionState.SetBool(Flag, false);
            bool exit = SessionState.GetBool(ExitFlag, false);
            Testing.OnlineTestDriver.OnFinished = failures =>
            {
                if (exit) EditorApplication.delayCall += () => { Restore(); EditorApplication.Exit(failures == 0 ? 0 : 3); };
                else EditorApplication.delayCall += EditorApplication.ExitPlaymode;
            };
            new GameObject("Online test driver").AddComponent<Testing.OnlineTestDriver>();
        }
    }
}
