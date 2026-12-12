using UnityEngine;

namespace LostKingdom
{
    /// <summary>Static description of the three crystal levels and the menu scene.</summary>
    public sealed class LevelInfo
    {
        public readonly int Index;
        public readonly string Scene, Title, Numeral, CrystalName, Tagline;
        public readonly Color Accent;
        public LevelInfo(int index, string scene, string title, string numeral, string crystal, string tagline, Color accent)
        { Index = index; Scene = scene; Title = title; Numeral = numeral; CrystalName = crystal; Tagline = tagline; Accent = accent; }
    }

    public static class Levels
    {
        public const string MainMenuScene = "MainMenu";
        public const string EndingScene = "MainMenu";

        public static readonly LevelInfo[] All =
        {
            new LevelInfo(0, "MysticForest", "Mystic Forest", "I", "Crystal of Verdant Light", "Where the old roots remember the light.", new Color(.45f, .95f, .7f)),
            new LevelInfo(1, "AncientCave", "Ancient Cave", "II", "Crystal of Deep Echoes", "Beneath the mountain, the old machines still turn.", new Color(.45f, .7f, 1f)),
            new LevelInfo(2, "LostTemple", "Lost Temple", "III", "Crystal of Dawn", "The last light sleeps where the kings once prayed.", new Color(1f, .78f, .4f)),
        };

        public static LevelInfo ForScene(string scene)
        {
            foreach (var level in All) if (level.Scene == scene) return level;
            return null;
        }

        public static LevelInfo Current => ForScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        public static LevelInfo Next(LevelInfo level) => level != null && level.Index + 1 < All.Length ? All[level.Index + 1] : null;
    }
}
