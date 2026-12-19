using System;
using System.Threading.Tasks;
using UnityEngine;

namespace LostKingdom.Online
{
    /// <summary>
    /// Owns the signed-in player for the whole run of the game. Connects the account (AuthenticationManager), its progress
    /// slot (GameProgress) and the cloud copy (FirestoreSaveManager). Players never share anything: every read and write
    /// uses the UID of the account that is signed in on this device.
    /// </summary>
    public sealed class PlayerSessionManager : MonoBehaviour
    {
        public enum SessionState { Unresolved, SignedOut, NeedsUsername, SignedIn, DeviceOnly }

        const string NameKey = "LostKingdom.Online.Name", DeviceKey = "LostKingdom.Online.Device", SignedOutSlot = "signed-out";
        static PlayerSessionManager instance;

        public static PlayerSessionManager Instance
        {
            get
            {
                if (!instance)
                {
                    var go = new GameObject("Online services");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<PlayerSessionManager>();
                }
                return instance;
            }
        }

        /// <summary>The running instance, or null. Unlike Instance it never creates one, so it is safe while the game closes.</summary>
        public static PlayerSessionManager Existing => instance ? instance : null;

        public FirebaseConfig Config { get; private set; }
        public AuthenticationManager Auth { get; private set; }
        public FirestoreClient Store { get; private set; }
        public FirestoreSaveManager Saves { get; private set; }
        public SessionState State { get; private set; }
        public string Username { get; private set; } = "";
        /// <summary>Set when Firebase no longer accepts the session. Progress stays on this device until the next login.</summary>
        public bool Expired { get; internal set; }

        public bool Configured => Config != null;
        public bool SignedIn => State == SessionState.SignedIn;
        public bool CanPlay => (SignedIn && !Expired) || State == SessionState.DeviceOnly;

        /// <summary>The progress shown in the menu was replaced by a newer cloud copy.</summary>
        public event Action ProgressReloaded;

        PlayerDocument.PlayerSettings knownSettings;
        bool quitting;

        /// <summary>Random name of this installation, used to recognise its own uploads. It does not identify a person.</summary>
        public static string DeviceId
        {
            get
            {
                string id = PlayerPrefs.GetString(DeviceKey, "");
                if (id.Length == 0) { id = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString(DeviceKey, id); PlayerPrefs.Save(); }
                return id;
            }
        }

        void Awake()
        {
            instance = this;
            Initialize(FirebaseConfig.Load());
            GameSettings.Saved += OnSettingsSaved;
            Application.wantsToQuit += OnWantsToQuit;
            gameObject.AddComponent<SaveStatusUI>().Bind(this);
#if UNITY_EDITOR
            string testSlot = UnityEditor.SessionState.GetString(TestSlotKey, "");
            if (testSlot.Length > 0) { GameProgress.UseSlot(testSlot); State = SessionState.DeviceOnly; }
#endif
        }

        void OnDestroy() { GameSettings.Saved -= OnSettingsSaved; Application.wantsToQuit -= OnWantsToQuit; if (instance == this) instance = null; }

        internal void Initialize(FirebaseConfig config)
        {
            Config = config;
            if (!Saves) Saves = gameObject.AddComponent<FirestoreSaveManager>();
            Auth = config != null ? new AuthenticationManager(config) : null;
            Store = config != null ? new FirestoreClient(config, Auth) : null;
            Saves.Bind(this);
            State = SessionState.Unresolved; Expired = false;
        }

        // ---------------- starting the game ----------------
        /// <summary>Signs the last player in again, or reports that a login is needed.</summary>
        public async Task<OnlineResult> Restore()
        {
            if (!Configured) { SignOutLocally(); return new OnlineResult(OnlineFailure.Rejected, "Online accounts are not set up in this version of the game."); }
            if (!Auth.RestoreStored()) { SignOutLocally(); return OnlineResult.Success; }
            return await OpenPlayer(true);
        }

        /// <summary>Only offered when the game has no Firebase configuration: plays with the device's own save.</summary>
        public bool PlayOnThisDevice()
        {
            if (Configured) return false;
            GameProgress.UseSlot(null); State = SessionState.DeviceOnly;
            return true;
        }

#if LK_ONLINE_TEST
        /// <summary>Only in the test builds: the play-through uses its own device slot without an account.</summary>
        internal void UseTestSlot() { GameProgress.UseSlot("playthrough"); State = SessionState.DeviceOnly; }
#endif

#if UNITY_EDITOR
        /// <summary>Editor session value set by the automated play-through: it plays in a separate device slot without an account.</summary>
        public const string TestSlotKey = "LostKingdom.Online.TestSlot";
#endif

        // ---------------- accounts ----------------
        public async Task<OnlineResult> Register(string username, string email, string password)
        {
            string problem = AccountRules.Username(username) ?? AccountRules.Email(email) ?? AccountRules.NewPassword(password);
            if (problem != null) return new OnlineResult(OnlineFailure.Invalid, problem);
            // A friendly early answer. The decision that counts is the atomic commit in CreateProfile.
            var (check, owner) = await Store.UsernameOwner(username);
            if (!check.Ok) return check;
            if (owner != null) return UsernameTaken;

            var result = await Auth.Register(email, password);
            if (!result.Ok) return result;
            result = await CreateProfile(username);
            if (result.Ok) return result;
            if (result.Failure == OnlineFailure.Invalid)
            {
                // Someone reserved the name a moment earlier. Undo, so the same email can register again.
                if (!await Auth.DeleteNewAccount()) State = SessionState.NeedsUsername;
                return result;
            }
            State = SessionState.NeedsUsername; // The account exists; only the profile is still missing.
            return result;
        }

