using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Events;
namespace LostKingdom
{
    public class UIManager : MonoBehaviour
    {
        public GameObject menu, hud, pause, complete, settings;
        public TMP_Text fragmentText, crystalText, objectiveText, promptText, notificationText;
        public TMP_Text poisonText;
        TMP_Text deathHeading;
        float notificationUntil;
        GameObject deathPanel;
        GameObject tutorialPanel;
        TMP_Text tutorialTitle, tutorialCaption;
        readonly System.Collections.Generic.List<GameObject> tutorialIllustrations = new System.Collections.Generic.List<GameObject>();
        int tutorialStep;
        MinimapController minimap;
        RenderTexture minimapTexture;
        MainMenuManager menuFlow;
        GameObject levelSelect;
        void Start()
        {
            AudioListener.volume = PlayerPrefs.GetFloat("Volume", .65f);
            menuFlow = GetComponent<MainMenuManager>();
            if (!GetComponent<PauseMenu>()) gameObject.AddComponent<PauseMenu>();
            BuildLevelSelect(); BuildMinimap(); BuildFeedback(); BuildPauseControl(); LayoutHud();
            Invoke(nameof(PopulateMinimap), .5f);
        }
        void Update()
        {
            if (notificationText && Time.time > notificationUntil) notificationText.text = "";
            UpdateTutorial();
        }
        public void ShowMenu() { menu.SetActive(true); if (levelSelect) levelSelect.SetActive(false); hud.SetActive(false); pause.SetActive(false); complete.SetActive(false); settings.SetActive(false); }
        public void ShowHUD()
        {
            menu.SetActive(false); hud.SetActive(true); settings.SetActive(false); UpdateCounters(0, 0);
            SetObjective("Recover five light fragments. Climb the ravine ledges and avoid the glowing mushrooms.");
            BuildTutorial(); tutorialStep = 0; PresentTutorial();
        }
        public void ShowPause(bool show) { pause.SetActive(show); }
        public void OpenSettings() { menu.SetActive(false); settings.SetActive(true); }
        public void CloseSettings() { PlayerPrefs.Save(); settings.SetActive(false); menu.SetActive(true); }
        public void ShowComplete()
        {
            hud.SetActive(false); complete.SetActive(true);
            foreach (var text in complete.GetComponentsInChildren<TMP_Text>(true))
                if (text.text.Contains("available in a future version")) text.text = "Your progress is saved. Ancient Cave is unlocked, but its scene is not included in this project yet.";
            if (menuFlow) CreateMenuButton(complete.transform, "Continue to Ancient Cave", new Vector2(0, -295), menuFlow.LoadLevel2);
        }
        public void ShowDeath()
            => ShowDeath(false);
        public void ShowDeath(bool poisoned)
        {
            hud.SetActive(false); menu.SetActive(false); pause.SetActive(false); complete.SetActive(false); settings.SetActive(false);
            if (!deathPanel)
            {
                deathPanel = new GameObject("Game Over", typeof(RectTransform), typeof(Image)); deathPanel.transform.SetParent(transform, false);
                var rect = deathPanel.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
                deathPanel.GetComponent<Image>().color = new Color(.015f, .025f, .035f, .93f);
                deathHeading = MakeText("YOU DIED / GAME OVER", 48, new Vector2(0, 65)); deathHeading.transform.SetParent(deathPanel.transform, false);
                var buttonObject = new GameObject("Restart Level", typeof(RectTransform), typeof(Image), typeof(Button)); buttonObject.transform.SetParent(deathPanel.transform, false);
                var buttonRect = buttonObject.GetComponent<RectTransform>(); buttonRect.sizeDelta = new Vector2(320, 62); buttonRect.anchoredPosition = new Vector2(0, -35);
                buttonObject.GetComponent<Image>().color = new Color(.14f, .34f, .37f);
                buttonObject.GetComponent<Button>().onClick.AddListener(GameManager.Instance.Restart);
                var label = MakeText("Restart Level", 25, Vector2.zero); label.transform.SetParent(buttonObject.transform, false);
            }
            if (!deathHeading) deathHeading = deathPanel.GetComponentInChildren<TMP_Text>();
            deathHeading.text = poisoned ? "POISONED!\nYOU DIED / GAME OVER" : "YOU DIED / GAME OVER";
            deathPanel.SetActive(true);
        }
        public void SetupPoisonCounter()
        {
            var panel = hud.transform.Find("Journey");
            if (!poisonText)
            {
                var existing = panel ? panel.Find("Poison counter") : null;
                if (existing) poisonText = existing.GetComponent<TMP_Text>();
            }
            if (!poisonText)
            {
                var obj = new GameObject("Poison counter", typeof(RectTransform), typeof(TextMeshProUGUI));
                obj.transform.SetParent(panel ? panel : hud.transform, false);
                poisonText = obj.GetComponent<TMP_Text>();
            }
            poisonText.font = fragmentText.font;
            poisonText.color = SceneManager.GetActiveScene().name == "MysticForest"
                ? new Color(1f, .42f, .68f) : new Color(.83f, .58f, 1f);
            poisonText.fontStyle = FontStyles.Bold; poisonText.raycastTarget = false;

            if (panel && panel.TryGetComponent<RectTransform>(out var panelRect))
            {
                panelRect.sizeDelta = new Vector2(panelRect.sizeDelta.x, 152f);
                LayoutJourneyLabel(panel.Find("MYSTIC FOREST  /  I")?.GetComponent<TMP_Text>(), 10f, 26f, 15f);
                LayoutJourneyLabel(fragmentText, 43f, 27f, 18f);
                LayoutJourneyLabel(crystalText, 77f, 27f, 17f);
                LayoutJourneyLabel(poisonText, 111f, 28f, 16f);
            }
        }

