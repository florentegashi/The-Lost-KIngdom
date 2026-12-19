#if UNITY_EDITOR || LK_ONLINE_TEST
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using LostKingdom.Online;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LostKingdom.Testing
{
    /// <summary>
    /// Editor-only test of accounts and cloud saves with three players against the local Firebase emulators. Started by
    /// LostKingdom.EditorTools.OnlineTest. Uses the real screens, scenes, resting places and crystals, and checks the stored
    /// documents directly in the emulator. Never touches a real Firebase project. Results: Logs/OnlineTest/report.txt.
    /// </summary>
    public sealed class OnlineTestDriver : MonoBehaviour
    {
        public static Action<int> OnFinished;
        const string Password = "Passw0rd!Test", Proxy = "http://127.0.0.1:8081", Admin = "http://127.0.0.1:8080/v1/projects/demo-lostkingdom/databases/(default)/documents/";
        static readonly string[] Prefs = { "LostKingdom.Online.Session", "LostKingdom.Online.Uid", "LostKingdom.Online.Email", "LostKingdom.Online.Name", "LostKingdom.Online.Device" };
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<string> report = new List<string>(), errors = new List<string>(), uids = new List<string>();
        readonly Dictionary<string, string> savedPrefs = new Dictionary<string, string>();
        PlayerDocument.PlayerSettings savedSettings;
        int passes, failures;
        string run;
        object cloud;

        static PlayerSessionManager S => PlayerSessionManager.Instance;
        static MainMenuController Menu => FindAnyObjectByType<MainMenuController>();
        static GameManager Game => GameManager.Instance;

#if LK_ONLINE_TEST
        /// <summary>
        /// The test build runs this test and then the whole play-through by itself, and closes. "only=accounts" or "only=play"
        /// in the page address (browser) or on the command line (Windows) runs one part, so both can run at the same time.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartInTestBuild()
        {
            string options = Application.absoluteURL + " " + string.Join(" ", Environment.GetCommandLineArgs());
            bool accounts = !options.Contains("only=play"), play = !options.Contains("only=accounts");
            Action<int> finish = failed =>
            {
                Debug.Log("LKTEST ALL TESTS FINISHED: " + failed + " failed in total");
                Application.Quit(failed == 0 ? 0 : 3);
            };
            OnFinished = online =>
            {
                if (!play) { finish(online); return; }
                var driver = FindAnyObjectByType<OnlineTestDriver>(); if (driver) driver.gameObject.SetActive(false);
                S.UseTestSlot();
                PlaythroughDriver.OnFinished = played => { GameProgress.Erase(); finish(online + played); };
                SceneManager.LoadScene("MainMenu");
                new GameObject("Playthrough driver").AddComponent<PlaythroughDriver>();
            };
            if (accounts) new GameObject("Online test driver").AddComponent<OnlineTestDriver>(); else OnFinished(0);
        }
#endif

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Directory.CreateDirectory("Logs/OnlineTest");
            foreach (var k in Prefs) savedPrefs[k] = PlayerPrefs.GetString(k, "");
            savedSettings = PlayerDocument.PlayerSettings.Current;
            Application.logMessageReceived += OnLog;
            DemoInput.Simulated = new DemoInput.Simulation();
            Creature.Passive = true;
            run = (DateTimeOffset.UtcNow.ToUnixTimeSeconds() % 100000000).ToString("x");
        }

        void OnDestroy() { Application.logMessageReceived -= OnLog; DemoInput.Simulated = null; Creature.Passive = false; }

        void OnLog(string m, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(type + ": " + m + "\n" + stack); }

        void Check(bool ok, string what) { if (ok) passes++; else failures++; string l = (ok ? "PASS " : "FAIL ") + what; report.Add(l); Debug.Log("LKTEST " + l); }

        IEnumerator Start()
        {
            // Nested routines are run from one stack, so an exception anywhere ends the test with a report instead of hanging.
            var stack = new Stack<IEnumerator>(); stack.Push(Tests());
            while (stack.Count > 0)
            {
                object current;
                try { if (!stack.Peek().MoveNext()) { stack.Pop(); continue; } current = stack.Peek().Current; }
                catch (Exception e) { Check(false, "the test threw " + e.GetType().Name + ": " + e.Message); Debug.LogException(e); break; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
            Check(errors.Count == 0, "no console errors or exceptions (" + errors.Count + ")");
            foreach (var e in errors) Debug.Log("LKTEST ERROR " + e.Replace("\n", " | "));
            report.Insert(0, "Online test: " + passes + " passed, " + failures + " failed");
            File.WriteAllLines("Logs/OnlineTest/report.txt", report);
            Debug.Log("LKTEST " + report[0]);
            // Leave this computer as it was.
            foreach (var uid in uids) PlayerPrefs.DeleteKey("LostKingdom.Save.v3." + uid);
            foreach (var kv in savedPrefs) if (kv.Value.Length == 0) PlayerPrefs.DeleteKey(kv.Key); else PlayerPrefs.SetString(kv.Key, kv.Value);
            savedSettings.Apply();
            OnFinished?.Invoke(failures);
        }

        // ---------------- helpers ----------------
        static IEnumerator Wait(float seconds) { for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) yield return null; }
        static IEnumerator Until(Func<bool> condition, float timeout) { float end = Time.realtimeSinceStartup + timeout; while (!condition() && Time.realtimeSinceStartup < end) yield return null; }
        static IEnumerator Done(Task task) { while (!task.IsCompleted) yield return null; if (task.IsFaulted) throw task.Exception; }
        static IEnumerator Mode(string mode) { using (var r = UnityWebRequest.Get(Proxy + "/__mode/" + mode)) yield return r.SendWebRequest(); }

        /// <summary>Reads a player document as the emulator's administrator, independent of the game's own code path.</summary>
        IEnumerator ReadCloud(string uid)
        {
            using (var r = UnityWebRequest.Get(Admin + "players/" + uid))
            {
                r.SetRequestHeader("Authorization", "Bearer owner");
                yield return r.SendWebRequest();
                cloud = Json.Get(Json.Parse(r.downloadHandler.text), "fields");
            }
        }

        bool CloudCrystal(int i) => Json.Get(cloud, "collectedCrystals", "arrayValue", "values") is List<object> l && Json.Get(l[i], "booleanValue") is bool b && b;
        string CloudInt(string field) => Json.Str(cloud, field, "integerValue");
        bool CloudHas(string text) => Json.Write(cloud).Contains(text);

        static object Field(object target, string name) => target.GetType().GetField(name, Any).GetValue(target);
        static AccountScreens Screens => FindAnyObjectByType<AccountScreens>();
        static object Form(string name) => Field(Screens, name);
        static bool Shown(string form) => Screens && Form(form) != null && ((GameObject)Field(Form(form), "panel")).activeInHierarchy;
        static string Message(string form) => ((TMP_Text)Field(Form(form), "message")).text;
        static void Enter(string method, params object[] args) => typeof(MainMenuController).GetMethod(method, Any).Invoke(Menu, args);

        /// <summary>Fills in a real form, presses its button (twice, to check duplicate submissions) and waits for the answer.</summary>
        static IEnumerator Submit(string form, params string[] values)
        {
            var screens = Screens; var f = Form(form);
            typeof(AccountScreens).GetMethod("Show", Any).Invoke(screens, new[] { f, "", false });
            var fields = (TMP_InputField[])Field(f, "fields"); var button = (Button)Field(f, "submit");
            for (int i = 0; i < values.Length; i++) fields[i].text = values[i];
            button.onClick.Invoke(); button.onClick.Invoke();
            yield return Until(() => !(bool)Field(screens, "working"), 40);
            yield return null;
        }

        string Email(string name) => name.ToLowerInvariant() + "_" + run + "@example.test";
        string Name(string name) => name + "_" + run;

        IEnumerator Register(string name) { yield return Submit("register", Name(name), Email(name), Password, Password); if (S.SignedIn) uids.Add(S.Auth.Uid); }
        IEnumerator LogIn(string name) { yield return Submit("login", Email(name), Password); }
        static IEnumerator LogOut() { yield return Done(S.Logout()); Enter("EnterIdle", false); yield return Wait(.3f); }

        /// <summary>Removes everything this computer knows about the player, like a second computer would.</summary>
        static void BecomeOtherDevice(string uid) { PlayerPrefs.DeleteKey("LostKingdom.Save.v3." + uid); foreach (var k in Prefs) PlayerPrefs.DeleteKey(k); }

        static IEnumerator Level(string scene) { yield return Until(() => SceneManager.GetActiveScene().name == scene && Game && Game.IsPlaying && !SceneFlow.Busy, 90); yield return Wait(.5f); }
        static IEnumerator BackToMenu() { Game.ReturnToMenu(); yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu" && !SceneFlow.Busy && Menu, 60); yield return Wait(1.5f); }
        static IEnumerator Synced() { yield return Until(() => !S.Saves.Pending && !GameProgress.Data.unsynced, 20); }

        static IEnumerator Shot(string name)
        {
            yield return null;
            var cam = Camera.main; if (!cam) yield break;
            var changed = new List<Canvas>();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)) if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { changed.Add(c); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + .05f; }
            var rt = RenderTexture.GetTemporary(1600, 900, 24); var old = cam.targetTexture; cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases(); cam.Render(); cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            RenderTexture.active = null; cam.targetTexture = old; RenderTexture.ReleaseTemporary(rt);
            foreach (var c in changed) c.renderMode = RenderMode.ScreenSpaceOverlay;
            File.WriteAllBytes("Logs/OnlineTest/" + name + ".png", tex.EncodeToPNG()); Destroy(tex);
        }

        // ---------------- the tests ----------------
        IEnumerator Tests()
        {
            yield return Mode("ok");
            S.Auth.Logout(); S.Initialize(S.Config); Enter("EnterIdle", false);
            yield return Until(() => Shown("login"), 40);
            Check(Shown("login"), "a player who is not signed in sees the login screen");
            Check(!S.CanPlay, "the menu is locked until login");
            yield return Wait(2f); yield return Shot("01_login");

            // --- registration ---
            yield return Submit("register", "", Email("Arta"), Password, Password);
            Check(!S.SignedIn && Message("register").Length > 0, "an empty username is rejected: " + Message("register")); yield return Shot("02_register");
            yield return Submit("register", Name("Arta"), "not-an-email", Password, Password);
            Check(!S.SignedIn && Message("register").Contains("email"), "an invalid email is rejected: " + Message("register"));
            yield return Submit("register", Name("Arta"), Email("Arta"), "short1", "short1");
            Check(!S.SignedIn && Message("register").Length > 0, "a weak password is rejected: " + Message("register"));
            foreach (var (weak, lacks) in new[] { ("passw0rd!", "capital"), ("Password!", "number"), ("Passw0rdTest", "special"), ("Passw0rd+=", "special") })
            {
                yield return Submit("register", Name("Arta"), Email("Arta"), weak, weak);
                Check(!S.SignedIn && Message("register").Contains(lacks), "a password without a " + lacks + " is rejected: " + Message("register"));
            }
            yield return Shot("02b_password_rules");
            // The emulator has no password policy, so the server's refusal is checked through the function that translates it.
            var refused = new HttpReply(400, Json.Parse("{\"error\":{\"message\":\"PASSWORD_DOES_NOT_MEET_REQUIREMENTS : Missing password requirements: [Password must contain an upper case character]\"}}"));
            string told = ((OnlineResult)typeof(AuthenticationManager).GetMethod("Explain", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { refused })).Message;
            Check(told.Contains("capital letter"), "a password refused by the server's policy is explained: " + told);
            yield return Submit("register", Name("Arta"), Email("Arta"), Password, Password + "x");
            Check(!S.SignedIn && Message("register").Contains("match"), "different passwords are rejected: " + Message("register"));
            yield return Register("Arta");
            Check(S.SignedIn && S.Username == Name("Arta"), "player 1 registers (button pressed twice, one account)");
            Check(!GameProgress.HasSave && GameProgress.UnlockedLevels == 1, "a new player starts from the beginning");
            string p1 = S.Auth.Uid, stored = PlayerPrefs.GetString("LostKingdom.Online.Session", "");
            if (Application.platform == RuntimePlatform.WebGLPlayer) Check(stored.Length > 0, "the session is stored in the browser's private storage for this site");
            else Check(stored.Length > 0 && !stored.Contains(SecureStore.Get("LostKingdom.Online.Session")), "the session token is stored encrypted on Windows");

            // --- real gameplay: resting place, then crystal ---
            Menu.PlayLevel(0);
            yield return Level("MysticForest");
            var rest = FindAnyObjectByType<Checkpoint>();
            string restName = rest.displayName; Vector3 restAt = (rest.respawnPoint ? rest.respawnPoint : rest.transform).position;
            PlayerMovement.Instance.Teleport(rest.transform.position + Vector3.up * .5f);
            yield return Until(() => GameProgress.HasCheckpoint("MysticForest"), 5);
            Check(GameProgress.Data.checkpoint.name == restName, "reaching a resting place saves it: " + restName);
            yield return Synced(); yield return ReadCloud(p1);
            Check(Json.Str(cloud, "checkpoint", "mapValue", "fields", "name", "stringValue") == restName, "the resting place is in player 1's cloud document");
            yield return BackToMenu();
            Check(S.SignedIn && S.CanPlay && !Screens.Open, "returning to the menu keeps the player signed in");
            Enter("Continue"); yield return Level("MysticForest");
            Check(Vector3.Distance(PlayerMovement.Instance.transform.position, restAt) < 3, "Continue resumes at the resting place");

            // --- connection lost during play ---
            yield return Mode("offline");
            GameProgress.Discover("MysticForest/region/offline-test");
            yield return Until(() => S.Saves.State == FirestoreSaveManager.SaveState.WaitingForConnection, 25);
            Check(S.Saves.State == FirestoreSaveManager.SaveState.WaitingForConnection && GameProgress.Data.unsynced, "offline: progress is marked as kept on this device only");
            Check(Game.IsPlaying, "offline: the game keeps running"); yield return Wait(.6f); yield return Shot("03_offline_in_game");
            yield return Mode("busy");
            yield return Until(() => S.Saves.State == FirestoreSaveManager.SaveState.Failed, 30);
            Check(S.Saves.State == FirestoreSaveManager.SaveState.Failed && GameProgress.Data.unsynced, "server error: the failure is shown and progress is kept");
            yield return Mode("ok");
            yield return Until(() => !GameProgress.Data.unsynced, 60); yield return ReadCloud(p1);
            Check(!GameProgress.Data.unsynced && CloudHas("offline-test"), "after reconnecting the waiting progress reaches the cloud");
            yield return Mode("lost");
            GameProgress.Discover("MysticForest/region/lost-answer"); yield return Wait(7);
            yield return Mode("ok"); yield return Until(() => !GameProgress.Data.unsynced, 60); yield return ReadCloud(p1);
            Check(!GameProgress.Data.unsynced && CloudHas("lost-answer"), "an answer that gets lost does not corrupt or block saving");

            int before = S.Saves.Uploads;
            for (int i = 0; i < 20; i++) { GameProgress.SetFlag("MysticForest/burst-" + i); yield return null; }
            yield return Synced();
            int used = S.Saves.Uploads - before;
            Check(used >= 1 && used <= 2, "20 quick changes are grouped into " + used + " upload(s)");
            GameProgress.Data.flags.RemoveAll(f => f.Contains("burst-"));

            Game.CollectCrystal(FindAnyObjectByType<CrystalShrine>());
            yield return Until(() => GameProgress.HasCrystal(0), 30); yield return Level("AncientCave");
            yield return Synced(); yield return ReadCloud(p1);
            Check(CloudCrystal(0) && !CloudCrystal(1) && CloudInt("unlockedLevels") == "2" && CloudInt("currentLevel") == "1", "taking the real crystal saves it, completes level 1 and opens level 2 in the cloud");
            yield return BackToMenu();
            GameSettings.MusicVolume = .2f; GameSettings.Save(); yield return Synced();
            yield return Wait(1); yield return Shot("05_menu");
            var profile = ((ProfileView)Field(Menu, "profile")).gameObject; Enter("OpenOverlay", profile); yield return Wait(.2f); yield return Shot("04_profile"); Enter("CloseOverlay", profile, true);

            // --- logout, second and third player ---
            yield return LogOut();
            Check(!S.SignedIn && Shown("login"), "logout returns to the login screen");
            Check(SecureStore.Get("LostKingdom.Online.Session") == null, "logout removes the stored session");
            yield return Submit("register", Name("ARTA"), Email("other"), Password, Password);
            Check(!S.SignedIn && Message("register").Contains("taken"), "a duplicate username is rejected, also in capitals: " + Message("register"));
            yield return Submit("register", Name("Someone"), Email("Arta"), Password, Password);
            Check(!S.SignedIn && Message("register").Contains("exists"), "a duplicate email is rejected: " + Message("register"));
            yield return Register("Blend"); string p2 = S.Auth.Uid;
            Check(S.SignedIn && p2 != p1 && !GameProgress.HasCrystal(0) && GameProgress.UnlockedLevels == 1, "player 2 has another Player ID and none of player 1's crystals or levels");
            Check(Mathf.Approximately(GameSettings.MusicVolume, .55f), "player 2 does not get player 1's settings");
            Menu.PlayLevel(0); yield return Level("MysticForest"); GameProgress.SetFlag("MysticForest/second-player"); yield return Synced(); yield return BackToMenu();
            yield return LogOut(); yield return Register("Cana"); string p3 = S.Auth.Uid;
            Check(S.SignedIn && p3 != p1 && p3 != p2, "player 3 registers with a third Player ID");
            yield return LogOut();
            yield return ReadCloud(p1); bool p1ok = CloudCrystal(0) && CloudInt("unlockedLevels") == "2";
            yield return ReadCloud(p2); bool p2ok = !CloudCrystal(0) && CloudHas("second-player");
            yield return ReadCloud(p3); bool p3ok = cloud != null && !CloudCrystal(0) && !CloudHas("second-player");
            Check(p1ok && p2ok && p3ok, "the three cloud documents are separate and logging out deleted nothing");

            // --- login problems and reset ---
            yield return Submit("login", Email("Arta"), "WrongPass1"); string wrong = Message("login");
            Check(!S.SignedIn && wrong.Length > 0, "a wrong password is rejected: " + wrong);
            yield return Submit("login", "nobody_" + run + "@example.test", Password);
            Check(!S.SignedIn && Message("login") == wrong, "an unknown account gets the same answer, so emails cannot be probed");
            yield return Submit("login", Name("Arta"), Password);
            Check(!S.SignedIn && Message("login").Contains("email"), "a username in the email field is explained: " + Message("login"));
            yield return Mode("offline"); yield return Submit("login", Email("Cana"), Password);
            Check(S.State == PlayerSessionManager.SessionState.SignedOut && Message("login").Length > 0, "login while the database is unreachable explains the problem: " + Message("login"));
            yield return Mode("ok");
            yield return Submit("reset", Email("Arta"));
            Check(Shown("login") && Message("login").Contains("reset link"), "the password reset request is accepted");

            // --- the same account elsewhere ---
            BecomeOtherDevice(p1);
            yield return LogIn("Arta");
            Check(S.SignedIn && S.Auth.Uid == p1 && GameProgress.HasCrystal(0) && GameProgress.UnlockedLevels == 2 && GameProgress.Data.levelIndex == 1, "player 1 continues on a second device with the crystal and level 2");
            Check(Mathf.Approximately(GameSettings.MusicVolume, .2f), "player 1's settings follow the account");

            // Two devices at once: another device recovers crystal 2 while this one plays on.
            var other = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(GameProgress.Data));
            other.crystals[1] = true; other.unlockedLevels = 3; other.achievements.Add("crystal-2"); other.changedAt -= 60000;
            yield return Wait(1.2f);
            var foreign = S.Store.SavePlayer(other, PlayerDocument.PlayerSettings.Current, "second-device"); yield return Done(foreign);
            Check(foreign.Result.result.Ok, "the second device saves");
            GameProgress.Discover("AncientCave/region/conflict-test"); yield return Until(() => !GameProgress.Data.unsynced, 40); yield return ReadCloud(p1);
            Check(CloudCrystal(0) && CloudCrystal(1) && CloudInt("unlockedLevels") == "3" && CloudHas("conflict-test"), "saves from two devices are merged; neither overwrites the other");

            // --- restart of the game, also without connection ---
            S.Initialize(S.Config); var again = S.Restore(); yield return Done(again);
            Check(S.SignedIn && S.Auth.Uid == p1, "starting the game again keeps the player signed in");
            yield return Mode("offline"); S.Initialize(S.Config); again = S.Restore(); yield return Done(again);
            Check(S.SignedIn && GameProgress.HasCrystal(1) && S.Saves.State == FirestoreSaveManager.SaveState.WaitingForConnection, "starting without a connection uses this player's copy on the device and says so");
            GameProgress.Discover("AncientCave/region/offline-start"); yield return Mode("ok");
            yield return Until(() => !GameProgress.Data.unsynced, 60); yield return ReadCloud(p1);
            Check(CloudHas("offline-start"), "progress made after an offline start is uploaded later");

            // --- ended session ---
            typeof(AuthenticationManager).GetField("refreshToken", Any).SetValue(S.Auth, "invalid");
            typeof(AuthenticationManager).GetField("expiresAt", Any).SetValue(S.Auth, 0d);
            GameProgress.Discover("AncientCave/region/expired-session"); yield return Until(() => S.Expired, 30);
            Check(S.Expired && GameProgress.Data.unsynced, "an ended session is noticed and progress stays on the device");
            Enter("EnterIdle", false); yield return Wait(.3f);
            Check(Shown("login"), "an ended session leads back to the login screen");
            yield return LogIn("Arta"); yield return Until(() => S.SignedIn && !GameProgress.Data.unsynced, 40); yield return ReadCloud(p1);
            Check(S.SignedIn && CloudHas("expired-session"), "after logging in again the kept progress is uploaded");
            GameProgress.NewGame(); yield return Synced(); yield return ReadCloud(p1);
            Check(!CloudCrystal(0) && CloudInt("unlockedLevels") == "3", "New Game resets the journey but keeps opened levels");
            yield return LogOut();
        }
    }
}
#endif
