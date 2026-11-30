using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
namespace LostKingdom
{
    public class MainMenuManager : MonoBehaviour
    {
        [Header("Optional intro and level select panels")]
        public GameObject introPanel, levelSelectPanel;
        [Header("Level card buttons are wired in the Inspector")]
        public UnityEngine.UI.Button level1Button, level2Button, level3Button;
        public TMP_Text level2LockText, level3LockText;
        public string level1Scene = "MysticForest", level2Scene = "AncientCave", level3Scene = "LostTemple";
        void Start() => RefreshLevelLocks();
        public void ContinueToLevelSelect() { if (introPanel) introPanel.SetActive(false); if (levelSelectPanel) levelSelectPanel.SetActive(true); RefreshLevelLocks(); }
        public void RefreshLevelLocks()
        {
            bool cave = PlayerPrefs.GetInt("Level1Completed", 0) == 1;
            bool temple = PlayerPrefs.GetInt("Level2Completed", 0) == 1;
            if (level1Button) level1Button.interactable = true;
            if (level2Button) level2Button.interactable = cave;
            if (level3Button) level3Button.interactable = temple;
            if (level2LockText) level2LockText.gameObject.SetActive(true);
            if (level3LockText) level3LockText.gameObject.SetActive(true);
            var caveStatus = level2LockText ? level2LockText : null;
            if (caveStatus) caveStatus.text = cave ? "MEDIUM  •  UNLOCKED" : "MEDIUM  •  LOCKED";
            var templeStatus = level3LockText ? level3LockText : null;
            if (templeStatus) templeStatus.text = temple ? "HARD  •  UNLOCKED" : "HARD  •  LOCKED";
        }
        public void LoadLevel1() => LoadIfUnlocked(level1Scene, true);
        public void LoadLevel2() => LoadIfUnlocked(level2Scene, PlayerPrefs.GetInt("Level1Completed", 0) == 1);
        public void LoadLevel3() => LoadIfUnlocked(level3Scene, PlayerPrefs.GetInt("Level2Completed", 0) == 1);
        void LoadIfUnlocked(string scene, bool unlocked)
        {
            if (!unlocked) { if (GameManager.Instance && GameManager.Instance.ui) GameManager.Instance.ui.Notify("Complete the previous level to unlock this destination.", 3); return; }
            if (!string.IsNullOrWhiteSpace(scene) && Application.CanStreamedLevelBeLoaded(scene)) { SceneManager.LoadScene(scene); return; }
            if (GameManager.Instance && GameManager.Instance.ui) GameManager.Instance.ui.Notify("That level is not included in this project build yet.", 4);
        }
        public void Quit()
        {
            Application.Quit();
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #endif
        }
        public void Sensitivity(float value) { PlayerPrefs.SetFloat("Sensitivity", value); }
        public void Volume(float value) { AudioListener.volume = value; PlayerPrefs.SetFloat("Volume", value); }
    }
}