        public async Task<OnlineResult> Login(string email, string password)
        {
            string problem = AccountRules.Username(email) == null ? "Please log in with your email address, not your username." : AccountRules.Email(email) ?? (string.IsNullOrEmpty(password) ? "Enter your password." : null);
            if (problem != null) return new OnlineResult(OnlineFailure.Invalid, problem);
            var result = await Auth.Login(email, password);
            if (!result.Ok) return result;
            Expired = false;
            return await OpenPlayer(false);
        }

        /// <summary>Finishes an account whose registration was interrupted before the profile existed.</summary>
        public async Task<OnlineResult> ChooseUsername(string username)
        {
            string problem = AccountRules.Username(username);
            return problem != null ? new OnlineResult(OnlineFailure.Invalid, problem) : await CreateProfile(username);
        }

        static readonly OnlineResult UsernameTaken = new OnlineResult(OnlineFailure.Invalid, "That username is already taken. Please choose another one.");

        async Task<OnlineResult> CreateProfile(string username)
        {
            var result = await Store.CreatePlayer(username, new SaveData(), PlayerDocument.PlayerSettings.Default, DeviceId);
            if (result.Failure == OnlineFailure.Conflict || result.Failure == OnlineFailure.Rejected)
            {
                var (check, owner) = await Store.UsernameOwner(username);
                if (!check.Ok) return check;
                if (owner != null && owner != Auth.Uid) return UsernameTaken;
                if (owner == null) return result;
                // The name is already ours: an earlier attempt succeeded but its answer was lost.
            }
            else if (!result.Ok) return result;
            return await OpenPlayer(false);
        }

        /// <summary>Loads the signed-in player's own document and makes it the active progress.</summary>
        async Task<OnlineResult> OpenPlayer(bool allowOffline)
        {
            string uid = Auth.Uid;
            var (result, document) = await Store.LoadPlayer();
            if (result.Ok)
            {
                GameProgress.UseSlot(uid);
                bool pending = GameProgress.HasLocalData && GameProgress.Data.unsynced;
                if (pending) GameProgress.Adopt(PlayerDocument.Merge(GameProgress.Data, document.Save));
                else { GameProgress.Adopt(document.Save); document.Settings.Apply(); }
                EnterSession(document.Username);
                if (pending) Saves.Request();
                else Saves.MarkSaved(document.SavedAt);
                return result;
            }
            if (result.Failure == OnlineFailure.NotFound) { State = SessionState.NeedsUsername; return new OnlineResult(OnlineFailure.NotFound, "Choose a username to finish your account."); }
            if (result.Failure == OnlineFailure.SessionExpired) { Auth.Logout(); SignOutLocally(); return result; }

            // Firebase cannot be reached: continue with this player's copy on this device, if there is one.
            GameProgress.UseSlot(uid);
            if (allowOffline && GameProgress.HasLocalData)
            {
                EnterSession(PlayerPrefs.GetString(NameKey, "Adventurer"));
                Saves.ContinueOffline();
                return OnlineResult.Success;
            }
            SignOutLocally();
            return result;
        }

        void EnterSession(string username)
        {
            Username = username; State = SessionState.SignedIn; Expired = false;
            PlayerPrefs.SetString(NameKey, username); PlayerPrefs.Save();
            knownSettings = PlayerDocument.PlayerSettings.Current;
        }

        void SignOutLocally()
        {
            Saves.Stop();
            GameProgress.UseSlot(SignedOutSlot);
            Username = ""; State = SessionState.SignedOut;
        }

        /// <summary>
        /// Logs out. Pending progress is uploaded first; if that is not possible it stays in this account's slot on the
        /// device and is uploaded at the next login. Cloud progress is never deleted.
        /// </summary>
        public async Task Logout()
        {
            if (SignedIn && !Expired) await Saves.Flush(6);
            Auth?.Logout();
            SignOutLocally();
            Expired = false;
            PlayerPrefs.DeleteKey(NameKey);
            PlayerDocument.PlayerSettings.Default.Apply();
        }

        /// <summary>Takes over progress from another device when the menu opens and nothing here is waiting to be uploaded.</summary>
        public async Task RefreshFromCloud()
        {
            if (!SignedIn || Expired || Saves.Busy || GameProgress.Data.unsynced) return;
            string uid = Auth.Uid; int changes = GameProgress.ChangeCount;
            var (result, document) = await Store.LoadPlayer();
            if (!this || !SignedIn || Auth.Uid != uid) return;
            if (result.Failure == OnlineFailure.SessionExpired) { Expired = true; ProgressReloaded?.Invoke(); return; }
            if (!result.Ok || changes != GameProgress.ChangeCount || document.Version == GameProgress.Data.cloudVersion) return;
            GameProgress.Adopt(document.Save); document.Settings.Apply(); knownSettings = document.Settings;
            Saves.MarkSaved(document.SavedAt);
            ProgressReloaded?.Invoke();
        }

        void OnSettingsSaved()
        {
            var now = PlayerDocument.PlayerSettings.Current;
            if (!SignedIn || now.SameAs(knownSettings)) return;
            knownSettings = now;
            GameProgress.RequestUpload();
        }

        // ---------------- leaving the game ----------------
        bool OnWantsToQuit()
        {
            if (quitting || !SignedIn || Expired || !GameProgress.Data.unsynced || !NetworkStatusManager.Online) return true;
            quitting = true;
            FinishAndQuit();
            return false;
        }

        async void FinishAndQuit()
        {
            try { await Saves.Flush(4); }
            catch (Exception e) { Debug.LogException(e); }
            Application.Quit();
        }
    }
}
