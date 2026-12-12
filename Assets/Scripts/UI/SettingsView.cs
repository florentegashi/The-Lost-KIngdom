using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LostKingdom
{
    /// <summary>Settings panel shared by the main menu and the pause menu.</summary>
    public static class SettingsView
    {
        public static GameObject Build(Transform parent, UnityAction onBack)
        {
            var panel = UIKit.Panel(parent, "Settings panel");
            var rect = panel.rectTransform;
            UIKit.Place(rect, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1180, 720));

            var title = UIKit.Text(rect, "SETTINGS", 44, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont);
            UIKit.PlacePivot(title.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -36), new Vector2(800, 60));
            title.characterSpacing = 10;
            var rule = UIKit.Image(rect, UIKit.Divider(), new Color(.87f, .73f, .45f, .8f));
            UIKit.PlacePivot(rule.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -100), new Vector2(460, 22));

            var left = UIKit.Rect(rect, "Options");
            UIKit.PlacePivot(left, new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -150), new Vector2(580, 460));
            UIKit.Column(left, 14, TextAnchor.UpperLeft);
            UIKit.Slider(left, "Master volume", 0, 1, GameSettings.MasterVolume, v => GameSettings.MasterVolume = v);
            UIKit.Slider(left, "Music volume", 0, 1, GameSettings.MusicVolume, v => GameSettings.MusicVolume = v);
            UIKit.Slider(left, "Camera sensitivity", .2f, 3f, GameSettings.Sensitivity, v => GameSettings.Sensitivity = v);
            UIKit.Toggle(left, "Invert camera vertical", GameSettings.InvertY, v => GameSettings.InvertY = v);
            UIKit.Toggle(left, "High graphics quality", GameSettings.HighQuality, v => GameSettings.HighQuality = v);
            UIKit.Toggle(left, "Fullscreen", GameSettings.Fullscreen, v => GameSettings.Fullscreen = v);

            var controls = UIKit.Rect(rect, "Controls");
            UIKit.PlacePivot(controls, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-70, -150), new Vector2(420, 460));
            var heading = UIKit.Text(controls, "CONTROLS", 24, UIKit.Gold, TextAlignmentOptions.TopLeft, UIKit.TitleFont);
            UIKit.PlacePivot(heading.rectTransform, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(420, 40));
            heading.characterSpacing = 6;
            string[,] keys = { { "W A S D", "Move" }, { "Mouse", "Look around" }, { "Shift", "Sprint" }, { "Space", "Jump" }, { "E", "Interact" }, { "M", "Map" }, { "Mouse wheel", "Camera distance" }, { "Esc", "Pause" } };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                var k = UIKit.Text(controls, keys[i, 0], 22, UIKit.TextMain, TextAlignmentOptions.MidlineLeft, UIKit.TitleFont);
                UIKit.PlacePivot(k.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -56 - i * 44), new Vector2(190, 40));
                var a = UIKit.Text(controls, keys[i, 1], 23, UIKit.TextDim, TextAlignmentOptions.MidlineLeft);
                UIKit.PlacePivot(a.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(200, -56 - i * 44), new Vector2(220, 40));
            }

            var back = UIKit.Button(rect, "Back", () => { GameSettings.Save(); onBack?.Invoke(); }, new Vector2(260, 58), true);
            UIKit.PlacePivot((RectTransform)back.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 36), new Vector2(260, 58));
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }
    }
}
