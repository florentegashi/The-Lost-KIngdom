using System;
using System.Collections.Generic;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>Last resting place reached in a level. An empty scene means "start of the level".</summary>
    [Serializable]
    public sealed class CheckpointData
    {
        public string scene = "", name = "", objective = "";
        public float x, y, z, yaw;
    }

    [Serializable]
    public sealed class SaveData
    {
        public int version = 3;
        public int levelIndex;
        public bool[] crystals = new bool[3];
        public List<string> discovered = new List<string>();
        public List<string> flags = new List<string>();
        public bool completed;
        public string savedAt;

        // Added in version 3 for player accounts.
        public bool started;
        /// <summary>Counts New Game, so progress of two different journeys is never mixed.</summary>
        public int journey;
        public CheckpointData checkpoint = new CheckpointData();
        // These belong to the player rather than to the current journey: New Game keeps them.
        public int unlockedLevels = 1;
        public int bestScore;
        public List<string> achievements = new List<string>();
        /// <summary>When progress last changed (Unix milliseconds, UTC). Decides which device is newer.</summary>
        public long changedAt;

        // Bookkeeping for this device only; never uploaded.
        public bool unsynced;
        public string cloudVersion = "";
    }

    /// <summary>
    /// Persistent campaign progress (current level, crystals, discovered map areas, puzzle flags, resting place).
    /// Every account has its own slot on the device. The online services listen to <see cref="Saved"/> and copy the
    /// slot of the signed-in player to the cloud; gameplay code only talks to this class.
    /// </summary>
    public static class GameProgress
    {
        const string GuestKey = "LostKingdom.Save.v2", UnlockKey = "LostKingdom.LevelsUnlocked", AccountKey = "LostKingdom.Save.v3.";
        static SaveData data;
        static string slot;

        /// <summary>Raised after progress was written to this device.</summary>
        public static event Action Saved;
        /// <summary>Raised with the title of a newly earned achievement.</summary>
        public static event Action<string> AchievementEarned;
        /// <summary>Increases with every change, so an upload can tell whether progress moved on meanwhile.</summary>
        public static int ChangeCount { get; private set; }

        static string Key => string.IsNullOrEmpty(slot) ? GuestKey : AccountKey + slot;

        public static SaveData Data { get { if (data == null) Load(); return data; } }
        public static bool HasLocalData => PlayerPrefs.HasKey(Key);
        public static bool HasSave => Data.started && !Data.completed;
        public static int CrystalCount { get { int n = 0; foreach (var c in Data.crystals) if (c) n++; return n; } }
        public static bool HasCrystal(int level) => level >= 0 && level < Data.crystals.Length && Data.crystals[level];

        /// <summary>Switches to the progress of one account (its Player ID), or to the device-only slot when null.</summary>
        public static void UseSlot(string playerId) { slot = playerId; data = null; ChangeCount++; }

        public static void Load()
        {
            data = null;
            if (PlayerPrefs.HasKey(Key))
            {
                try { data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key)); }
                catch (Exception e) { Debug.LogWarning("Lost Kingdom save could not be read, starting fresh: " + e.Message); }
            }
            if (data == null) data = new SaveData();
            if (data.version < 3)
            {
                data.version = 3; data.started = true;
                data.unlockedLevels = PlayerPrefs.GetInt(UnlockKey, 1);
            }
            Repair(data);
        }

        /// <summary>Guarantees that no collection is missing, whatever was stored.</summary>
        public static void Repair(SaveData d)
        {
            if (d.crystals == null || d.crystals.Length != 3) d.crystals = new bool[3];
            if (d.discovered == null) d.discovered = new List<string>();
            if (d.flags == null) d.flags = new List<string>();
            if (d.achievements == null) d.achievements = new List<string>();
            if (d.checkpoint == null) d.checkpoint = new CheckpointData();
            d.levelIndex = Mathf.Clamp(d.levelIndex, 0, 2);
            d.unlockedLevels = Mathf.Clamp(d.unlockedLevels, 1, 3);
        }

        public static void Save()
        {
            Data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            Data.changedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            Data.bestScore = Mathf.Max(Data.bestScore, Score);
            Data.unsynced = true;
            ChangeCount++;
            WriteLocal();
            Saved?.Invoke();
        }

        /// <summary>Marks the slot for upload without counting as play, e.g. when only the settings changed.</summary>
        public static void RequestUpload() { Data.unsynced = true; ChangeCount++; WriteLocal(); Saved?.Invoke(); }

        static void WriteLocal() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data)); PlayerPrefs.Save(); }

        /// <summary>Replaces the progress with a copy that came from (or was merged with) the cloud.</summary>
        public static void Adopt(SaveData loaded) { Repair(loaded); data = loaded; ChangeCount++; WriteLocal(); }

        /// <summary>Records the cloud version this device is based on. Progress made during the upload stays marked as unsynced.</summary>
        public static void MarkUploaded(string cloudVersion, int changeCount)
        {
            Data.cloudVersion = cloudVersion;
            if (changeCount == ChangeCount) Data.unsynced = false;
            WriteLocal();
        }

        public static void NewGame()
        {
            var old = Data;
            data = new SaveData
            {
                started = true, journey = old.journey + 1,
                unlockedLevels = UnlockedLevels, achievements = old.achievements, bestScore = old.bestScore, cloudVersion = old.cloudVersion
            };
            Save();
        }

        public static void Erase() { PlayerPrefs.DeleteKey(Key); if (string.IsNullOrEmpty(slot)) PlayerPrefs.DeleteKey(UnlockKey); data = new SaveData(); ChangeCount++; }

        /// <summary>Number of chapters open in the Levels menu (1 to 3). Chapter n+1 opens once crystal n is recovered, and stays open after a new game.</summary>
        public static int UnlockedLevels
        {
            get { int n = Data.unlockedLevels; for (int i = 0; i < 2; i++) if (HasCrystal(i)) n = Mathf.Max(n, i + 2); return Mathf.Clamp(n, 1, 3); }
        }

        public static bool IsUnlocked(int level) => level >= 0 && level < UnlockedLevels;

        public static void EnterLevel(int index)
        {
            Data.started = true;
            Data.levelIndex = Mathf.Clamp(index, 0, 2);
            if (Data.checkpoint.scene != Levels.All[Data.levelIndex].Scene) Data.checkpoint = new CheckpointData();
            Save();
        }

        public static void MarkCrystal(int level)
        {
            if (level < 0 || level >= 3) return;
            Data.crystals[level] = true;
            if (level < 2) Data.levelIndex = level + 1;
            Data.unlockedLevels = Mathf.Max(Data.unlockedLevels, Mathf.Min(3, level + 2));
            Data.checkpoint = new CheckpointData();
            Award("crystal-" + (level + 1));
            Save();
        }

        public static void MarkCompleted() { Data.completed = true; Award("kingdom-restored"); Save(); }

        public static bool IsDiscovered(string id) => Data.discovered.Contains(id);
        public static bool Discover(string id)
        {
            if (string.IsNullOrEmpty(id) || Data.discovered.Contains(id)) return false;
            Data.discovered.Add(id);
            if (Data.discovered.Count >= 10) Award("wayfarer");
            Save(); return true;
        }

        public static bool HasFlag(string id) => Data.flags.Contains(id);
        public static void SetFlag(string id) { if (!Data.flags.Contains(id)) { Data.flags.Add(id); Save(); } }

        /// <summary>Clears per-level discoveries, flags and the resting place so a replayed level starts fresh.</summary>
        public static void ResetLevelState(string scene)
        {
            Data.discovered.RemoveAll(d => d.StartsWith(scene + "/"));
            Data.flags.RemoveAll(f => f.StartsWith(scene + "/"));
            if (Data.checkpoint.scene == scene) Data.checkpoint = new CheckpointData();
            Save();
        }

        // ---------------- resting places ----------------
        public static bool HasCheckpoint(string scene) => !string.IsNullOrEmpty(scene) && Data.checkpoint.scene == scene;

        public static void SetCheckpoint(string scene, string name, Vector3 position, float yaw, string objective)
        {
            Data.checkpoint = new CheckpointData { scene = scene, name = name ?? "", objective = objective ?? "", x = position.x, y = position.y, z = position.z, yaw = yaw };
            Award("first-rest");
            Save();
        }

        /// <summary>Keeps the objective of the resting place current. Stored with the next save.</summary>
        public static void RememberObjective(string scene, string objective) { if (HasCheckpoint(scene)) Data.checkpoint.objective = objective; }

        public static void ClearCheckpoint() { Data.checkpoint = new CheckpointData(); Save(); }

        // ---------------- score and achievements (derived from real progress) ----------------
        /// <summary>Score of the current journey: crystals 1000, solved puzzles and read carvings 150, discovered places 50, restoring the kingdom 2000.</summary>
        public static int Score => ScoreOf(Data);

        public static int ScoreOf(SaveData d)
        {
            int crystals = 0; foreach (var c in d.crystals) if (c) crystals++;
            return crystals * 1000 + d.flags.Count * 150 + d.discovered.Count * 50 + (d.completed ? 2000 : 0);
        }

        public static readonly (string id, string title, string how)[] Achievements =
        {
            ("first-rest", "A Moment's Peace", "Reach a resting place"),
            ("crystal-1", "Verdant Light", "Recover the crystal of the Mystic Forest"),
            ("crystal-2", "Deep Echoes", "Recover the crystal of the Ancient Cave"),
            ("crystal-3", "Light of Dawn", "Recover the crystal of the Lost Temple"),
            ("wayfarer", "Wayfarer", "Discover ten places in one journey"),
            ("kingdom-restored", "Restorer of the Realm", "Return all light to the kingdom"),
        };

        static void Award(string id)
        {
            if (Data.achievements.Contains(id)) return;
            Data.achievements.Add(id);
            foreach (var a in Achievements) if (a.id == id) AchievementEarned?.Invoke(a.title);
        }
    }
}
