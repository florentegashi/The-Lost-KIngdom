using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LostKingdom
{
    /// <summary>
    /// In-level interface built at runtime: a minimal HUD (objective, crystals, vitality, map button, prompt),
    /// notifications and banners, clue cards, the pause menu with settings, the death overlay, the crystal
    /// collected moment and the parchment map. Pure presentation: game logic lives in <see cref="GameManager"/>.
    /// </summary>
    public sealed class GameUI : MonoBehaviour
    {
        GameManager game;
        CanvasGroup gameOver, hud, pause, death, crystalCard, clueCard, banner, objectiveGroup, promptGroup;
        TMP_Text livesText, deathSub, objectiveText, promptText, bannerTitle, bannerSub, crystalTitle, crystalSub, clueVerse, clueHeading;
        Image clueGlyph; RectTransform clueNotches, toastColumn;
        Image[] crystalIcons, healthIcons;
        GameObject pauseButtons, settingsPanel;
        ParchmentMap map;
        Coroutine bannerRoutine, clueRoutine, objectiveRoutine;
        readonly Queue<string> pendingToasts = new Queue<string>();

        public static GameUI Create(GameManager game)
        {
            var canvas = UIKit.CreateCanvas(null, "Game interface", 100);
            var ui = canvas.gameObject.AddComponent<GameUI>();
            ui.game = game;
            ui.Build(canvas.transform);
            return ui;
        }

        static CanvasGroup Group(Transform parent, string name, bool visible = true)
        {
            var rt = UIKit.Stretch(UIKit.Rect(parent, name), parent);
            var g = rt.gameObject.AddComponent<CanvasGroup>();
            g.alpha = visible ? 1 : 0; g.blocksRaycasts = g.interactable = visible;
            return g;
        }

        void Build(Transform root)
        {
            var vignette = UIKit.Image(root, UIKit.VignetteSprite(), new Color(0, 0, 0, .35f), "Vignette");
            UIKit.Stretch(vignette.rectTransform, root);

            hud = Group(root, "HUD");
            BuildObjective(hud.transform);
            BuildCrystals(hud.transform);
            BuildHealth(hud.transform);
            BuildMapButton(hud.transform);
            BuildPrompt(hud.transform);

            toastColumn = UIKit.Rect(root, "Notifications");
            UIKit.PlacePivot(toastColumn, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -150), new Vector2(760, 300));
            var col = UIKit.Column(toastColumn, 10, TextAnchor.UpperCenter); col.childForceExpandHeight = false;

            BuildBanner(root);
            BuildClue(root);
            BuildCrystalCard(root);
            BuildDeath(root);
            BuildGameOver(root);
            map = ParchmentMap.Create(root, game);
            BuildPause(root);
        }

        // ---------------- HUD pieces ----------------
        void BuildObjective(Transform parent)
        {
            objectiveGroup = Group(parent, "Objective");
            var rt = (RectTransform)objectiveGroup.transform;
            UIKit.PlacePivot(rt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(54, -46), new Vector2(560, 120));
            var icon = UIKit.Image(rt, UIKit.DiamondSprite(), UIKit.Gold, "Mark");
            UIKit.PlacePivot(icon.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -4), new Vector2(18, 18));
            var eyebrow = UIKit.Text(rt, "PATH", 15, UIKit.GoldDim, TextAlignmentOptions.TopLeft, UIKit.TitleFont);
            eyebrow.characterSpacing = 8;
            UIKit.PlacePivot(eyebrow.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, 0), new Vector2(400, 22));
            objectiveText = UIKit.Text(rt, "", 25, UIKit.TextMain, TextAlignmentOptions.TopLeft);
            UIKit.PlacePivot(objectiveText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -26), new Vector2(520, 90));
            AddShadow(objectiveText);
        }

        void BuildCrystals(Transform parent)
        {
            var rt = UIKit.Rect(parent, "Crystals");
            UIKit.PlacePivot(rt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-54, -40), new Vector2(240, 80));
            crystalIcons = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var glow = UIKit.Image(rt, UIKit.GlowSprite(), new Color(1, 1, 1, 0), "Glow " + i);
                UIKit.PlacePivot(glow.rectTransform, new Vector2(1, 1), new Vector2(.5f, .5f), new Vector2(-30 - (2 - i) * 64, -34), new Vector2(90, 90));
                var img = UIKit.Image(rt, UIKit.CrystalSprite(), Color.white, "Crystal " + i);
                UIKit.PlacePivot(img.rectTransform, new Vector2(1, 1), new Vector2(.5f, .5f), new Vector2(-30 - (2 - i) * 64, -34), new Vector2(34, 56));
                crystalIcons[i] = img;
            }
        }

        void BuildHealth(Transform parent)
        {
            var rt = UIKit.Rect(parent, "Vitality");
            UIKit.PlacePivot(rt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(54, 46), new Vector2(240, 40));
            healthIcons = new Image[5];
            for (int i = 0; i < healthIcons.Length; i++)
            {
                var img = UIKit.Image(rt, UIKit.DiamondSprite(), UIKit.Gold, "Vitality " + i);
                UIKit.PlacePivot(img.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(i * 38, 0), new Vector2(26, 26));
                healthIcons[i] = img;
            }
            livesText = UIKit.Text(rt, "", 20, UIKit.TextDim, TextAlignmentOptions.Left, UIKit.TitleFont);
            UIKit.PlacePivot(livesText.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(130, 0), new Vector2(200, 30));
            livesText.characterSpacing = 4;
        }

        void BuildMapButton(Transform parent)
        {
            var b = UIKit.Button(parent, "Map   [M]", () => game.SetMap(true), new Vector2(190, 52));
            UIKit.PlacePivot((RectTransform)b.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-54, 42), new Vector2(190, 52));
        }

        void BuildPrompt(Transform parent)
        {
            promptGroup = Group(parent, "Prompt", false);
            var pill = UIKit.Image(promptGroup.transform, UIKit.PillSprite(), new Color(.03f, .035f, .035f, .72f), "Pill");
            UIKit.PlacePivot(pill.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(520, 54));
            var key = UIKit.Image(pill.transform, UIKit.ButtonSprite(), new Color(.16f, .13f, .08f, .95f), "Key");
            UIKit.PlacePivot(key.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(12, 0), new Vector2(40, 38));
            var k = UIKit.Text(key.transform, "E", 22, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont);
            UIKit.Stretch(k.rectTransform, key.transform);
            promptText = UIKit.Text(pill.transform, "", 24, UIKit.TextMain, TextAlignmentOptions.MidlineLeft);
            UIKit.PlacePivot(promptText.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(66, 0), new Vector2(440, 50));
            promptText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        void BuildBanner(Transform root)
        {
            banner = Group(root, "Banner", false); banner.blocksRaycasts = false;
            var rt = (RectTransform)banner.transform;
            var glow = UIKit.Image(rt, UIKit.SoftSprite(), new Color(0, 0, 0, .45f), "Shade");
            UIKit.Place(glow.rectTransform, new Vector2(.5f, .72f), Vector2.zero, new Vector2(1100, 190));
            bannerTitle = UIKit.Text(rt, "", 58, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont);
            bannerTitle.characterSpacing = 12;
            UIKit.Place(bannerTitle.rectTransform, new Vector2(.5f, .72f), new Vector2(0, 22), new Vector2(1400, 80));
            var rule = UIKit.Image(rt, UIKit.Divider(), new Color(.87f, .73f, .45f, .8f), "Rule");
            UIKit.Place(rule.rectTransform, new Vector2(.5f, .72f), new Vector2(0, -24), new Vector2(420, 20));
            bannerSub = UIKit.Text(rt, "", 26, UIKit.TextMain, TextAlignmentOptions.Center);
            bannerSub.fontStyle = FontStyles.Italic;
            UIKit.Place(bannerSub.rectTransform, new Vector2(.5f, .72f), new Vector2(0, -60), new Vector2(1200, 40));
            AddShadow(bannerTitle); AddShadow(bannerSub);
        }

        void BuildClue(Transform root)
        {
            clueCard = Group(root, "Clue", false); clueCard.blocksRaycasts = false;
            var panel = UIKit.Image(clueCard.transform, ParchmentMap.ParchmentSprite(), Color.white, "Parchment");
            UIKit.PlacePivot(panel.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-60, 40), new Vector2(380, 460));
            clueHeading = UIKit.Text(panel.transform, "", 22, ParchmentMap.Ink, TextAlignmentOptions.Center, UIKit.TitleFont);
            clueHeading.characterSpacing = 6;
            UIKit.PlacePivot(clueHeading.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -34), new Vector2(320, 34));
            clueGlyph = UIKit.Image(panel.transform, null, ParchmentMap.Ink, "Glyph");
            UIKit.Place(clueGlyph.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 50), new Vector2(170, 170));
            clueNotches = UIKit.Rect(panel.transform, "Notches");
            UIKit.Place(clueNotches, new Vector2(.5f, .5f), new Vector2(0, -60), new Vector2(300, 30));
            clueVerse = UIKit.Text(panel.transform, "", 21, ParchmentMap.Ink, TextAlignmentOptions.Center);
            clueVerse.fontStyle = FontStyles.Italic;
            UIKit.PlacePivot(clueVerse.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 34), new Vector2(310, 110));
        }

        void BuildCrystalCard(Transform root)
        {
            crystalCard = Group(root, "Crystal restored", false); crystalCard.blocksRaycasts = false;
            var rt = (RectTransform)crystalCard.transform;
            var shade = UIKit.Image(rt, UIKit.VignetteSprite(), new Color(0, 0, 0, .7f), "Shade");
            UIKit.Stretch(shade.rectTransform, rt);
            var glow = UIKit.Image(rt, UIKit.GlowSprite(), new Color(.6f, 1f, .85f, .55f), "Glow");
            UIKit.Place(glow.rectTransform, new Vector2(.5f, .58f), Vector2.zero, new Vector2(420, 420));
            var icon = UIKit.Image(rt, UIKit.CrystalSprite(), Color.white, "Crystal");
            UIKit.Place(icon.rectTransform, new Vector2(.5f, .58f), Vector2.zero, new Vector2(110, 180));
            crystalTitle = UIKit.Text(rt, "", 54, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont);
            crystalTitle.characterSpacing = 8;
            UIKit.Place(crystalTitle.rectTransform, new Vector2(.5f, .38f), Vector2.zero, new Vector2(1400, 80));
            crystalSub = UIKit.Text(rt, "", 28, UIKit.TextMain, TextAlignmentOptions.Center);
            crystalSub.fontStyle = FontStyles.Italic;
            UIKit.Place(crystalSub.rectTransform, new Vector2(.5f, .38f), new Vector2(0, -62), new Vector2(1200, 44));
        }

        void BuildDeath(Transform root)
        {
            death = Group(root, "Fallen", false); death.blocksRaycasts = false;
            var rt = (RectTransform)death.transform;
            var shade = UIKit.Image(rt, UIKit.VignetteSprite(), new Color(.25f, 0, .02f, .9f), "Shade");
            UIKit.Stretch(shade.rectTransform, rt);
            var t = UIKit.Text(rt, "YOU HAVE FALLEN", 60, new Color(.92f, .78f, .7f), TextAlignmentOptions.Center, UIKit.TitleFont);
            t.characterSpacing = 14;
            UIKit.Place(t.rectTransform, new Vector2(.5f, .55f), Vector2.zero, new Vector2(1400, 90));
            var s = deathSub = UIKit.Text(rt, "The light carries you back to your last resting place", 26, UIKit.TextDim, TextAlignmentOptions.Center);
            s.fontStyle = FontStyles.Italic;
            UIKit.Place(s.rectTransform, new Vector2(.5f, .55f), new Vector2(0, -70), new Vector2(1200, 40));
        }

        void BuildGameOver(Transform root)
        {
            gameOver = Group(root, "Game over", false);
            var rt = (RectTransform)gameOver.transform;
            var shade = UIKit.Image(rt, null, new Color(.04f, 0, .01f, .9f), "Shade"); UIKit.Stretch(shade.rectTransform, rt); shade.raycastTarget = true;
            var t = UIKit.Text(rt, "GAME OVER", 76, new Color(.9f, .55f, .45f), TextAlignmentOptions.Center, UIKit.TitleFont);
            t.characterSpacing = 18;
            UIKit.Place(t.rectTransform, new Vector2(.5f, .6f), Vector2.zero, new Vector2(1400, 110));
            var sub = UIKit.Text(rt, "The curse has claimed your last light.", 28, UIKit.TextDim, TextAlignmentOptions.Center);
            sub.fontStyle = FontStyles.Italic;
            UIKit.Place(sub.rectTransform, new Vector2(.5f, .6f), new Vector2(0, -80), new Vector2(1200, 44));
            var again = UIKit.Button(rt, "Try again", () => game.RestartLevel(), new Vector2(300, 62), true);
            UIKit.Place((RectTransform)again.transform, new Vector2(.5f, .4f), new Vector2(-165, 0), new Vector2(300, 62));
            var menu = UIKit.Button(rt, "Main menu", () => game.ReturnToMenu(), new Vector2(300, 62));
            UIKit.Place((RectTransform)menu.transform, new Vector2(.5f, .4f), new Vector2(165, 0), new Vector2(300, 62));
        }

        void BuildPause(Transform root)
        {
            pause = Group(root, "Pause", false);
            var shade = UIKit.Image(pause.transform, null, new Color(.01f, .015f, .015f, .72f), "Shade");
            UIKit.Stretch(shade.rectTransform, pause.transform); shade.raycastTarget = true;
            pauseButtons = UIKit.Rect(pause.transform, "Menu").gameObject;
            var rt = (RectTransform)pauseButtons.transform;
            UIKit.Place(rt, new Vector2(.5f, .5f), Vector2.zero, new Vector2(520, 640));
            var title = UIKit.Text(rt, "PAUSED", 56, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont);
            title.characterSpacing = 16;
            UIKit.PlacePivot(title.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(520, 80));
            var level = UIKit.Text(rt, game.Level != null ? game.Level.Numeral + "  ·  " + game.Level.Title : "", 24, UIKit.TextDim, TextAlignmentOptions.Center);
            level.fontStyle = FontStyles.Italic;
            UIKit.PlacePivot(level.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -84), new Vector2(520, 34));
            var list = UIKit.Rect(rt, "Buttons");
            UIKit.PlacePivot(list, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -150), new Vector2(420, 480));
            UIKit.Column(list, 16);
            UIKit.Button(list, "Resume", () => game.SetPaused(false), new Vector2(420, 64), true);
            UIKit.Button(list, "Map", () => game.SetMap(true), new Vector2(420, 64));
            UIKit.Button(list, "Settings", () => { pauseButtons.SetActive(false); settingsPanel.SetActive(true); }, new Vector2(420, 64));
            UIKit.Button(list, "Restart chapter", () => game.RestartLevel(), new Vector2(420, 64));
            UIKit.Button(list, "Main menu", () => game.ReturnToMenu(), new Vector2(420, 64));
            settingsPanel = SettingsView.Build(pause.transform, () => { GameSettings.Save(); settingsPanel.SetActive(false); pauseButtons.SetActive(true); });
            settingsPanel.SetActive(false);
        }

        static void AddShadow(TMP_Text t)
        {
            var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .8f); s.effectDistance = new Vector2(2, -2);
        }

        // ---------------- API ----------------
        public void ShowHUD(bool visible) { StartCoroutine(Fade(hud, visible ? 1 : 0, .4f)); }

        public void ShowPause(bool visible)
        {
            if (visible) { pauseButtons.SetActive(true); settingsPanel.SetActive(false); }
            SetGroup(pause, visible);
            if (visible) { var first = pauseButtons.GetComponentInChildren<Button>(); if (first) first.Select(); }
        }

        public void ShowMap(bool visible) => map.Show(visible);
        public void ShowDeath(bool visible) => StartCoroutine(Fade(death, visible ? 1 : 0, visible ? .6f : .3f));

        public void SetObjective(string text, bool announce)
        {
            if (objectiveRoutine != null) StopCoroutine(objectiveRoutine);
            objectiveRoutine = StartCoroutine(ObjectiveChange(text, announce));
        }

        IEnumerator ObjectiveChange(string text, bool announce)
        {
            if (announce && objectiveText.text.Length > 0) yield return Fade(objectiveGroup, 0, .35f);
            objectiveText.text = text;
            if (announce) AudioDirector.Instance.PlayUI(Sfx.Notify);
            yield return Fade(objectiveGroup, 1, .5f);
            if (!announce) yield break;
            for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime) { objectiveText.color = Color.Lerp(UIKit.Gold, UIKit.TextMain, t / 1.6f); yield return null; }
            objectiveText.color = UIKit.TextMain;
        }

        string lastPrompt = "";
        public void SetPrompt(string text)
        {
            text ??= "";
            if (text == lastPrompt) return;
            lastPrompt = text;
            if (text.Length > 0) promptText.text = text;
            StartCoroutine(Fade(promptGroup, text.Length > 0 ? 1 : 0, .15f));
        }

        public void SetLives(int lives) { livesText.text = "LIVES  " + Mathf.Max(0, lives); }

        public void ShowDeathMessage(int livesLeft) => deathSub.text = livesLeft == 1 ? "One life left. The light carries you back to your last resting place" : livesLeft + " lives left. The light carries you back to your last resting place";

        public void ShowGameOver(bool visible)
        {
            SetGroup(gameOver, visible);
            if (visible) { var first = gameOver.GetComponentInChildren<Button>(); if (first) first.Select(); }
        }

        public void SetHealth(int health, int max)
        {
            for (int i = 0; i < healthIcons.Length; i++)
            {
                healthIcons[i].gameObject.SetActive(i < max);
                healthIcons[i].color = i < health ? UIKit.Gold : new Color(.3f, .25f, .2f, .55f);
            }
        }

        public void RefreshCrystals()
        {
            for (int i = 0; i < crystalIcons.Length; i++)
            {
                bool have = GameProgress.HasCrystal(i);
                Color accent = Levels.All[i].Accent;
                crystalIcons[i].color = have ? accent : new Color(.35f, .35f, .35f, .45f);
                var glow = crystalIcons[i].transform.parent.Find("Glow " + i).GetComponent<Image>();
                glow.color = have ? new Color(accent.r, accent.g, accent.b, .55f) : new Color(1, 1, 1, 0);
            }
        }

        public void Notify(string text)
        {
            var pill = UIKit.Image(toastColumn, UIKit.PillSprite(), new Color(.03f, .035f, .035f, .78f), "Toast");
            pill.rectTransform.sizeDelta = new Vector2(Mathf.Min(760, 80 + text.Length * 13), 50);
            var le = pill.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 50; le.preferredWidth = pill.rectTransform.sizeDelta.x;
            var t = UIKit.Text(pill.transform, text, 23, UIKit.TextMain, TextAlignmentOptions.Center);
            UIKit.Stretch(t.rectTransform, pill.transform);
            var g = pill.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0;
            StartCoroutine(Toast(g));
        }

        IEnumerator Toast(CanvasGroup g)
        {
            yield return Fade(g, 1, .3f);
            yield return Wait(3.4f);
            yield return Fade(g, 0, .6f);
            Destroy(g.gameObject);
        }

        public void ShowBanner(string title, string subtitle, float hold = 3.2f)
        {
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = StartCoroutine(Banner(title, subtitle, hold));
        }

        public void ShowRegion(string name) => ShowBanner(name, "Discovered · marked on your map", 2.6f);

        IEnumerator Banner(string title, string subtitle, float hold)
        {
            if (banner.alpha > 0) yield return Fade(banner, 0, .25f);
            bannerTitle.text = title.ToUpperInvariant(); bannerSub.text = subtitle;
            yield return Fade(banner, 1, .8f);
            yield return Wait(hold);
            yield return Fade(banner, 0, 1f);
        }

        public void ShowClue(Glyph glyph, int order, string verse, bool first)
        {
            if (clueRoutine != null) StopCoroutine(clueRoutine);
            clueRoutine = StartCoroutine(Clue(glyph, order, verse, first));
        }

        IEnumerator Clue(Glyph glyph, int order, string verse, bool first)
        {
            clueHeading.text = Glyphs.Name(glyph).ToUpperInvariant();
            clueGlyph.sprite = Glyphs.Sprite(glyph);
            foreach (Transform c in clueNotches) Destroy(c.gameObject);
            for (int i = 0; i < order; i++)
            {
                var n = UIKit.Image(clueNotches, UIKit.DiamondSprite(), ParchmentMap.Ink, "Notch");
                UIKit.Place(n.rectTransform, new Vector2(.5f, .5f), new Vector2((i - (order - 1) * .5f) * 30, 0), new Vector2(18, 18));
            }
            clueVerse.text = verse;
            if (first) AudioDirector.Instance.PlayUI(Sfx.Discover);
            yield return Fade(clueCard, 1, .4f);
            if (first) Notify("Carving copied to your map");
            yield return Wait(7f);
            yield return Fade(clueCard, 0, .8f);
        }

        public void ShowCrystalCollected(LevelInfo level)
        {
            int count = GameProgress.CrystalCount;
            crystalTitle.text = (level != null ? level.CrystalName : "Crystal").ToUpperInvariant();
            crystalSub.text = count >= 3 ? "All three crystals are restored. Return them to the kingdom." : (count == 1 ? "One" : "Two") + " of three crystals restored";
            var icon = crystalCard.transform.Find("Crystal").GetComponent<Image>();
            if (level != null) icon.color = level.Accent;
            StartCoroutine(CrystalCard());
        }

        IEnumerator CrystalCard()
        {
            yield return Fade(crystalCard, 1, 1f);
            yield return Wait(3.2f);
            yield return Fade(crystalCard, 0, 1.2f);
        }

        // ---------------- helpers ----------------
        static IEnumerator Wait(float seconds) { for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) yield return null; }

        static void SetGroup(CanvasGroup g, bool on) { g.alpha = on ? 1 : 0; g.blocksRaycasts = g.interactable = on; }

        static IEnumerator Fade(CanvasGroup g, float target, float seconds)
        {
            if (!g) yield break;
            float start = g.alpha;
            g.blocksRaycasts = g.interactable = target > .5f && g.name != "Banner" && g.name != "Clue" && g.name != "Fallen" && g.name != "Crystal restored";
            for (float t = 0; t < 1 && g; t += Time.unscaledDeltaTime / Mathf.Max(.01f, seconds)) { g.alpha = Mathf.Lerp(start, target, t); yield return null; }
            if (g) g.alpha = target;
        }
    }
}
