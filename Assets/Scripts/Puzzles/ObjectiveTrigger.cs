using UnityEngine;

namespace LostKingdom
{
    /// <summary>Updates the objective the first time the adventurer reaches a place (e.g. first sight of the sealed gate).</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class ObjectiveTrigger : MonoBehaviour
    {
        [Tooltip("Objective text. '@clues' shows the carving progress of this level.")]
        [TextArea] public string objective;
        public string notice;
        [Tooltip("Do nothing once this scene-relative progress flag is set (e.g. the puzzle is already solved).")] public string skipIfFlag;
        bool done;

        void Awake() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            var game = GameManager.Instance;
            if (done || !game || !game.IsPlaying || !other.GetComponentInParent<PlayerMovement>()) return;
            string scene = Levels.Current != null ? Levels.Current.Scene : "Scene";
            if (!string.IsNullOrEmpty(skipIfFlag) && GameProgress.HasFlag(scene + "/" + skipIfFlag)) { done = true; return; }
            done = true;
            if (!string.IsNullOrEmpty(notice)) game.Notify(notice);
            game.SetObjective(objective == "@clues" ? ClueStone.ProgressObjective() : objective);
        }
    }
}
