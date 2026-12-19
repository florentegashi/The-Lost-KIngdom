using System.Collections;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// Runs one playable level: state (playing, paused, map, cinematic, dead), checkpoints and respawning,
    /// objectives, crystal collection and the hand-off to the next level or the ending.
    /// All presentation goes through <see cref="GameUI"/>; puzzles talk to this class only through its public API.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class GameManager : MonoBehaviour
    {
        public enum GameState { Loading, Playing, Paused, Map, Cinematic, Dead, Complete, GameOver }

        public static GameManager Instance { get; private set; }

        public PlayerMovement player;
        public ThirdPersonCamera cameraRig;
        public Transform spawnPoint;
        [Tooltip("Defeats allowed in this level before the game is over.")]
        [Min(1)] public int startingLives = 3;
        public int Lives { get; private set; }
        public Music music = Music.Forest;
        public Ambience ambience = Ambience.Forest;
        [TextArea] public string openingObjective = "Explore.";

        public GameUI ui { get; private set; }
        public LevelInfo Level { get; private set; }
        public GameState State { get; private set; } = GameState.Loading;
        public bool IsPlaying => State == GameState.Playing;
        public string Objective { get; private set; }

        Vector3 checkpoint; Quaternion checkpointRotation; string checkpointName;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1;
            AudioDirector.Ensure();
            GameSettings.Apply();
            Level = Levels.Current;
            GameProgress.AchievementEarned += OnAchievement;
        }

        void OnDestroy() { GameProgress.AchievementEarned -= OnAchievement; if (Instance == this) Instance = null; Time.timeScale = 1; }

        void OnAchievement(string title) { if (ui) ui.Notify("Achievement earned: " + title); }

        void Start()
        {
            if (Level != null) GameProgress.EnterLevel(Level.Index);
            // Continue from the last resting place of this level, also when it was reached on another device.
            bool resumed = Level != null && GameProgress.HasCheckpoint(Level.Scene);
            string resumedObjective = resumed ? GameProgress.Data.checkpoint.objective : null;
            UIKit.EnsureEventSystem();
            ui = GameUI.Create(this);
            if (spawnPoint && player)
            {
                checkpoint = spawnPoint.position; checkpointRotation = spawnPoint.rotation;
                if (resumed)
                {
                    var saved = GameProgress.Data.checkpoint;
                    checkpoint = new Vector3(saved.x, saved.y, saved.z); checkpointRotation = Quaternion.Euler(0, saved.yaw, 0); checkpointName = saved.name;
                }
                player.Teleport(checkpoint, checkpointRotation);
            }
            else if (player) { checkpoint = player.transform.position; checkpointRotation = player.transform.rotation; }
            if (cameraRig) cameraRig.SnapBehindTarget();
            AudioDirector.Instance.PlayMusic(music, 4);
            AudioDirector.Instance.PlayAmbience(ambience, 3);
            SetObjective(string.IsNullOrEmpty(resumedObjective) ? openingObjective : resumedObjective, false);
            Lives = startingLives; ui.SetLives(Lives);
            ui.SetHealth(player ? player.Health : 3, player ? player.maxHealth : 3);
            ui.RefreshCrystals();
            State = GameState.Playing;
            if (Level != null) StartCoroutine(OpeningBanner());
        }

        IEnumerator OpeningBanner()
        {
            while (SceneFlow.Busy) yield return null;
            yield return new WaitForSeconds(.8f);
            ui.ShowBanner(Level.Title, Level.Tagline);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int LostKingdomMouseHeld();
        bool mouseWasHeld;

        /// <summary>In a browser, Escape first takes the mouse away from the game. That must pause it, as Escape does on Windows.</summary>
        void PauseWhenMouseIsTaken()
        {
            bool held = LostKingdomMouseHeld() != 0;
            if (mouseWasHeld && !held && State == GameState.Playing && !SceneFlow.Busy) SetPaused(true);
            mouseWasHeld = held;
        }
#endif

        void Update()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            PauseWhenMouseIsTaken();
#endif
            Cursor.lockState = State == GameState.Playing || State == GameState.Cinematic ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
            if (SceneFlow.Busy) return;
            if (DemoInput.Pause)
            {
                if (State == GameState.Playing) SetPaused(true);
                else if (State == GameState.Paused) SetPaused(false);
                else if (State == GameState.Map) SetMap(false);
            }
            else if (DemoInput.Map)
            {
                if (State == GameState.Playing) SetMap(true);
                else if (State == GameState.Map) SetMap(false);
            }
        }

        // ---------------- state ----------------
        public void SetPaused(bool paused)
        {
            if (paused && State != GameState.Playing) return;
            if (!paused && State != GameState.Paused) return;
            State = paused ? GameState.Paused : GameState.Playing;
            Time.timeScale = paused ? 0 : 1;
            ui.ShowPause(paused);
            AudioDirector.Instance.PlayUI(paused ? Sfx.MapOpen : Sfx.MapClose);
        }

        public void SetMap(bool open)
        {
            if (open && State != GameState.Playing && State != GameState.Paused) return;
            if (!open && State != GameState.Map) return;
            if (open && State == GameState.Paused) ui.ShowPause(false);
            State = open ? GameState.Map : GameState.Playing;
            Time.timeScale = open ? 0 : 1;
            ui.ShowMap(open);
            AudioDirector.Instance.PlayUI(open ? Sfx.MapOpen : Sfx.MapClose);
        }

        public void BeginCinematic() { if (State == GameState.Playing) State = GameState.Cinematic; ui.ShowHUD(false); }
        public void EndCinematic() { if (State == GameState.Cinematic) State = GameState.Playing; ui.ShowHUD(true); if (cameraRig) cameraRig.ClearFocus(); }

        public void ReturnToMenu()
        {
            Time.timeScale = 1;
            State = GameState.Complete;
            GameProgress.Save();
            SceneFlow.Load(Levels.MainMenuScene);
        }

        public void RestartLevel()
        {
            if (Level == null) return;
            Time.timeScale = 1; State = GameState.Complete;
            GameProgress.ResetLevelState(Level.Scene);
            SceneFlow.Load(Level.Scene, Level.Title, Level.Tagline);
        }

        // ---------------- objectives & feedback ----------------
        public void SetObjective(string text, bool announce = true)
        {
            if (string.IsNullOrEmpty(text) || text == Objective) return;
            Objective = text;
            if (Level != null) GameProgress.RememberObjective(Level.Scene, text);
            if (ui) ui.SetObjective(text, announce);
        }

        public void Notify(string text, Sfx sound = Sfx.Notify) { if (ui) ui.Notify(text); AudioDirector.Instance.PlayUI(sound); }

        // ---------------- checkpoints & damage ----------------
        public bool RegisterCheckpoint(Vector3 position, Quaternion rotation, string displayName)
        {
            if ((position - checkpoint).sqrMagnitude < 4) return false;
            checkpoint = position; checkpointRotation = rotation; checkpointName = displayName;
            if (Level != null) GameProgress.SetCheckpoint(Level.Scene, checkpointName, position, rotation.eulerAngles.y, Objective);
            return true;
        }

        public void PlayerFell()
        {
            if (State != GameState.Playing && State != GameState.Cinematic) return;
            player.Damage(1, player.transform.position, 0);
            if (player.Health > 0 && State != GameState.Dead) StartCoroutine(Respawn(false));
        }

        public void OnPlayerDamaged(int health)
        {
            ui.SetHealth(health, player.maxHealth);
            if (cameraRig) cameraRig.AddShake(.12f, .25f);
            if (health <= 0 && State != GameState.Dead) StartCoroutine(Respawn(true));
        }

        IEnumerator Respawn(bool died)
        {
            State = GameState.Dead;
            if (died)
            {
                Lives--; ui.SetLives(Lives);
                if (Lives <= 0) { yield return GameOver(); yield break; }
                ui.ShowDeathMessage(Lives);
                ui.ShowDeath(true); yield return new WaitForSeconds(2.2f);
            }
            yield return SceneFlow.FadeTo(1, .5f);
            // A fall costs a heart; only a full defeat restores health.
            if (died) player.Heal();
            player.Teleport(checkpoint, checkpointRotation);
            foreach (var r in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
                if (r is IResettable resettable) resettable.ResetState();
            if (cameraRig) cameraRig.SnapBehindTarget();
            ui.SetHealth(player.Health, player.maxHealth);
            ui.ShowDeath(false);
            yield return new WaitForSeconds(.25f);
            State = GameState.Playing;
            yield return SceneFlow.FadeTo(0, .7f);
        }

        IEnumerator GameOver()
        {
            State = GameState.GameOver;
            GameProgress.ClearCheckpoint(); // The chapter starts over after a game over.
            ui.ShowHUD(false); ui.SetPrompt("");
            AudioDirector.Instance.Play(Sfx.CurseBoom, .8f);
            yield return new WaitForSeconds(1.6f);
            ui.ShowGameOver(true);
        }

        // ---------------- crystal & level completion ----------------
        public void CollectCrystal(CrystalShrine shrine)
        {
            if (State == GameState.Complete) return;
            StartCoroutine(CrystalSequence(shrine));
        }

        IEnumerator CrystalSequence(CrystalShrine shrine)
        {
            State = GameState.Cinematic;
            ui.ShowHUD(false); ui.SetPrompt("");
            int index = Level != null ? Level.Index : 0;
            player.FaceTowards(shrine.transform.position);
            player.TriggerCollect(6);
            if (cameraRig) cameraRig.SetFocus(shrine.crystal ? shrine.crystal : shrine.transform, 3.8f, 20f);
            AudioDirector.Instance.Duck(.35f, 5);
            yield return new WaitForSeconds(.7f);
            AudioDirector.Instance.Play(Sfx.CrystalCollect, .95f);
            yield return shrine.PlayCollect(player.transform);
            GameProgress.MarkCrystal(index);
            ui.RefreshCrystals();
            ui.ShowCrystalCollected(Level);
            yield return new WaitForSeconds(4.6f);
            State = GameState.Complete;
            var next = Levels.Next(Level);
            if (next != null) SceneFlow.Load(next.Scene, next.Title, next.Tagline);
            else
            {
                GameProgress.MarkCompleted();
                MainMenuController.PlayEndingOnLoad = true;
                SceneFlow.Load(Levels.EndingScene);
            }
        }
    }

    /// <summary>Objects that return to their initial state when the player respawns (traps, puzzles in progress).</summary>
    public interface IResettable { void ResetState(); }

    /// <summary>Something a puzzle or switch can trigger (doors, platforms, crystal reveals).</summary>
    public interface IActivatable { void Activate(); }
}
