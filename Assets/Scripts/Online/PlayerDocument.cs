using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace LostKingdom.Online
{
    /// <summary>
    /// The cloud copy of one player, stored at players/{uid}. Converts between the game's <see cref="SaveData"/> and
    /// Firestore's typed fields, and merges two copies when the same account was used on two devices.
    /// </summary>
    public sealed class PlayerDocument
    {
        public string Username;
        public SaveData Save;
        public PlayerSettings Settings;
        public string LastDevice;
        /// <summary>Firestore's update time. An upload only succeeds while this is still the current version.</summary>
        public string Version;
        public DateTime? SavedAt;

        /// <summary>Settings that follow the player. Fullscreen and graphics quality stay with the device.</summary>
        public struct PlayerSettings
        {
            public float master, music, sensitivity; public bool invertY;

            public static readonly PlayerSettings Default = new PlayerSettings { master = .8f, music = .55f, sensitivity = 1f, invertY = false };
            public static PlayerSettings Current => new PlayerSettings { master = GameSettings.MasterVolume, music = GameSettings.MusicVolume, sensitivity = GameSettings.Sensitivity, invertY = GameSettings.InvertY };

            public void Apply()
            {
                GameSettings.MasterVolume = master; GameSettings.MusicVolume = music; GameSettings.Sensitivity = sensitivity; GameSettings.InvertY = invertY;
                PlayerPrefs.Save();
            }

            public bool SameAs(PlayerSettings o) => Mathf.Approximately(master, o.master) && Mathf.Approximately(music, o.music) && Mathf.Approximately(sensitivity, o.sensitivity) && invertY == o.invertY;
        }

        /// <summary>Fields written by a save. username, usernameKey and createdAt are never changed after registration.</summary>
        static readonly string[] ProgressFields =
        {
            "schema", "journey", "started", "currentLevel", "collectedCrystals", "unlockedLevels", "kingdomRestored", "puzzleFlags", "discoveredPlaces",
            "checkpoint", "score", "bestScore", "achievements", "settings", "changedAt", "lastDevice"
        };

        public static List<object> FieldMask { get { var l = new List<object>(); foreach (var f in ProgressFields) l.Add(f); return l; } }

        // ---------------- to Firestore ----------------
        public static Dictionary<string, object> ToFields(SaveData d, PlayerSettings s, string device) => Json.Obj(
            "schema", Int(3),
            "journey", Int(d.journey),
            "started", Bool(d.started),
            "currentLevel", Int(d.levelIndex),
            "collectedCrystals", List(d.crystals, Bool),
            "unlockedLevels", Int(d.unlockedLevels),
            "kingdomRestored", Bool(d.completed),
            "puzzleFlags", List(d.flags, Str),
            "discoveredPlaces", List(d.discovered, Str),
            "checkpoint", Map(Json.Obj("scene", Str(d.checkpoint.scene), "name", Str(d.checkpoint.name), "objective", Str(d.checkpoint.objective),
                "x", Num(d.checkpoint.x), "y", Num(d.checkpoint.y), "z", Num(d.checkpoint.z), "yaw", Num(d.checkpoint.yaw))),
            "score", Int(GameProgress.ScoreOf(d)),
            "bestScore", Int(Math.Max(d.bestScore, GameProgress.ScoreOf(d))),
            "achievements", List(d.achievements, Str),
            "settings", Map(Json.Obj("masterVolume", Num(s.master), "musicVolume", Num(s.music), "sensitivity", Num(s.sensitivity), "invertY", Bool(s.invertY))),
            "changedAt", Int(d.changedAt),
            "lastDevice", Str(device));

        public static Dictionary<string, object> Str(string v) => Json.Obj("stringValue", v ?? "");
        static Dictionary<string, object> Int(long v) => Json.Obj("integerValue", v.ToString(CultureInfo.InvariantCulture));
        static Dictionary<string, object> Num(float v) => Json.Obj("doubleValue", v);
        static Dictionary<string, object> Bool(bool v) => Json.Obj("booleanValue", v);
        static Dictionary<string, object> Map(Dictionary<string, object> fields) => Json.Obj("mapValue", Json.Obj("fields", fields));
        static Dictionary<string, object> List<T>(IEnumerable<T> items, Func<T, Dictionary<string, object>> convert)
        {
            var values = new List<object>(); foreach (var i in items) values.Add(convert(i));
            return Json.Obj("arrayValue", Json.Obj("values", values));
        }

        // ---------------- from Firestore ----------------
        public static PlayerDocument FromBody(object body)
        {
            object f = Json.Get(body, "fields");
            object cp = Json.Get(f, "checkpoint", "mapValue", "fields"), st = Json.Get(f, "settings", "mapValue", "fields");
            var save = new SaveData
            {
                journey = (int)ReadInt(f, "journey"), started = ReadBool(f, "started"), levelIndex = (int)ReadInt(f, "currentLevel"),
                unlockedLevels = (int)ReadInt(f, "unlockedLevels", 1), completed = ReadBool(f, "kingdomRestored"),
                flags = ReadStrings(f, "puzzleFlags"), discovered = ReadStrings(f, "discoveredPlaces"), achievements = ReadStrings(f, "achievements"),
                bestScore = (int)ReadInt(f, "bestScore"), changedAt = ReadInt(f, "changedAt"),
                checkpoint = new CheckpointData
                {
                    scene = ReadStr(cp, "scene"), name = ReadStr(cp, "name"), objective = ReadStr(cp, "objective"),
                    x = ReadNum(cp, "x"), y = ReadNum(cp, "y"), z = ReadNum(cp, "z"), yaw = ReadNum(cp, "yaw")
                }
            };
            var crystals = Values(f, "collectedCrystals");
            for (int i = 0; i < 3 && i < crystals.Count; i++) save.crystals[i] = Json.Get(crystals[i], "booleanValue") is bool b && b;
            GameProgress.Repair(save);
            var document = new PlayerDocument
            {
                Username = ReadStr(f, "username"), Save = save, LastDevice = ReadStr(f, "lastDevice"), Version = Json.Str(body, "updateTime") ?? "",
                Settings = new PlayerSettings { master = ReadNum(st, "masterVolume", .8f), music = ReadNum(st, "musicVolume", .55f), sensitivity = ReadNum(st, "sensitivity", 1f), invertY = ReadBool(st, "invertY") }
            };
            if (DateTime.TryParse(Json.Str(f, "lastSaved", "timestampValue"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var at)) document.SavedAt = at;
            save.cloudVersion = document.Version;
            return document;
        }

        static string ReadStr(object f, string name) => Json.Str(f, name, "stringValue") ?? "";
        static bool ReadBool(object f, string name) => Json.Get(f, name, "booleanValue") is bool b && b;
        static long ReadInt(object f, string name, long fallback = 0) => long.TryParse(Json.Str(f, name, "integerValue"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : fallback;
        static float ReadNum(object f, string name, float fallback = 0)
        {
            if (Json.Get(f, name, "doubleValue") is double d) return (float)d;
            return long.TryParse(Json.Str(f, name, "integerValue"), out long i) ? i : fallback; // Whole numbers may come back as integers.
        }
        static List<object> Values(object f, string name) => Json.Get(f, name, "arrayValue", "values") as List<object> ?? new List<object>();
        static List<string> ReadStrings(object f, string name)
        {
            var l = new List<string>(); foreach (var v in Values(f, name)) if (Json.Str(v, "stringValue") is string s) l.Add(s);
            return l;
        }

        // ---------------- merging ----------------
        /// <summary>
        /// Combines the copy on this device with a newer cloud copy. The journey itself (level, puzzles, resting place) comes
        /// from whichever was played last. Crystals of the same journey, unlocked levels, achievements and the best score are
        /// never lost.
        /// </summary>
        public static SaveData Merge(SaveData local, SaveData cloud)
        {
            bool localIsNewer = local.changedAt >= cloud.changedAt;
            SaveData newer = localIsNewer ? local : cloud, older = localIsNewer ? cloud : local;
            var merged = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(newer));
            GameProgress.Repair(merged);
            if (newer.journey == older.journey)
            {
                for (int i = 0; i < 3; i++) merged.crystals[i] |= older.crystals[i];
                merged.completed |= older.completed;
            }
            merged.journey = Math.Max(local.journey, cloud.journey);
            merged.unlockedLevels = Math.Max(local.unlockedLevels, cloud.unlockedLevels);
            merged.bestScore = Math.Max(local.bestScore, cloud.bestScore);
            foreach (var a in older.achievements) if (!merged.achievements.Contains(a)) merged.achievements.Add(a);
            merged.cloudVersion = cloud.cloudVersion;
            merged.unsynced = true;
            return merged;
        }
    }
}
