using System;
using System.Threading.Tasks;
using UnityEngine;

namespace LostKingdom.Online
{
    /// <summary>
    /// Copies the signed-in player's progress to Firestore. Every change is first written to the device by GameProgress;
    /// this class groups changes that happen close together into one upload, retries with growing pauses while the
    /// connection is down, and merges when the account was also used on another device.
    /// </summary>
    public sealed class FirestoreSaveManager : MonoBehaviour
    {
        public enum SaveState { Off, Saved, Saving, WaitingForConnection, Failed }

        const float GroupSeconds = 2f, MinInterval = 5f, MaxBackoff = 60f;

        PlayerSessionManager session;
        bool pending, active;
        float dueAt, lastUpload = -100;
        int attempts, epoch;

        public bool Busy { get; private set; }
        public bool Pending => pending || Busy;
        public SaveState State { get; private set; }
        public string FailureMessage { get; private set; } = "";
        /// <summary>When the cloud last confirmed this player's progress (UTC).</summary>
        public DateTime? LastCloudSave { get; private set; }
        public int Uploads { get; private set; }

        public event Action<SaveState> StateChanged;
        public event Action MergedFromOtherDevice;

        static float Now => Time.realtimeSinceStartup;

        internal void Bind(PlayerSessionManager owner) { session = owner; Stop(); }

        void OnEnable() { GameProgress.Saved += OnProgressSaved; NetworkStatusManager.Changed += OnNetworkChanged; }
        void OnDisable() { GameProgress.Saved -= OnProgressSaved; NetworkStatusManager.Changed -= OnNetworkChanged; }

        void OnProgressSaved() { if (session && session.SignedIn) Request(); }
        void OnNetworkChanged(bool online) { if (online && pending) dueAt = Mathf.Min(dueAt, Now + 1); }
        void OnApplicationPause(bool paused) { if (paused && pending) dueAt = Now; }

        /// <summary>Asks for an upload soon. Calling it often is cheap: requests are grouped.</summary>
        public void Request()
        {
            active = true;
            if (pending) return;
            pending = true;
            dueAt = Mathf.Max(Now + GroupSeconds, lastUpload + MinInterval);
        }

        internal void MarkSaved(DateTime? at) { active = true; pending = false; attempts = 0; LastCloudSave = at; Set(SaveState.Saved); }

        internal void ContinueOffline() { active = true; pending = true; attempts = 1; dueAt = Now + 5; Set(SaveState.WaitingForConnection); }

        /// <summary>Forgets the current player. Uploads still under way are ignored when they finish.</summary>
        internal void Stop() { epoch++; active = pending = Busy = false; attempts = 0; LastCloudSave = null; Set(SaveState.Off); }

        void Update()
        {
            NetworkStatusManager.Poll();
            if (active && pending && !Busy && !session.Expired && Now >= dueAt) Run();
        }

        async void Run()
        {
            try { await Upload(); }
            catch (Exception e) { Busy = false; Debug.LogException(e); Fail("Saving online failed. Your progress is kept on this device."); }
        }

        /// <summary>Uploads now and waits until it is done, fails or the time is up. Returns true when nothing is left to upload.</summary>
        public async Task<bool> Flush(float seconds)
        {
            if (!active) return true;
            float end = Now + seconds; int failures = attempts; int current = epoch;
            if (GameProgress.Data.unsynced) { pending = true; dueAt = Mathf.Max(Now, lastUpload + 1.2f); }
            while (Pending && current == epoch && Now < end && attempts <= failures && !session.Expired) await Awaitable.NextFrameAsync();
            return current == epoch && !Pending && !GameProgress.Data.unsynced;
        }

        async Task Upload()
        {
            int current = epoch;
            Busy = true; pending = false;
            if (State != SaveState.WaitingForConnection && State != SaveState.Failed) Set(SaveState.Saving);
            int changes = GameProgress.ChangeCount;
            string basis = GameProgress.Data.cloudVersion;

            var (result, version) = await session.Store.SavePlayer(GameProgress.Data, PlayerDocument.PlayerSettings.Current, PlayerSessionManager.DeviceId);
            if (!this || current != epoch) return;
            lastUpload = Now;

            // A stale version is reported as a conflict, or as "refused" when the rules are evaluated first.
            if (result.Failure == OnlineFailure.Conflict || result.Failure == OnlineFailure.Rejected)
            {
                var (loaded, cloud) = await session.Store.LoadPlayer();
                if (!this || current != epoch) return;
                if (loaded.Ok && cloud.Version != basis)
                {
                    GameProgress.Adopt(PlayerDocument.Merge(GameProgress.Data, cloud.Save));
                    Busy = false; pending = true; dueAt = Now + 1.2f;
                    if (cloud.LastDevice != PlayerSessionManager.DeviceId) MergedFromOtherDevice?.Invoke();
                    return;
                }
                if (!loaded.Ok) result = loaded;
            }

            Busy = false;
            if (result.Ok)
            {
                Uploads++; attempts = 0; LastCloudSave = DateTime.UtcNow;
                GameProgress.MarkUploaded(version ?? basis, changes);
                if (GameProgress.Data.unsynced) { pending = true; dueAt = Now + MinInterval; }
                Set(SaveState.Saved);
                return;
            }

            pending = true; attempts++;
            if (result.Failure == OnlineFailure.SessionExpired)
            {
                session.Expired = true;
                Fail("Your session has ended. Log in again from the main menu to save online.");
                return;
            }
            float pause = Mathf.Min(MaxBackoff, 2f * Mathf.Pow(2, Mathf.Min(attempts, 6)));
            dueAt = Now + pause * UnityEngine.Random.Range(.8f, 1.2f);
            if (result.Failure == OnlineFailure.Network) Set(SaveState.WaitingForConnection);
            else Fail("Saving online failed. Your progress is kept on this device and will be sent again.");
        }

        void Fail(string message) { FailureMessage = message; Set(SaveState.Failed); }

        void Set(SaveState state)
        {
            bool changed = State != state; State = state;
            if (changed) StateChanged?.Invoke(state);
        }
    }
}
