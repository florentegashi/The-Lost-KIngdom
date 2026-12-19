using System.Collections;
using LostKingdom.Online;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LostKingdom
{
    /// <summary>
    /// Title screen: kingdom vista, menu (Continue / New Game / Settings / Credits / Exit),
    /// the opening story, and the ending when the last crystal has been recovered.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        public static bool PlayEndingOnLoad;

        public KingdomDiorama world;
        public KingdomStory story;
        public Camera cam;

        Canvas canvas;
        CanvasGroup menuGroup;
        GameObject settings, credits, confirm, victory, levels;
        Button continueButton;
        Image[] crystalIcons;
        AccountScreens accounts;
        ProfileView profile;
        Vector3 camBase;
        bool idle;

        void Start()
        {
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            AudioDirector.Ensure();
            AudioDirector.Prewarm(Music.Menu, Ambience.Night);
            AudioDirector.Prewarm(Music.Victory, Ambience.Forest);
            UIKit.EnsureEventSystem();
            BuildUI();
            if (!story) story = gameObject.AddComponent<KingdomStory>();
            story.world = world; story.cam = cam;
            PlayerSessionManager.Instance.ProgressReloaded += OnProgressReloaded;
            if (PlayEndingOnLoad) { PlayEndingOnLoad = false; StartCoroutine(Ending()); }
            else EnterIdle(true);
        }

        void OnDestroy() { if (PlayerSessionManager.Existing) PlayerSessionManager.Existing.ProgressReloaded -= OnProgressReloaded; }

        /// <summary>The cloud had newer progress, or the session ended: show the title again with the current state.</summary>
        void OnProgressReloaded() { if (idle && menuGroup.interactable) EnterIdle(false); }

        async void Logout()
        {
            CloseOverlay(profile.gameObject, false);
            ShowMenu(false);
            await PlayerSessionManager.Instance.Logout();
            if (this) EnterIdle(false);
        }

        void EnterIdle(bool fadeIn)
        {
            bool restored = GameProgress.Data.completed;
            world.SetGolden(restored ? 1 : 0);
            world.ResetCrystals();
            world.SetCrystalsVisible(restored);
            for (int i = 0; i < 3; i++) world.SetBeacon(i, !restored && !GameProgress.HasCrystal(i));
            if (world.adventurer) world.adventurer.gameObject.SetActive(false);
            camBase = world.menuCamera.position;
            cam.transform.position = camBase; cam.transform.LookAt(world.menuLookAt);
            cam.fieldOfView = 42;
            idle = true;
            AudioDirector.Instance.PlayMusic(Music.Menu, 2.5f);
            AudioDirector.Instance.PlayAmbience(restored ? Ambience.Forest : Ambience.Night, 2.5f);
            RefreshCrystals();
            if (PlayerSessionManager.Instance.CanPlay)
            {
                accounts.Hide(); RefreshContinue(); ShowMenu(true);
                if (fadeIn) _ = PlayerSessionManager.Instance.RefreshFromCloud();
            }
            else { ShowMenu(false); accounts.Begin(); }
            if (fadeIn) SceneFlow.FadeTo(0, 1.8f);
        }

        void Update()
        {
            if (!idle) return;
            float t = Time.unscaledTime;
            Vector3 sway = new Vector3(Mathf.Sin(t * .07f) * 4f, Mathf.Sin(t * .11f) * .8f, Mathf.Cos(t * .05f) * 2.5f);
            cam.transform.position = Vector3.Lerp(cam.transform.position, camBase + sway, 1 - Mathf.Exp(-.8f * Time.unscaledDeltaTime));
            var look = Quaternion.LookRotation(world.menuLookAt.position + new Vector3(Mathf.Sin(t * .09f) * 6, 0, 0) - cam.transform.position);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, look, 1 - Mathf.Exp(-1.2f * Time.unscaledDeltaTime));
            if (DemoInput.Pause) { if (settings.activeSelf) CloseOverlay(settings); else if (profile.gameObject.activeSelf) CloseOverlay(profile.gameObject); else if (credits.activeSelf) CloseOverlay(credits); else if (confirm.activeSelf) CloseOverlay(confirm); else if (levels.activeSelf) CloseOverlay(levels); }
        }

        // ---------------- UI ----------------
        void BuildUI()
        {
            canvas = UIKit.CreateCanvas(transform, "Main menu canvas", 100);
            var root = canvas.transform;
            var vignette = UIKit.Image(root, UIKit.VignetteSprite(), new Color(0, 0, 0, .85f), "Vignette"); UIKit.Stretch(vignette.rectTransform, root);
            var shade = UIKit.Image(root, UIKit.SoftSprite(), new Color(0, 0, 0, .45f), "Left shade");
            UIKit.PlacePivot(shade.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(-200, 0), new Vector2(1100, 1500));

            var menu = UIKit.Rect(root, "Menu");
            UIKit.Stretch(menu, root);
            menuGroup = menu.gameObject.AddComponent<CanvasGroup>();

            var eyebrow = UIKit.Text(menu, "A TALE OF THREE CRYSTALS", 20, UIKit.GoldDim, TextAlignmentOptions.TopLeft, UIKit.TitleFont);
            UIKit.PlacePivot(eyebrow.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(150, -170), new Vector2(800, 34));
            eyebrow.characterSpacing = 14;
            var title = UIKit.Text(menu, "The Lost\nKingdom", 112, UIKit.Parchment, TextAlignmentOptions.TopLeft, LoadDecorative());
            UIKit.PlacePivot(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(144, -210), new Vector2(1000, 260));
            title.lineSpacing = -22; title.characterSpacing = 3;
            title.enableVertexGradient = true; title.colorGradient = new VertexGradient(new Color(1f, .93f, .75f), new Color(1f, .93f, .75f), new Color(.82f, .64f, .36f), new Color(.82f, .64f, .36f));
            var rule = UIKit.Image(menu, UIKit.Divider(), new Color(.87f, .73f, .45f, .8f));
            UIKit.PlacePivot(rule.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(140, -478), new Vector2(420, 22));
            var tagline = UIKit.Text(menu, "Restore the light of a forgotten realm.", 28, UIKit.TextDim, TextAlignmentOptions.TopLeft);
            UIKit.PlacePivot(tagline.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(150, -512), new Vector2(900, 44));
            tagline.fontStyle = FontStyles.Italic;

            var buttons = UIKit.Rect(menu, "Buttons");
            UIKit.PlacePivot(buttons, new Vector2(0, 1), new Vector2(0, 1), new Vector2(150, -590), new Vector2(380, 470));
            UIKit.Column(buttons, 10, TextAnchor.UpperLeft);
            var size = new Vector2(360, 57);
            continueButton = UIKit.Button(buttons, "Continue", Continue, size, true);
            UIKit.Button(buttons, "New Game", NewGame, size);
            UIKit.Button(buttons, "Levels", OpenLevels, size);
            UIKit.Button(buttons, "Profile", () => OpenOverlay(profile.gameObject), size);
            UIKit.Button(buttons, "Settings", () => OpenOverlay(settings), size);
            UIKit.Button(buttons, "Credits", () => OpenOverlay(credits), size);
            if (Application.platform != RuntimePlatform.WebGLPlayer) UIKit.Button(buttons, "Exit", Quit, size); // A browser game cannot close its tab.

            var crystals = UIKit.Rect(menu, "Crystal progress");
            UIKit.PlacePivot(crystals, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-80, 64), new Vector2(330, 90));
            crystalIcons = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var icon = crystalIcons[i] = UIKit.Image(crystals, UIKit.CrystalSprite(), Color.white, "Crystal " + i);
                UIKit.PlacePivot(icon.rectTransform, new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(40 + i * 64, 6), new Vector2(34, 52));
            }
            var crystalsLabel = UIKit.Text(crystals, "CRYSTALS RESTORED", 15, UIKit.TextDim, TextAlignmentOptions.BottomLeft, UIKit.TitleFont);
            UIKit.PlacePivot(crystalsLabel.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(12, -30), new Vector2(330, 26));
            crystalsLabel.characterSpacing = 6;

            settings = SettingsView.Build(root, () => CloseOverlay(settings));
            credits = BuildCredits(root);
            profile = ProfileView.Build(root, () => CloseOverlay(profile.gameObject), Logout);
            confirm = BuildConfirm(root);
            levels = new GameObject("Levels placeholder"); levels.transform.SetParent(root, false); levels.SetActive(false);
            accounts = AccountScreens.Create(root, () => EnterIdle(false));
            canvas.gameObject.SetActive(true);
        }

        static TMP_FontAsset decorative;
        static TMP_FontAsset LoadDecorative()
        {
            if (decorative) return decorative;
            var font = Resources.Load<Font>("Fonts/CinzelDecorative-Bold");
            decorative = font ? TMP_FontAsset.CreateFontAsset(font, 120, 10, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024) : UIKit.TitleFont;
            return decorative ? decorative : UIKit.TitleFont;
        }

        GameObject BuildCredits(Transform root)
        {
            var panel = UIKit.Panel(root, "Credits");
            UIKit.Place(panel.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1080, 680));
            var title = UIKit.Text(panel.transform, "CREDITS", 44, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont);
            UIKit.PlacePivot(title.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -36), new Vector2(800, 60));
            title.characterSpacing = 10;
            var body = UIKit.Text(panel.transform,
                "<b>The Lost Kingdom</b>\nGame design, programming and level design by the project team.\n\n" +
                "<b>Third-party assets</b>\n" +
                "Adventurer character, ranger outfit, hair and animations: Quaternius - Universal Base Characters, Modular Character Outfits (Fantasy), Universal Animation Library. CC0 1.0.\n" +
                "Stone, rock, moss, ground and wood textures: Poly Haven. CC0 1.0.\n" +
                "Fonts: Cinzel and Cinzel Decorative (The Cinzel Project Authors), EB Garamond (The EB Garamond Project Authors). SIL Open Font License 1.1.\n\n" +
                "Music, ambience and sound effects are synthesized in-engine for this project.",
                24, UIKit.TextMain, TextAlignmentOptions.TopLeft);
            UIKit.PlacePivot(body.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -120), new Vector2(920, 420));
            body.lineSpacing = 6;
            var back = UIKit.Button(panel.transform, "Back", () => CloseOverlay(panel.gameObject), new Vector2(260, 58), true);
            UIKit.PlacePivot((RectTransform)back.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 36), new Vector2(260, 58));
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        GameObject BuildConfirm(Transform root)
        {
            var panel = UIKit.Panel(root, "Confirm new game");
            UIKit.Place(panel.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(820, 320));
            var text = UIKit.Text(panel.transform, "Begin a new journey?\n<size=24><color=#B8B39E>Your current progress will be replaced.</color></size>", 34, UIKit.TextMain, TextAlignmentOptions.Center);
            UIKit.PlacePivot(text.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -50), new Vector2(700, 120));
            var yes = UIKit.Button(panel.transform, "Begin", () => { CloseOverlay(panel.gameObject, false); BeginNewGame(); }, new Vector2(240, 58), true);
            UIKit.PlacePivot((RectTransform)yes.transform, new Vector2(.5f, 0), new Vector2(1, 0), new Vector2(-12, 40), new Vector2(240, 58));
            var no = UIKit.Button(panel.transform, "Cancel", () => CloseOverlay(panel.gameObject), new Vector2(240, 58));
            UIKit.PlacePivot((RectTransform)no.transform, new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(12, 40), new Vector2(240, 58));
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        /// <summary>Chapter select. Rebuilt each time it opens so the locks reflect the latest progress.</summary>
        public void OpenLevels()
        {
            if (levels) Destroy(levels);
            levels = BuildLevels(canvas.transform);
            OpenOverlay(levels);
        }

        GameObject BuildLevels(Transform root)
        {
            var panel = UIKit.Panel(root, "Levels");
            UIKit.Place(panel.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1320, 640));
            var title = UIKit.Text(panel.transform, "LEVELS", 44, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont);
            UIKit.PlacePivot(title.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -34), new Vector2(800, 60));
            title.characterSpacing = 10;
            for (int i = 0; i < 3; i++)
            {
                var level = Levels.All[i]; bool open = GameProgress.IsUnlocked(i); bool done = GameProgress.HasCrystal(i);
                var card = UIKit.Rect(panel.transform, "Level " + (i + 1));
                UIKit.Place(card, new Vector2(.5f, .5f), new Vector2((i - 1) * 410, -10), new Vector2(380, 400));
                var bg = UIKit.Image(card, null, new Color(0, 0, 0, open ? .35f : .55f), "Card"); UIKit.Stretch(bg.rectTransform, card);
                var icon = UIKit.Image(card, UIKit.CrystalSprite(), open ? level.Accent : new Color(1, 1, 1, .12f), "Crystal");
                UIKit.PlacePivot(icon.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -26), new Vector2(46, 70));
                var num = UIKit.Text(card, "LEVEL " + (i + 1), 22, open ? UIKit.GoldDim : UIKit.TextDim, TextAlignmentOptions.Center, UIKit.TitleFont);
                UIKit.PlacePivot(num.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -110), new Vector2(360, 34));
                num.characterSpacing = 8;
                var name = UIKit.Text(card, level.Title, 32, open ? UIKit.Parchment : UIKit.TextDim, TextAlignmentOptions.Center, UIKit.TitleFont);
                UIKit.PlacePivot(name.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -146), new Vector2(360, 46));
                string note = done ? "Crystal recovered" : open ? level.Tagline : "Locked: recover the " + Levels.All[i - 1].CrystalName + " first";
                var sub = UIKit.Text(card, note, 21, UIKit.TextDim, TextAlignmentOptions.Top);
                sub.fontStyle = FontStyles.Italic;
                UIKit.PlacePivot(sub.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -204), new Vector2(330, 100));
                int index = i;
                var play = UIKit.Button(card, open ? "Play" : "Locked", () => PlayLevel(index), new Vector2(240, 58), open);
                UIKit.PlacePivot((RectTransform)play.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 26), new Vector2(240, 58));
                play.interactable = open;
            }
            var back = UIKit.Button(panel.transform, "Back", () => CloseOverlay(panel.gameObject), new Vector2(260, 58));
            UIKit.PlacePivot((RectTransform)back.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 28), new Vector2(260, 58));
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        /// <summary>Starts a chapter from the Levels menu. The chapter is replayed from its beginning.</summary>
        public void PlayLevel(int index)
        {
            if (!GameProgress.IsUnlocked(index)) return;
            if (!GameProgress.HasSave) { bool[] keep = (bool[])GameProgress.Data.crystals.Clone(); GameProgress.NewGame(); for (int i = 0; i < index; i++) if (keep[i]) GameProgress.Data.crystals[i] = true; }
            var level = Levels.All[index];
            GameProgress.ResetLevelState(level.Scene);
            GameProgress.EnterLevel(index);
            CloseOverlay(levels, false);
            idle = false; ShowMenu(false);
            SceneFlow.Load(level.Scene, "Chapter " + level.Numeral + "  ·  " + level.Title, level.Tagline);
        }

        void RefreshCrystals() { for (int i = 0; i < 3; i++) crystalIcons[i].color = GameProgress.HasCrystal(i) ? Levels.All[i].Accent : new Color(1, 1, 1, .16f); }

        void RefreshContinue()
        {
            bool has = GameProgress.HasSave;
            continueButton.gameObject.SetActive(has);
            var sel = has ? continueButton.gameObject : continueButton.transform.parent.GetChild(1).gameObject;
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(sel);
        }

        void ShowMenu(bool show) { StartCoroutine(FadeGroup(menuGroup, show ? 1 : 0, .6f)); menuGroup.blocksRaycasts = show; menuGroup.interactable = show; }
        static IEnumerator FadeGroup(CanvasGroup g, float target, float seconds) { float s = g.alpha; for (float t = 0; t < 1; t += Time.unscaledDeltaTime / seconds) { g.alpha = Mathf.Lerp(s, target, t); yield return null; } g.alpha = target; }

        void OpenOverlay(GameObject panel) { menuGroup.alpha = .15f; menuGroup.interactable = false; panel.SetActive(true); }
        void CloseOverlay(GameObject panel, bool restore = true) { panel.SetActive(false); if (restore) { menuGroup.alpha = 1; menuGroup.interactable = true; RefreshContinue(); } }

        // ---------------- actions ----------------
        void Continue()
        {
            if (!GameProgress.HasSave) return;
            var level = Levels.All[Mathf.Clamp(GameProgress.Data.levelIndex, 0, 2)];
            idle = false; ShowMenu(false);
            SceneFlow.Load(level.Scene, "Chapter " + level.Numeral + "  ·  " + level.Title, level.Tagline);
        }

        void NewGame()
        {
            if (GameProgress.HasSave) { OpenOverlay(confirm); return; }
            BeginNewGame();
        }

        void BeginNewGame()
        {
            GameProgress.NewGame();
            idle = false; ShowMenu(false);
            StartCoroutine(story.PlayIntro(() =>
            {
                var first = Levels.All[0];
                SceneFlow.Load(first.Scene, "Chapter I  ·  " + first.Title, first.Tagline);
            }));
        }

        IEnumerator Ending()
        {
            idle = false;
            menuGroup.alpha = 0; menuGroup.blocksRaycasts = false;
            yield return story.PlayEnding(null);
            ShowVictory();
        }

        void ShowVictory()
        {
            GameProgress.MarkCompleted();
            if (!victory)
            {
                var panel = UIKit.Rect(canvas.transform, "Victory");
                UIKit.Stretch(panel, canvas.transform);
                var heading = UIKit.Text(panel, "THE KINGDOM IS RESTORED", 70, UIKit.Parchment, TextAlignmentOptions.Center, LoadDecorative());
                UIKit.Place(heading.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 150), new Vector2(1700, 100));
                var rule = UIKit.Image(panel, UIKit.Divider(), new Color(.87f, .73f, .45f, .9f));
                UIKit.Place(rule.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 84), new Vector2(520, 24));
                var sub = UIKit.Text(panel, "You recovered the Crystal of Verdant Light, the Crystal of Deep Echoes\nand the Crystal of Dawn. Thank you for playing.", 30, UIKit.TextMain, TextAlignmentOptions.Center);
                UIKit.Place(sub.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 10), new Vector2(1400, 100));
                sub.fontStyle = FontStyles.Italic;
                for (int i = 0; i < 3; i++)
                {
                    var icon = UIKit.Image(panel, UIKit.CrystalSprite(), Levels.All[i].Accent, "Crystal " + i);
                    UIKit.Place(icon.rectTransform, new Vector2(.5f, .5f), new Vector2((i - 1) * 90, -90), new Vector2(44, 66));
                }
                var menuButton = UIKit.Button(panel, "Return to Title", () => { victory.SetActive(false); EnterIdle(false); }, new Vector2(320, 60), true);
                UIKit.Place((RectTransform)menuButton.transform, new Vector2(.5f, .5f), new Vector2(-175, -200), new Vector2(320, 60));
                var quit = UIKit.Button(panel, "Exit Game", Quit, new Vector2(320, 60));
                UIKit.Place((RectTransform)quit.transform, new Vector2(.5f, .5f), new Vector2(175, -200), new Vector2(320, 60));
                quit.gameObject.SetActive(Application.platform != RuntimePlatform.WebGLPlayer);
                victory = panel.gameObject;
            }
            victory.SetActive(true);
            AudioDirector.Instance.Play(Sfx.PuzzleSolved, .8f);
        }

        void Quit()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
