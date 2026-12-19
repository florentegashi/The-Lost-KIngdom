using System.IO;
using System.Text.RegularExpressions;
using LostKingdom.Online;
using UnityEditor;
using UnityEngine;

namespace LostKingdom.EditorTools
{
    /// <summary>Turns the configuration copied from the Firebase console into the file the game reads, and tests the connection.</summary>
    public sealed class FirebaseSettingsWindow : EditorWindow
    {
        const string Folder = "Assets/Resources/Firebase";
        static readonly string[] Environments = { "development", "production" };
        string pasted = "", message = "";
        int environment;

        [MenuItem("The Lost Kingdom/Online/Firebase settings")]
        static void Open() => GetWindow<FirebaseSettingsWindow>("Firebase settings").minSize = new Vector2(520, 420);

        string FilePath => Folder + "/firebase-config." + Environments[environment] + ".json";

        void OnGUI()
        {
            EditorGUILayout.HelpBox("Firebase console > Project settings > General > Your apps > Web app. Copy the firebaseConfig block and paste it below. Never paste a service account key.", MessageType.Info);
            environment = GUILayout.Toolbar(environment, new[] { "Development (editor)", "Production (released game)" });
            EditorGUILayout.LabelField("File", File.Exists(FilePath) ? FilePath : "Not created yet");
            pasted = EditorGUILayout.TextArea(pasted, GUILayout.Height(170));
            if (GUILayout.Button("Save configuration", GUILayout.Height(30))) SaveConfig();
            using (new EditorGUI.DisabledScope(!File.Exists(FilePath)))
                if (GUILayout.Button("Test connection", GUILayout.Height(30))) Test();
            if (message.Length > 0) EditorGUILayout.HelpBox(message, MessageType.None);
        }

        static string Value(string text, string key)
        {
            var m = Regex.Match(text, "[\"']?" + key + "[\"']?\\s*:\\s*[\"']([^\"']+)[\"']");
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        void SaveConfig()
        {
            if (pasted.Contains("private_key")) { message = "This is a service account key. It must never be part of the game. Copy the Web app configuration instead."; pasted = ""; return; }
            var config = new FirebaseConfig { apiKey = Value(pasted, "apiKey"), projectId = Value(pasted, "projectId") };
            if (!config.IsValid) { message = "apiKey and projectId were not found in the pasted text."; return; }
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonUtility.ToJson(config, true));
            AssetDatabase.Refresh();
            message = "Saved for project " + config.projectId + ". Now press Test connection."; pasted = "";
        }

        async void Test()
        {
            message = "Testing...";
            message = await Check(FilePath);
            Repaint();
        }

        /// <summary>The same test for Tools/unity-batch.ps1 (use -NoQuit).</summary>
        public static async void TestFromCommandLine()
        {
            string answer = await Check(Folder + "/firebase-config.production.json");
            foreach (string line in answer.Split('\n')) Debug.Log("LKTEST connection: " + line);
            EditorApplication.Exit(0);
        }

        static async Awaitable<string> Check(string path)
        {
            var config = JsonUtility.FromJson<FirebaseConfig>(File.ReadAllText(path));
            // Neither request creates an account or a document.
            var auth = await OnlineHttp.Post(config.AuthUrl("signInWithPassword"), Json.Obj("email", "connection-test@example.com", "password", "x", "returnSecureToken", true));
            var store = await OnlineHttp.Get(config.FirestoreUrl + "/usernames/connection_test");
            return config.projectId + "\nAuthentication: " + DescribeAuth(auth) + "\nFirestore: " + DescribeStore(store);
        }

        static string DescribeAuth(HttpReply r)
        {
            if (r.Status == 0) return "no connection";
            if (r.Error.StartsWith("OPERATION_NOT_ALLOWED") || r.Error.StartsWith("CONFIGURATION_NOT_FOUND") || r.Error.StartsWith("PASSWORD_LOGIN_DISABLED")) return "Email/Password sign-in is not enabled yet";
            if (r.Error.StartsWith("INVALID_LOGIN_CREDENTIALS") || r.Error.StartsWith("EMAIL_NOT_FOUND")) return "OK";
            return "answered " + r.Status + " " + r.Error;
        }

        static string DescribeStore(HttpReply r)
        {
            if (r.Status == 0) return "no connection";
            if (r.Status == 404) return r.Error.Contains("does not exist") ? "the database was not created yet" : "OK, the rules are published";
            if (r.Status == 403) return "reachable, but firestore.rules are not published yet (" + r.Error + ")";
            return "answered " + r.Status + " " + r.Error;
        }
    }
}
