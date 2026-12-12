using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LostKingdom
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public UIManager ui;
        public ForestRestoration restoration;
        public AudioSource collectionAudio;
        [Min(1)] public int maxPoison = 3;
        public int Fragments { get; private set; }
        public int Crystals { get; private set; }
        public int PoisonCount { get; private set; }
        Vector3 checkpointPosition;
        Vector3 initialSpawnPosition;
        bool hasInitialSpawn;
        bool hasCheckpoint;
        int fallCount;
        public enum GameState { Menu, Playing, Paused, Restoring, Dead, Complete }
        public GameState State { get; private set; }
        public bool IsPlaying => State == GameState.Playing;
        void OnEnable() { if (Instance == null) Instance = this; }
        void Awake() { Instance = this; if (maxPoison < 1) maxPoison = 3; Time.timeScale = 1; State = GameState.Menu; }
        void Start()
        {
            ForestLevelUpgrade.Build();
            ForestLevelUpgrade.FixWalkingColliders();
            ForestLevelUpgrade.UpgradeTreeCanopies();
            var player = FindAnyObjectByType<PlayerMovement>();
            if (player) { initialSpawnPosition = player.transform.position; hasInitialSpawn = true; checkpointPosition = initialSpawnPosition; hasCheckpoint = IsSafeSpawn(initialSpawnPosition, player.GetComponent<CharacterController>()); }
            else
            {
                var realisticPlayer = FindAnyObjectByType<RealisticPlayerController>();
                var mixamoPlayer = FindAnyObjectByType<MixamoPlayerController>();
                var character = realisticPlayer ? realisticPlayer.transform : mixamoPlayer ? mixamoPlayer.transform : null;
                var controller = realisticPlayer ? realisticPlayer.GetComponent<CharacterController>() : mixamoPlayer ? mixamoPlayer.GetComponent<CharacterController>() : null;
                if (character) { initialSpawnPosition = character.position; hasInitialSpawn = true; checkpointPosition = initialSpawnPosition; hasCheckpoint = IsSafeSpawn(initialSpawnPosition, controller); }
            }
            ui.crystalText.text = "Crystal of Light: 0/1";
            ui.SetupPoisonCounter(); ui.SetPoison(PoisonCount, maxPoison);
            ui.ShowMenu(); LockCursor(false);
        }
        public void Play() { State = GameState.Playing; ui.ShowHUD(); ui.SetObjective("Explore the Mystic Forest and gather five lights to open the sanctuary."); LockCursor(true); }
        public void Resume() { Pause(false); }
        public void Pause(bool pause)
        {
            if (State != GameState.Playing && State != GameState.Paused) return;
            State = pause ? GameState.Paused : GameState.Playing;
            Time.timeScale = pause ? 0 : 1; ui.ShowPause(pause); LockCursor(!pause);
        }
        public void Restart() { Time.timeScale = 1; StartDirectly = true; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
        public bool AddPoison(Transform player)
        {
            if (!IsPlaying || PoisonCount >= maxPoison) return false;
            PoisonCount++;
            ui.SetPoison(PoisonCount, maxPoison);
            ui.Notify("POISON +1", 2f);
            ForestLevelUpgrade.PoisonEffect(player);
            if (PoisonCount >= maxPoison) PlayerDied(true);
            return true;
        }
        public void PlayerDied(bool poisoned = false)
        {
            if (State != GameState.Playing) return;
            State = GameState.Dead; LockCursor(false); ui.ShowDeath(poisoned);
        }
        public bool RegisterCheckpoint(Vector3 position, string checkpointName)
        {
            if (!IsPlaying) return false;
            var player = FindAnyObjectByType<PlayerMovement>();
            var realistic = FindAnyObjectByType<RealisticPlayerController>();
            var mixamo = FindAnyObjectByType<MixamoPlayerController>();
            var controller = player ? player.GetComponent<CharacterController>() : realistic ? realistic.GetComponent<CharacterController>() : mixamo ? mixamo.GetComponent<CharacterController>() : null;
            bool grounded = player ? player.HasSafeGround() : realistic ? realistic.HasSafeGround() : mixamo && mixamo.HasSafeGround();
            if (!grounded || !controller || !TryFindSafeSpawn(position, controller, out var safePosition)) return false;
            if (hasCheckpoint && Vector3.SqrMagnitude(checkpointPosition - safePosition) < 1f) return true;
            checkpointPosition = safePosition; hasCheckpoint = true;
            ui.Notify("Checkpoint reached: " + checkpointName, 3f);
            return true;
        }
        public void RespawnAtCheckpoint(PlayerMovement player)
        {
            if (!IsPlaying || !player) return;
            if (!TryFindSafeSpawn(hasCheckpoint ? checkpointPosition : initialSpawnPosition, player.GetComponent<CharacterController>(), out var safe))
                safe = hasInitialSpawn ? initialSpawnPosition + Vector3.up * .15f : player.transform.position + Vector3.up * .2f;
            checkpointPosition = safe; hasCheckpoint = true;
            player.Respawn(safe);
            ui.Notify("Returned to the last checkpoint.", 2.5f);
        }
        public void RespawnAtCheckpoint(RealisticPlayerController player)
        {
            if (!IsPlaying || !player) return;
            if (!TryFindSafeSpawn(hasCheckpoint ? checkpointPosition : initialSpawnPosition, player.GetComponent<CharacterController>(), out var safe))
                safe = hasInitialSpawn ? initialSpawnPosition + Vector3.up * .15f : player.transform.position + Vector3.up * .2f;
            checkpointPosition = safe; hasCheckpoint = true;
            player.Teleport(safe);
            ui.Notify("Returned to the last checkpoint.", 2.5f);
        }
        public void RespawnAtCheckpoint(MixamoPlayerController player)
        {
            if (!IsPlaying || !player) return;
            if (!TryFindSafeSpawn(hasCheckpoint ? checkpointPosition : initialSpawnPosition, player.GetComponent<CharacterController>(), out var safe))
                safe = hasInitialSpawn ? initialSpawnPosition + Vector3.up * .15f : player.transform.position + Vector3.up * .2f;
            checkpointPosition = safe; hasCheckpoint = true;
            player.Teleport(safe);
            ui.Notify("Returned to the last checkpoint.", 2.5f);
        }
        public void HandlePlayerFall(PlayerMovement player)
        {
            if (!player || !RegisterFall()) return;
            RespawnAtCheckpoint(player);
            ui.Notify("Fall " + fallCount + "/3 — returned to the last crystal.", 2.5f);
        }
        public void HandlePlayerFall(RealisticPlayerController player)
        {
            if (!player || !RegisterFall()) return;
            RespawnAtCheckpoint(player);
            ui.Notify("Fall " + fallCount + "/3 — returned to the last crystal.", 2.5f);
        }
        public void HandlePlayerFall(MixamoPlayerController player)
        {
            if (!player || !RegisterFall()) return;
            RespawnAtCheckpoint(player);
            ui.Notify("Fall " + fallCount + "/3 — returned to the last crystal.", 2.5f);
        }
        bool RegisterFall()
        {
            if (!IsPlaying) return false;
            fallCount++;
            if (fallCount < 3) return true;
            PlayerDied();
            return false;
        }
        public void MainMenu() { Time.timeScale = 1; StartDirectly = false; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
        public static bool StartDirectly;
        void LateUpdate() { if (StartDirectly && State == GameState.Menu) { StartDirectly = false; Play(); } }
        public void CollectFragment()
        {
            if (!IsPlaying || Fragments >= 5) return;
            UpdateCheckpointAtLatestCrystal();
            Fragments++; ui.UpdateCounters(Fragments, Crystals);
            if (collectionAudio) collectionAudio.Play();
            if (Fragments == 5) { ui.Notify("All fragments collected! The magical gate is now unlocked.", 7); ui.SetObjective("Reach the sanctuary gate and interact to open it."); }
            else { ui.Notify("Light fragment recovered — " + Fragments + " of 5", 3); ui.SetObjective("Explore the forest for light fragments (" + Fragments + "/5)."); }
        }
        public void CollectCrystal()
        {
            if (!IsPlaying || Crystals != 0) return;
            UpdateCheckpointAtLatestCrystal();
            Crystals = 1; State = GameState.Restoring; ui.UpdateCounters(Fragments, Crystals);
            if (collectionAudio) collectionAudio.Play();
            ui.SetPrompt(""); ui.SetObjective("The light has returned to Mystic Forest!");
            ui.Notify("The Crystal of Light is restored!", 6);
            if (FeedbackManager.Instance) StartCoroutine(FeedbackManager.Instance.Crystal());
            StartCoroutine(Finish());
        }
        void UpdateCheckpointAtLatestCrystal()
        {
            var player = FindAnyObjectByType<PlayerMovement>();
            var realistic = FindAnyObjectByType<RealisticPlayerController>();
            var mixamo = FindAnyObjectByType<MixamoPlayerController>();
            Transform character = player ? player.transform : realistic ? realistic.transform : mixamo ? mixamo.transform : null;
            if (!character) return;

            // Collection only fires while the player is standing at the pickup, so this
            // position becomes the newest checkpoint. Until the first pickup, the start
            // position captured in Start remains the respawn point.
            checkpointPosition = character.position;
            hasCheckpoint = true;
        }
        IEnumerator Finish()
        {
            var atmosphere = FindAnyObjectByType<ForestAtmosphereManager>();
            if (atmosphere)
            {
                atmosphere.RestoreForest();
                yield return new WaitForSeconds(atmosphere.transitionDuration);
            }
            else if (restoration) yield return restoration.Restore();
            var portal = FindAnyObjectByType<LevelExitPortal>();
            if (portal) portal.Activate();
            State = GameState.Playing;
            ui.SetObjective("The Forest awakens! Reach the portal beyond the crystal dais.");
            ui.Notify("The Forest awakens! Head to the Portal", 6);
        }
        public void CompleteLevel()
        {
            if (State != GameState.Playing || Crystals < 1) return;
            StartCoroutine(CompleteLevelRoutine());
        }
        IEnumerator CompleteLevelRoutine()
        {
            State = GameState.Restoring;
            if (FeedbackManager.Instance) yield return FeedbackManager.Instance.Portal();
            PlayerPrefs.SetInt("Level1Completed", 1); PlayerPrefs.Save();
            State = GameState.Complete; LockCursor(false); ui.ShowComplete();
        }
        public static void LockCursor(bool locked) { Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !locked; }

        bool TryFindSafeSpawn(Vector3 desired, CharacterController controller, out Vector3 safe)
        {
            safe = desired;
            if (TryValidateSpawn(desired, controller, out safe)) return true;
            // Invalid saved locations fall back to the initial spawn, then nearby ground around it.
            if (hasInitialSpawn && TryValidateSpawn(initialSpawnPosition, controller, out safe)) return true;
            Vector3 center = hasInitialSpawn ? initialSpawnPosition : desired;
            for (int ring = 1; ring <= 4; ring++)
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI * .25f;
                    Vector3 candidate = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ring * 1.25f;
                    if (TryValidateSpawn(candidate, controller, out safe)) return true;
                }
            return false;
        }

        bool IsSafeSpawn(Vector3 position, CharacterController controller) => controller && TryValidateSpawn(position, controller, out _);

        bool TryValidateSpawn(Vector3 rootPosition, CharacterController controller, out Vector3 safe)
        {
            safe = rootPosition;
            Vector3 origin = rootPosition + Vector3.up * .85f;
            if (!Physics.Raycast(origin, Vector3.down, out var hit, 2.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < .65f) return false;
            if (Mathf.Abs(hit.point.y - rootPosition.y) > .65f) return false;
            Vector3 candidate = hit.point + Vector3.up * Mathf.Max(.08f, controller.skinWidth + .025f);
            float radius = Mathf.Max(.12f, controller.radius - controller.skinWidth - .03f);
            float half = Mathf.Max(radius, controller.height * .5f - radius);
            Vector3 center = candidate + controller.center;
            Vector3 bottom = center + Vector3.down * half + Vector3.up * .08f;
            Vector3 top = center + Vector3.up * half;
            if (Physics.CheckCapsule(bottom, top, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            foreach (var c in Physics.OverlapSphere(candidate + Vector3.up * .55f, .55f, Physics.AllLayers, QueryTriggerInteraction.Collide))
                if (c.GetComponentInParent<CursedSwamp>() || c.GetComponentInParent<PoisonMushroom>()) return false;
            safe = candidate;
            return true;
        }
        void OnDestroy() { Time.timeScale = 1; LockCursor(false); if (Instance == this) Instance = null; }
    }
}
