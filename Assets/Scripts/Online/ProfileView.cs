using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LostKingdom.Online
{
    /// <summary>Profile panel of the main menu: who is signed in, progress, achievements, connection, cloud save state and logout.</summary>
    public sealed class ProfileView : MonoBehaviour
    {
        PlayerSessionManager session;
        TMP_Text who, progress, honours, status;
        Button logout;

        public static ProfileView Build(Transform parent, Action onBack, Action onLogout)
        {
            var panel = UIKit.Panel(parent, "Profile");
            UIKit.Place(panel.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1180, 740));
            var view = panel.gameObject.AddComponent<ProfileView>(); view.session = PlayerSessionManager.Instance;
            Vector2 top = new Vector2(.5f, 1), left = new Vector2(0, 1), right = new Vector2(1, 1), bottom = new Vector2(.5f, 0);
            var title = UIKit.Text(panel.transform, "PROFILE", 44, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont); title.characterSpacing = 10;
            UIKit.PlacePivot(title.rectTransform, top, top, new Vector2(0, -34), new Vector2(800, 60));
            view.who = UIKit.Text(panel.transform, "", 25, UIKit.TextMain, TextAlignmentOptions.Top);
            UIKit.PlacePivot(view.who.rectTransform, top, top, new Vector2(0, -104), new Vector2(1040, 100));
            view.progress = UIKit.Text(panel.transform, "", 24, UIKit.TextMain, TextAlignmentOptions.TopLeft); view.progress.lineSpacing = 14;
            UIKit.PlacePivot(view.progress.rectTransform, left, left, new Vector2(70, -226), new Vector2(460, 330));
            view.honours = UIKit.Text(panel.transform, "", 22, UIKit.TextMain, TextAlignmentOptions.TopLeft); view.honours.lineSpacing = 10;
            UIKit.PlacePivot(view.honours.rectTransform, right, right, new Vector2(-70, -226), new Vector2(540, 330));
            view.status = UIKit.Text(panel.transform, "", 22, UIKit.TextDim, TextAlignmentOptions.Center);
            UIKit.PlacePivot(view.status.rectTransform, bottom, bottom, new Vector2(0, 108), new Vector2(1040, 60));
            view.logout = UIKit.Button(panel.transform, "Log out", () => onLogout(), new Vector2(280, 58));
            UIKit.PlacePivot((RectTransform)view.logout.transform, bottom, bottom, new Vector2(-150, 34), new Vector2(280, 58));
            var back = UIKit.Button(panel.transform, "Back", () => onBack(), new Vector2(280, 58), true);
            UIKit.PlacePivot((RectTransform)back.transform, bottom, bottom, new Vector2(150, 34), new Vector2(280, 58));
            panel.gameObject.SetActive(false);
            return view;
        }

        void OnEnable() { if (session) Refresh(); }

        void Refresh()
        {
            var d = GameProgress.Data;
            who.text = session.SignedIn
                ? "<size=34><color=#EBD9B3>" + session.Username + "</color></size>\n<color=#B8B39E>" + Hide(session.Auth.Email) + "   ·   Player ID " + session.Auth.Uid + "</color>"
                : "<size=34><color=#EBD9B3>Playing on this device</color></size>\n<color=#B8B39E>Progress is not saved online.</color>";
            int carvings = d.flags.Count;
            string crystals = "";
            for (int i = 0; i < 3; i++) if (d.crystals[i]) crystals += "\n   " + Levels.All[i].CrystalName;
            progress.text = "<color=#DEBA73>Journey</color>\nChapter " + Levels.All[d.levelIndex].Numeral + "  ·  " + Levels.All[d.levelIndex].Title +
                "\nLevels open: " + GameProgress.UnlockedLevels + " of 3\nPuzzles and carvings: " + carvings + "\nPlaces discovered: " + d.discovered.Count +
                "\nScore: " + GameProgress.Score + "   (best " + Mathf.Max(d.bestScore, GameProgress.Score) + ")\n<color=#DEBA73>Satchel</color>" + (crystals.Length > 0 ? crystals : "\n   No crystals yet");
            string list = "<color=#DEBA73>Achievements</color>";
            foreach (var a in GameProgress.Achievements)
                list += d.achievements.Contains(a.id) ? "\n" + a.title + "  <color=#B8B39E>" + a.how + "</color>" : "\n<color=#77756A>" + a.title + "  " + a.how + "</color>";
            honours.text = list;
            logout.gameObject.SetActive(session.SignedIn);
        }

        /// <summary>Shows only the start of the email address, in case someone else is looking at the screen.</summary>
        static string Hide(string email)
        {
            int at = (email ?? "").IndexOf('@');
            return at < 1 ? "" : email.Substring(0, Mathf.Min(2, at)) + "***" + email.Substring(at);
        }

        void Update()
        {
            if (!session.SignedIn) { status.text = ""; return; }
            string network = NetworkStatusManager.Online ? "Online" : "Offline";
            string saved = session.Saves.LastCloudSave is DateTime at ? "Last saved to the cloud " + at.ToLocalTime().ToString("dd.MM.yyyy HH:mm") : "Not saved to the cloud in this session yet";
            status.text = network + "  ·  " + SaveStatusUI.Describe(session.Saves) + "\n" + saved;
        }
    }
}
