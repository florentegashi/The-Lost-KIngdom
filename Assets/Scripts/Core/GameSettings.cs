using UnityEngine;

namespace LostKingdom
{
    /// <summary>Player preferences shared by the main menu and the in-game pause menu.</summary>
    public static class GameSettings
    {
        public static float MasterVolume { get => PlayerPrefs.GetFloat("Volume", .8f); set { PlayerPrefs.SetFloat("Volume", Mathf.Clamp01(value)); Apply(); } }
        public static float MusicVolume { get => PlayerPrefs.GetFloat("MusicVolume", .55f); set { PlayerPrefs.SetFloat("MusicVolume", Mathf.Clamp01(value)); Apply(); } }
        public static float Sensitivity { get => PlayerPrefs.GetFloat("Sensitivity", 1f); set => PlayerPrefs.SetFloat("Sensitivity", Mathf.Clamp(value, .2f, 3f)); }
        public static bool InvertY { get => PlayerPrefs.GetInt("InvertY", 0) == 1; set => PlayerPrefs.SetInt("InvertY", value ? 1 : 0); }
        public static bool HighQuality { get => PlayerPrefs.GetInt("HighQuality", 1) == 1; set { PlayerPrefs.SetInt("HighQuality", value ? 1 : 0); Apply(); } }
        public static bool Fullscreen { get => PlayerPrefs.GetInt("Fullscreen", 1) == 1; set { PlayerPrefs.SetInt("Fullscreen", value ? 1 : 0); Apply(); } }

        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            if (AudioDirector.Instance) AudioDirector.Instance.RefreshVolumes();
            string wanted = HighQuality ? "PC" : "Mobile";
            for (int i = 0; i < QualitySettings.names.Length; i++)
                if (QualitySettings.names[i] == wanted && QualitySettings.GetQualityLevel() != i) QualitySettings.SetQualityLevel(i, true);
            if (!Application.isEditor && Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
