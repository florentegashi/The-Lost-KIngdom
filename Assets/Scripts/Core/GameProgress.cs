using System;
using System.Collections.Generic;
using UnityEngine;

namespace LostKingdom
{
    [Serializable]
    public sealed class SaveData
    {
        public int version = 2;
        public int levelIndex;
        public bool[] crystals = new bool[3];
        public List<string> discovered = new List<string>();
        public List<string> flags = new List<string>();
        public bool completed;
        public string savedAt;
    }

    /// <summary>Persistent campaign progress (current level, crystals, discovered map areas, puzzle flags).</summary>
    public static class GameProgress
    {
        const string Key = "LostKingdom.Save.v2", UnlockKey = "LostKingdom.LevelsUnlocked";
        static SaveData data;

        public static SaveData Data { get { if (data == null) Load(); return data; } }
        public static bool HasSave => PlayerPrefs.HasKey(Key) && !Data.completed;
        public static int CrystalCount { get { int n = 0; foreach (var c in Data.crystals) if (c) n++; return n; } }
        public static bool HasCrystal(int level) => level >= 0 && level < Data.crystals.Length && Data.crystals[level];

        public static void Load()
        {
            data = null;
            if (PlayerPrefs.HasKey(Key))
            {
                try { data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key)); }
                catch (Exception e) { Debug.LogWarning("Lost Kingdom save could not be read, starting fresh: " + e.Message); }
            }
            if (data == null) data = new SaveData();
            if (data.crystals == null || data.crystals.Length != 3) data.crystals = new bool[3];
            if (data.discovered == null) data.discovered = new List<string>();
            if (data.flags == null) data.flags = new List<string>();
        }

        public static void Save()
        {
            Data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        public static void NewGame()
        {
            data = new SaveData();
            Save();
        }

        public static void Erase() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.DeleteKey(UnlockKey); data = new SaveData(); }

        /// <summary>Number of chapters open in the Levels menu (1 to 3). Chapter n+1 opens once crystal n is recovered, and stays open after a new game.</summary>
        public static int UnlockedLevels
        {
            get { int n = PlayerPrefs.GetInt(UnlockKey, 1); for (int i = 0; i < 2; i++) if (HasCrystal(i)) n = Mathf.Max(n, i + 2); return Mathf.Clamp(n, 1, 3); }
        }

        public static bool IsUnlocked(int level) => level >= 0 && level < UnlockedLevels;

        public static void EnterLevel(int index) { Data.levelIndex = Mathf.Clamp(index, 0, 2); Save(); }

        public static void MarkCrystal(int level)
        {
            if (level < 0 || level >= 3) return;
            Data.crystals[level] = true;
            if (level < 2) Data.levelIndex = level + 1;
            PlayerPrefs.SetInt(UnlockKey, Mathf.Max(PlayerPrefs.GetInt(UnlockKey, 1), Mathf.Min(3, level + 2)));
            Save();
        }

        public static void MarkCompleted() { Data.completed = true; Save(); }

        public static bool IsDiscovered(string id) => Data.discovered.Contains(id);
        public static bool Discover(string id)
        {
            if (string.IsNullOrEmpty(id) || Data.discovered.Contains(id)) return false;
            Data.discovered.Add(id); Save(); return true;
        }

        public static bool HasFlag(string id) => Data.flags.Contains(id);
        public static void SetFlag(string id) { if (!Data.flags.Contains(id)) { Data.flags.Add(id); Save(); } }

        /// <summary>Clears per-level discoveries and flags so a replayed level starts fresh.</summary>
        public static void ResetLevelState(string scene)
        {
            Data.discovered.RemoveAll(d => d.StartsWith(scene + "/"));
            Data.flags.RemoveAll(f => f.StartsWith(scene + "/"));
            Save();
        }
    }
}