        static void LayoutJourneyLabel(TMP_Text label, float top, float height, float size)
        {
            if (!label) return;
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(.5f, 1f);
            rect.offsetMin = new Vector2(16f, -top - height);
            rect.offsetMax = new Vector2(-16f, -top);
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
        }
        public void SetPoison(int count, int maximum)
        {
            if (!poisonText) SetupPoisonCounter();
            if (poisonText)
            {
                string label = SceneManager.GetActiveScene().name == "MysticForest" ? "POISON MUSHROOMS: " : "CORRUPTION: ";
                poisonText.text = label + count + " / " + maximum;
            }
        }
        TMP_Text MakeText(string value, int size, Vector2 position)
        {
            var obj = new GameObject(value, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = obj.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.sizeDelta = new Vector2(700, 90); rect.anchoredPosition = position;
            var label = obj.GetComponent<TMP_Text>(); label.font = objectiveText ? objectiveText.font : null; label.text = value; label.fontSize = size; label.color = new Color(.91f, .88f, .72f); label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; return label;
        }
        public void UpdateCounters(int fragments, int crystals) { fragmentText.text = "Light Fragments: " + fragments + "/5"; crystalText.text = "Crystal of Light: " + crystals + "/1"; }
        public void SetObjective(string value) { objectiveText.text = value; }
        public void SetPrompt(string value) { promptText.text = value; }
        public void Notify(string value, float seconds = 5) { notificationText.text = value; notificationUntil = Time.time + seconds; }

        void BuildMinimap()
        {
            if (!hud || hud.transform.Find("Mystic Forest minimap")) return;
            var frame = new GameObject("Mystic Forest minimap", typeof(RectTransform), typeof(Image), typeof(Outline)); frame.transform.SetParent(hud.transform, false);
            var rect = frame.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(1, 1); rect.sizeDelta = new Vector2(204, 204); rect.anchoredPosition = new Vector2(-22, -22);
            var frameImage = frame.GetComponent<Image>(); frameImage.color = new Color(.025f, .07f, .075f, .92f); frameImage.raycastTarget = false;
            frame.GetComponent<Outline>().effectColor = new Color(.43f, .72f, .58f, .9f);
            var map = new GameObject("Map texture", typeof(RectTransform), typeof(RawImage)); map.transform.SetParent(frame.transform, false);
            var mapRect = map.GetComponent<RectTransform>(); mapRect.anchorMin = Vector2.zero; mapRect.anchorMax = Vector2.one; mapRect.offsetMin = mapRect.offsetMax = new Vector2(7, 7);
            var image = map.GetComponent<RawImage>(); image.color = Color.white; image.raycastTarget = false;
            minimapTexture = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32) { name = "Mystic Forest minimap RT", filterMode = FilterMode.Bilinear };
            var cameraObject = new GameObject("Minimap Camera"); cameraObject.transform.SetParent(transform, false);
            var mapCamera = cameraObject.AddComponent<Camera>(); mapCamera.orthographic = true; mapCamera.orthographicSize = 23; mapCamera.targetTexture = minimapTexture;
            mapCamera.clearFlags = CameraClearFlags.SolidColor; mapCamera.backgroundColor = new Color(.045f, .09f, .085f); mapCamera.cullingMask = ~(1 << 2) & ~(1 << 5); mapCamera.nearClipPlane = .1f; mapCamera.farClipPlane = 100;
            image.texture = minimapTexture;
            var overlay = new GameObject("Map icons", typeof(RectTransform)); overlay.transform.SetParent(frame.transform, false);
            var overlayRect = overlay.GetComponent<RectTransform>(); overlayRect.anchorMin = Vector2.zero; overlayRect.anchorMax = Vector2.one; overlayRect.offsetMin = overlayRect.offsetMax = new Vector2(7, 7);
            var arrowObject = new GameObject("Player arrow", typeof(RectTransform), typeof(TextMeshProUGUI)); arrowObject.transform.SetParent(overlay.transform, false);
            var arrow = arrowObject.GetComponent<RectTransform>(); arrow.anchorMin = arrow.anchorMax = new Vector2(.5f, .5f); arrow.pivot = new Vector2(.5f, .5f); arrow.sizeDelta = new Vector2(22, 22);
            var arrowLabel = arrowObject.GetComponent<TextMeshProUGUI>(); arrowLabel.text = "▲"; arrowLabel.font = objectiveText ? objectiveText.font : null; arrowLabel.fontSize = 18; arrowLabel.alignment = TextAlignmentOptions.Center; arrowLabel.color = new Color(.75f, 1, .8f); arrowLabel.raycastTarget = false;
            minimap = frame.AddComponent<MinimapController>(); minimap.mapCamera = mapCamera; minimap.playerArrow = arrow; minimap.markerArea = overlayRect;
            var player = FindAnyObjectByType<PlayerMovement>(); if (player) minimap.target = player.transform; else { var modern = FindAnyObjectByType<RealisticPlayerController>(); if (modern) minimap.target = modern.transform; else { var mixamo = FindAnyObjectByType<MixamoPlayerController>(); if (mixamo) minimap.target = mixamo.transform; } }
            var labelObject = new GameObject("Map label", typeof(RectTransform), typeof(TextMeshProUGUI)); labelObject.transform.SetParent(frame.transform, false);
            var labelRect = labelObject.GetComponent<RectTransform>(); labelRect.anchorMin = labelRect.anchorMax = new Vector2(1, 0); labelRect.pivot = new Vector2(1, 0); labelRect.anchoredPosition = new Vector2(-8, -8); labelRect.sizeDelta = new Vector2(140, 18);
            var mapLabel = labelObject.GetComponent<TMP_Text>(); mapLabel.text = "MYSTIC FOREST"; mapLabel.font = objectiveText ? objectiveText.font : null; mapLabel.fontSize = 10; mapLabel.characterSpacing = 2; mapLabel.alignment = TextAlignmentOptions.Right; mapLabel.color = new Color(.8f, .88f, .72f); mapLabel.raycastTarget = false;
        }
        RectTransform MapIcon(Transform parent, string name, Color color, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.pivot = new Vector2(.5f, .5f); rect.sizeDelta = size;
            var img = go.GetComponent<Image>(); img.color = color; img.raycastTarget = false; return rect;
        }
        void PopulateMinimap()
        {
            if (!minimap) return;
            var crystal = GameObject.Find("Crystal of Light"); var gate = GameObject.Find("Ancient magical gate");
            if (crystal) minimap.markers.Add(new MinimapWorldMarker { target = crystal.transform, icon = MapIcon(minimap.markerArea, "Crystal marker", new Color(.2f, .9f, 1), new Vector2(10, 10)) });
            var portal = GameObject.Find("Level 2 Portal");
            if (portal) minimap.markers.Add(new MinimapWorldMarker { target = portal.transform, icon = MapIcon(minimap.markerArea, "Exit marker", new Color(.75f, .55f, 1), new Vector2(9, 9)) });
            var modern = FindAnyObjectByType<RealisticPlayerController>(); if (modern) minimap.target = modern.transform;
            else { var mixamo = FindAnyObjectByType<MixamoPlayerController>(); if (mixamo) minimap.target = mixamo.transform; }
        }
        void BuildFeedback()
        {
            var feedback = FindAnyObjectByType<FeedbackManager>();
            if (!feedback)
            {
                var go = new GameObject("Feedback Manager"); feedback = go.AddComponent<FeedbackManager>();
                feedback.audioSource = go.AddComponent<AudioSource>(); feedback.audioSource.playOnAwake = false;
            }
            if (GameManager.Instance && GameManager.Instance.collectionAudio && GameManager.Instance.collectionAudio.clip)
            {
                feedback.audioSource = GameManager.Instance.collectionAudio;
                feedback.checkpointClip = GameManager.Instance.collectionAudio.clip;
                feedback.crystalClip = GameManager.Instance.collectionAudio.clip;
                feedback.portalClip = GameManager.Instance.collectionAudio.clip;
            }
            var overlayObject = new GameObject("Feedback flash", typeof(RectTransform), typeof(Image)); overlayObject.transform.SetParent(transform, false);
            var rect = overlayObject.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            feedback.flashOverlay = overlayObject.GetComponent<Image>(); feedback.flashOverlay.color = new Color(1, 1, 1, 0); feedback.flashOverlay.raycastTarget = false;
            var toastObject = new GameObject("Feedback toast", typeof(RectTransform), typeof(TextMeshProUGUI)); toastObject.transform.SetParent(transform, false);
            var toastRect = toastObject.GetComponent<RectTransform>(); toastRect.anchorMin = toastRect.anchorMax = new Vector2(.5f, 1); toastRect.pivot = new Vector2(.5f, 1); toastRect.anchoredPosition = new Vector2(0, -76); toastRect.sizeDelta = new Vector2(780, 54);
            feedback.toastText = toastObject.GetComponent<TMP_Text>(); feedback.toastText.font = objectiveText ? objectiveText.font : null; feedback.toastText.fontSize = 26; feedback.toastText.color = new Color(.75f, 1, .85f); feedback.toastText.alignment = TextAlignmentOptions.Center; feedback.toastText.raycastTarget = false; toastObject.SetActive(false);
            var mainCamera = Camera.main; if (mainCamera) feedback.shakeCamera = mainCamera.transform;
        }
        void BuildLevelSelect()
        {
            if (!menu || !menuFlow) return;
            var panel = new GameObject("Level Selection", typeof(RectTransform), typeof(Image)); panel.transform.SetParent(transform, false); levelSelect = panel;
            var rect = panel.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = Vector2.one * .5f; rect.pivot = Vector2.one * .5f; rect.sizeDelta = new Vector2(1120, 680); rect.anchoredPosition = Vector2.zero;
            panel.GetComponent<Image>().color = new Color(.018f, .045f, .055f, .98f);
            panel.SetActive(false);
            MakeText("CHOOSE YOUR DESTINATION", 38, new Vector2(0, 270)).transform.SetParent(panel.transform, false);
            menuFlow.level1Button = CreateLevelCard(panel.transform, "I  /  MYSTIC FOREST", "Explore a forgotten forest, overcome natural obstacles, and find the first magical crystal.", "EASY  •  AVAILABLE", -350, true, () => { panel.SetActive(false); GameManager.Instance.Play(); }, out _);
            bool caveUnlocked = PlayerPrefs.GetInt("Level1Completed", 0) == 1;
            bool templeUnlocked = PlayerPrefs.GetInt("Level2Completed", 0) == 1;
            menuFlow.level2Button = CreateLevelCard(panel.transform, "II  /  ANCIENT CAVE", "Explore an underground cave filled with traps, moving platforms, and mechanisms.", caveUnlocked ? "MEDIUM  •  UNLOCKED" : "MEDIUM  •  LOCKED", 0, caveUnlocked, menuFlow.LoadLevel2, out var caveStatus);
            menuFlow.level3Button = CreateLevelCard(panel.transform, "III  /  LOST TEMPLE", "Solve the final challenges and recover the last crystal to restore the kingdom.", templeUnlocked ? "HARD  •  UNLOCKED" : "HARD  •  LOCKED", 350, templeUnlocked, menuFlow.LoadLevel3, out var templeStatus);
            menuFlow.level2LockText = caveStatus; menuFlow.level3LockText = templeStatus;
            menuFlow.RefreshLevelLocks();
            CreateMenuButton(panel.transform, "Back", new Vector2(0, -285), () => { panel.SetActive(false); menu.SetActive(true); });
            menuFlow.introPanel = menu; menuFlow.levelSelectPanel = panel;
            CreateMenuButton(menu.transform, "Levels", new Vector2(0, -285), menuFlow.ContinueToLevelSelect);
            foreach (var text in menu.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.text.Contains("Heart of Eldoria")) text.text = "An ancient curse has plunged the kingdom into darkness. Recover five Light Fragments, awaken the Crystal of Light, and restore the Mystic Forest.";
                if (text.text.Contains("FIRST PLAYABLE DEMO")) { text.text = "A JOURNEY THROUGH ELDORIA"; text.rectTransform.anchoredPosition = new Vector2(0, -350); }
            }
        }
        Button CreateLevelCard(Transform parent, string title, string description, string status, float x, bool unlocked, UnityAction action, out TMP_Text statusText)
        {
            var card = new GameObject(title, typeof(RectTransform), typeof(Image)); card.transform.SetParent(parent, false);
            var rect = card.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = Vector2.one * .5f; rect.pivot = Vector2.one * .5f; rect.sizeDelta = new Vector2(320, 390); rect.anchoredPosition = new Vector2(x, 15);
            card.GetComponent<Image>().color = unlocked ? new Color(.1f, .22f, .2f, 1) : new Color(.09f, .11f, .13f, 1);
            var titleText = MakeText(title, 22, new Vector2(0, 120)); titleText.transform.SetParent(card.transform, false);
            var body = MakeText(description, 17, new Vector2(0, 5)); body.rectTransform.sizeDelta = new Vector2(280, 150); body.textWrappingMode = TextWrappingModes.Normal; body.transform.SetParent(card.transform, false);
            statusText = MakeText(status, 16, new Vector2(0, -100)); statusText.color = new Color(.72f, .72f, .72f); statusText.transform.SetParent(card.transform, false);
            statusText.color = unlocked ? new Color(.62f, 1, .74f) : new Color(.72f, .72f, .72f);
            var button = CreateMenuButton(card.transform, unlocked ? "Enter Level" : "Locked", new Vector2(0, -155), action); button.interactable = unlocked; return button;
        }
        Button CreateMenuButton(Transform parent, string label, Vector2 position, UnityAction action)
        {
            var obj = new GameObject(label + " button", typeof(RectTransform), typeof(Image), typeof(Button)); obj.transform.SetParent(parent, false);
            var rect = obj.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = Vector2.one * .5f; rect.pivot = Vector2.one * .5f; rect.sizeDelta = new Vector2(230, 50); rect.anchoredPosition = position;
            var image = obj.GetComponent<Image>(); image.color = new Color(.15f, .38f, .35f, 1); var button = obj.GetComponent<Button>(); button.targetGraphic = image; button.onClick.AddListener(action);
            var colors = button.colors; colors.normalColor = image.color; colors.highlightedColor = new Color(.25f, .52f, .46f, 1); colors.pressedColor = new Color(.08f, .24f, .23f, 1); colors.selectedColor = colors.highlightedColor; colors.fadeDuration = .12f; button.colors = colors;
            var text = MakeText(label, 18, Vector2.zero); text.rectTransform.sizeDelta = rect.sizeDelta; text.transform.SetParent(obj.transform, false); return button;
        }
        void BuildPauseControl()
        {
            if (!hud || hud.transform.Find("Pause shortcut")) return;
            var button = CreateMenuButton(hud.transform, "PAUSE", new Vector2(28, -28), () => GameManager.Instance.Pause(true));
            var rect = button.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.sizeDelta = new Vector2(150, 42); rect.anchoredPosition = new Vector2(22, -180); button.gameObject.name = "Pause shortcut";
        }
        void LayoutHud()
        {
            if (objectiveText && objectiveText.transform.parent is RectTransform panel)
            {
                panel.anchorMin = panel.anchorMax = new Vector2(.5f, 1); panel.pivot = new Vector2(.5f, 1); panel.anchoredPosition = new Vector2(0, -22); panel.sizeDelta = new Vector2(500, 104);
                var textRect = objectiveText.rectTransform; textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one; textRect.offsetMin = new Vector2(14, 8); textRect.offsetMax = new Vector2(-14, -8);
                objectiveText.alignment = TextAlignmentOptions.Center; objectiveText.fontSize = 18;
            }

            // Keep the control strip readable at common aspect ratios without covering the lower third.
            var guidance = hud ? hud.transform.Find("Interaction and guidance") : null;
            if (guidance)
            {
                var rect = guidance.GetComponent<RectTransform>();
                if (rect)
                {
                    rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
                    rect.pivot = new Vector2(.5f, 0);
                    rect.sizeDelta = new Vector2(760, 48);
                    rect.anchoredPosition = new Vector2(0, 18);
                }
                var image = guidance.GetComponent<Image>();
                if (image) { image.color = new Color(.012f, .035f, .03f, .62f); image.raycastTarget = false; }
                foreach (TMP_Text label in guidance.GetComponentsInChildren<TMP_Text>(true))
                {
                    var textRect = label.rectTransform;
                    textRect.anchorMin = textRect.anchorMax = new Vector2(.5f, .5f);
                    textRect.pivot = new Vector2(.5f, .5f);
                    textRect.anchoredPosition = Vector2.zero;
                    textRect.sizeDelta = new Vector2(740, 42);
                    label.fontSize = 15;
                    label.color = new Color(.9f, .88f, .76f);
                    label.alignment = TextAlignmentOptions.Center;
                }
            }
        }

