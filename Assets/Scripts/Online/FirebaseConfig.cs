using System;
using UnityEngine;

namespace LostKingdom.Online
{
    /// <summary>
    /// Public identifiers of the Firebase project. They are read from Resources/Firebase/firebase-config.development or
    /// .production (create them with The Lost Kingdom/Online/Firebase settings). These values only identify the project:
    /// access is protected by Authentication and the Firestore rules. Service account keys must never be put here.
    /// </summary>
    [Serializable]
    public sealed class FirebaseConfig
    {
        public string apiKey = "";
        public string projectId = "";
        [Tooltip("Local test servers such as 127.0.0.1:9099. Ignored in release builds.")]
        public string authEmulator = "", firestoreEmulator = "";

        [NonSerialized] public string Environment;

#if UNITY_EDITOR
        /// <summary>Editor session value used by the automated account test to select the local emulators.</summary>
        public const string TestConfigKey = "LostKingdom.Online.TestConfig";
#endif

        public bool IsValid => !string.IsNullOrWhiteSpace(apiKey) && !string.IsNullOrWhiteSpace(projectId);

        static bool DevelopmentRuntime => Application.isEditor || Debug.isDebugBuild;

        public string AuthUrl(string action) => AuthHost("identitytoolkit.googleapis.com") + "/v1/accounts:" + action + "?key=" + Uri.EscapeDataString(apiKey);
        public string TokenUrl => AuthHost("securetoken.googleapis.com") + "/v1/token?key=" + Uri.EscapeDataString(apiKey);
        public string DatabasePath => "projects/" + projectId + "/databases/(default)/documents";
        public string FirestoreUrl => (string.IsNullOrEmpty(firestoreEmulator) ? "https://firestore.googleapis.com" : "http://" + firestoreEmulator) + "/v1/" + DatabasePath;

        string AuthHost(string host) => string.IsNullOrEmpty(authEmulator) ? "https://" + host : "http://" + authEmulator + "/" + host;

        /// <summary>The editor and development builds prefer the development project, release builds the production one.</summary>
        public static FirebaseConfig Load()
        {
#if UNITY_EDITOR
            string test = UnityEditor.SessionState.GetString(TestConfigKey, "");
            if (test.Length > 0) { var local = JsonUtility.FromJson<FirebaseConfig>(test); local.Environment = "emulator"; return local; }
#endif
#if LK_ONLINE_TEST
            // Only in the separate test build made by BuildTools.BuildOnlineTest*, never in the released game.
            return new FirebaseConfig { apiKey = "emulator", projectId = "demo-lostkingdom", authEmulator = "127.0.0.1:9099", firestoreEmulator = "127.0.0.1:8081", Environment = "emulator" };
#else
            string preferred = DevelopmentRuntime ? "development" : "production", other = DevelopmentRuntime ? "production" : "development";
            var config = Read(preferred);
            if (config == null)
            {
                config = Read(other);
                if (config != null) Debug.LogWarning("Lost Kingdom online: no " + preferred + " Firebase configuration, using the " + other + " one.");
            }
            return config;
#endif
        }

        static FirebaseConfig Read(string environment)
        {
            var asset = Resources.Load<TextAsset>("Firebase/firebase-config." + environment);
            if (!asset) return null;
            FirebaseConfig config;
            try { config = JsonUtility.FromJson<FirebaseConfig>(asset.text); }
            catch (ArgumentException e) { Debug.LogError("Lost Kingdom online: the " + environment + " Firebase configuration is not valid JSON. " + e.Message); return null; }
            if (config == null || !config.IsValid) return null;
            config.Environment = environment;
            if (!DevelopmentRuntime) config.authEmulator = config.firestoreEmulator = "";
            return config;
        }
    }
}
