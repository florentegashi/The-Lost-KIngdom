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
        // Browsers start in the lighter quality and only allow fullscreen after the player asks for it.
#if UNITY_WEBGL && !UNITY_EDITOR
        const int DesktopDefault = 0;
#else
        const int DesktopDefault = 1;
#endif
        /// <summary>Raised when a settings panel is closed, so the signed-in player's settings can follow them.</summary>
        public static event System.Action Saved;

        public static bool HighQuality { get => PlayerPrefs.GetInt("HighQuality", DesktopDefault) == 1; set { PlayerPrefs.SetInt("HighQuality", value ? 1 : 0); Apply(); } }
        public static bool Fullscreen { get => PlayerPrefs.GetInt("Fullscreen", DesktopDefault) == 1; set { PlayerPrefs.SetInt("Fullscreen", value ? 1 : 0); Apply(); } }

        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            if (AudioDirector.Instance) AudioDirector.Instance.RefreshVolumes();
#if UNITY_WEBGL && !UNITY_EDITOR
            // Browser builds contain only the Mobile level: the PC level is too heavy for many graphics chips in a browser.
            // "High graphics quality" therefore makes this level sharper instead of switching to a level that is not there.
            string wanted = "Mobile";
#else
            string wanted = HighQuality ? "PC" : "Mobile";
#endif
            for (int i = 0; i < QualitySettings.names.Length; i++)
                if (QualitySettings.names[i] == wanted && QualitySettings.GetQualityLevel() != i) QualitySettings.SetQualityLevel(i, true);
#if UNITY_WEBGL && !UNITY_EDITOR
            if (UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset is { } pipeline) { pipeline.renderScale = HighQuality ? 1 : .8f; pipeline.shadowDistance = HighQuality ? 60 : 34; }
#endif
            if (!Application.isEditor && Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
        }

        public static void Save() { PlayerPrefs.Save(); Saved?.Invoke(); }
    }
}