        void BuildTutorial()
        {
            if (tutorialPanel) return;
            tutorialPanel = new GameObject("Illustrated forest guide", typeof(RectTransform), typeof(Image));
            tutorialPanel.transform.SetParent(hud.transform, false);
            var rect = tutorialPanel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0); rect.pivot = new Vector2(1, 0); rect.sizeDelta = new Vector2(310, 126); rect.anchoredPosition = new Vector2(-28, 105);
            tutorialPanel.GetComponent<Image>().color = new Color(.018f, .055f, .065f, .86f);
            var border = tutorialPanel.AddComponent<Outline>(); border.effectColor = new Color(.24f, .72f, .64f, .75f); border.effectDistance = new Vector2(1, -1);
            tutorialTitle = MakeTutorialText("FOREST FIELD GUIDE", 14, new Vector2(18, -19), new Vector2(276, 24));
            tutorialTitle.transform.SetParent(tutorialPanel.transform, false); tutorialTitle.alignment = TextAlignmentOptions.Left; tutorialTitle.color = new Color(.53f, .87f, .75f);
            var illustrationArea = new GameObject("Control illustrations", typeof(RectTransform));
            illustrationArea.transform.SetParent(tutorialPanel.transform, false);
            var areaRect = illustrationArea.GetComponent<RectTransform>(); areaRect.anchorMin = areaRect.anchorMax = new Vector2(0, 1); areaRect.pivot = new Vector2(0, 1); areaRect.sizeDelta = new Vector2(276, 54); areaRect.anchoredPosition = new Vector2(18, -46);
            tutorialIllustrations.Add(CreateMovementIllustration(illustrationArea.transform));
            tutorialIllustrations.Add(CreateSpaceIllustration(illustrationArea.transform));
            tutorialIllustrations.Add(CreateMouseIllustration(illustrationArea.transform));
            tutorialIllustrations.Add(CreateCrystalIllustration(illustrationArea.transform));
            tutorialCaption = MakeTutorialText("", 13, new Vector2(18, -99), new Vector2(276, 22));
            tutorialCaption.transform.SetParent(tutorialPanel.transform, false); tutorialCaption.alignment = TextAlignmentOptions.Left; tutorialCaption.color = new Color(.78f, .82f, .73f);
        }
        TMP_Text MakeTutorialText(string value, int size, Vector2 position, Vector2 dimensions)
        {
            var obj = new GameObject("Guide illustration", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = obj.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.sizeDelta = dimensions; rect.anchoredPosition = position;
            var label = obj.GetComponent<TMP_Text>(); label.font = objectiveText ? objectiveText.font : null; label.fontSize = size; label.text = value; label.color = new Color(.95f, .9f, .72f); label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }
        void PresentTutorial()
        {
            if (!tutorialPanel) return;
            string[] captions = { "Walk the lantern path", "Leap across the ravine stones", "Look around the forest", "Approach a light and interact" };
            for (int i = 0; i < tutorialIllustrations.Count; i++) tutorialIllustrations[i].SetActive(i == tutorialStep);
            tutorialCaption.text = captions[Mathf.Clamp(tutorialStep, 0, 3)];
            tutorialPanel.SetActive(tutorialStep < 4);
        }
        GameObject CreateMovementIllustration(Transform parent)
        {
            var group = CreateIllustrationGroup(parent, "WASD keyboard");
            CreateKeycap(group.transform, "W", new Vector2(78, -1), new Vector2(28, 23));
            CreateKeycap(group.transform, "A", new Vector2(47, -27), new Vector2(28, 23));
            CreateKeycap(group.transform, "S", new Vector2(78, -27), new Vector2(28, 23));
            CreateKeycap(group.transform, "D", new Vector2(109, -27), new Vector2(28, 23));
            CreateIllustrationLabel(group.transform, "MOVE", new Vector2(158, -18), new Vector2(80, 26), 17, new Color(.64f, .9f, .76f));
            return group;
        }
        GameObject CreateSpaceIllustration(Transform parent)
        {
            var group = CreateIllustrationGroup(parent, "Jumping key");
            CreateKeycap(group.transform, "SPACE", new Vector2(35, -12), new Vector2(118, 28));
            CreateIllustrationLabel(group.transform, "JUMP  ↑", new Vector2(166, -15), new Vector2(93, 26), 16, new Color(.64f, .9f, .76f));
            return group;
        }
        GameObject CreateMouseIllustration(Transform parent)
        {
            var group = CreateIllustrationGroup(parent, "Mouse camera diagram");
            var mouse = new GameObject("Mouse body", typeof(RectTransform), typeof(Image)); mouse.transform.SetParent(group.transform, false);
            var rect = mouse.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.sizeDelta = new Vector2(35, 46); rect.anchoredPosition = new Vector2(72, -1);
            mouse.GetComponent<Image>().color = new Color(.18f, .31f, .32f, 1);
            CreateKeycap(mouse.transform, "L", new Vector2(3, -3), new Vector2(13, 17));
            CreateKeycap(mouse.transform, "R", new Vector2(19, -3), new Vector2(13, 17));
            CreateIllustrationLabel(group.transform, "LOOK  ↕ ↔", new Vector2(126, -14), new Vector2(135, 28), 16, new Color(.64f, .9f, .76f));
            return group;
        }
        GameObject CreateCrystalIllustration(Transform parent)
        {
            var group = CreateIllustrationGroup(parent, "Crystal and interact key");
            var gem = new GameObject("Illustrated crystal", typeof(RectTransform), typeof(Image)); gem.transform.SetParent(group.transform, false);
            var gemRect = gem.GetComponent<RectTransform>(); gemRect.anchorMin = gemRect.anchorMax = new Vector2(0, 1); gemRect.pivot = new Vector2(.5f, .5f); gemRect.sizeDelta = new Vector2(24, 34); gemRect.anchoredPosition = new Vector2(55, -23); gemRect.localRotation = Quaternion.Euler(0, 0, 12);
            gem.GetComponent<Image>().color = new Color(.3f, .84f, 1f, 1);
            CreateIllustrationLabel(group.transform, "LIGHT", new Vector2(77, -14), new Vector2(90, 26), 16, new Color(.7f, .88f, 1f));
            CreateKeycap(group.transform, "E", new Vector2(162, -12), new Vector2(34, 28));
            CreateIllustrationLabel(group.transform, "INTERACT", new Vector2(202, -15), new Vector2(70, 26), 12, new Color(.64f, .9f, .76f));
            return group;
        }
        GameObject CreateIllustrationGroup(Transform parent, string name)
        {
            var group = new GameObject(name, typeof(RectTransform)); group.transform.SetParent(parent, false);
            var rect = group.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.sizeDelta = new Vector2(276, 54);
            group.SetActive(false); return group;
        }
        void CreateKeycap(Transform parent, string value, Vector2 position, Vector2 size)
        {
            var key = new GameObject(value + " key", typeof(RectTransform), typeof(Image)); key.transform.SetParent(parent, false);
            var rect = key.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.sizeDelta = size; rect.anchoredPosition = position;
            key.GetComponent<Image>().color = new Color(.16f, .3f, .31f, 1);
            CreateIllustrationLabel(key.transform, value, Vector2.zero, size, value.Length > 2 ? 12 : 14, new Color(.95f, .91f, .75f)).alignment = TextAlignmentOptions.Center;
        }
        TMP_Text CreateIllustrationLabel(Transform parent, string value, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            var obj = new GameObject(value, typeof(RectTransform), typeof(TextMeshProUGUI)); obj.transform.SetParent(parent, false);
            var rect = obj.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.sizeDelta = size; rect.anchoredPosition = position;
            var label = obj.GetComponent<TMP_Text>(); label.font = objectiveText ? objectiveText.font : null; label.text = value; label.fontSize = fontSize; label.color = color; label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap; label.alignment = TextAlignmentOptions.Left;
            return label;
        }
        void UpdateTutorial()
        {
            if (!tutorialPanel || !tutorialPanel.activeSelf || GameManager.Instance == null || !GameManager.Instance.IsPlaying) return;
            bool progressed = tutorialStep switch
            {
                0 => DemoInput.Move.sqrMagnitude > .1f,
                1 => Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame,
                2 => DemoInput.Look.sqrMagnitude > 4,
                _ => Keyboard.current != null && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)
            };
            if (progressed) { tutorialStep++; PresentTutorial(); }
        }
        void OnDestroy() { if (minimapTexture) { minimapTexture.Release(); Destroy(minimapTexture); } }
    }
}
