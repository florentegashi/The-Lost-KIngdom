using System.Collections;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// Runes must be activated in a hidden order (learned from clue stones or murals). A wrong rune resets the
    /// sequence, optionally hurting the player. Solving activates the linked mechanisms with a short camera beat.
    /// </summary>
    public sealed class SequencePuzzle : MonoBehaviour, IResettable
    {
        public string puzzleId = "runes";
        public SequenceNode[] solution;
        public MonoBehaviour[] onSolved;
        public Transform focusPoint;
        public float focusSeconds = 3.2f;
        public bool wrongHurts;
        [TextArea] public string solvedObjective;
        public string solvedNotice = "An ancient mechanism awakens";

        public bool Solved { get; private set; }
        int progress;

        string FlagId => (Levels.Current != null ? Levels.Current.Scene : "Scene") + "/" + puzzleId;

        void Start()
        {
            if (GameProgress.HasFlag(FlagId)) { Solved = true; foreach (var n in solution) n.SetLit(true, true); Trigger(); }
        }

        public void ResetState() { if (!Solved && progress > 0) Clear(); }

        public void Press(SequenceNode node)
        {
            if (Solved) return;
            if (solution[progress] == node)
            {
                node.SetLit(true);
                AudioDirector.Instance.PlayAt(Sfx.RuneActivate, node.transform.position, .9f, 1f + progress * .12f);
                progress++;
                if (progress >= solution.Length) StartCoroutine(Solve());
            }
            else
            {
                AudioDirector.Instance.PlayAt(Sfx.RuneWrong, node.transform.position, .9f);
                Vfx.Burst(node.transform.position + Vector3.up, new Color(1, .35f, .25f), 20, 2f);
                if (wrongHurts && PlayerMovement.Instance) PlayerMovement.Instance.Damage(1, node.transform.position, 5);
                Clear();
            }
        }

        void Clear() { progress = 0; foreach (var n in solution) n.SetLit(false, true); }

        IEnumerator Solve()
        {
            Solved = true;
            GameProgress.SetFlag(FlagId);
            var game = GameManager.Instance;
            yield return new WaitForSeconds(.5f);
            AudioDirector.Instance.Play(Sfx.PuzzleSolved, .9f);
            if (game && focusPoint && game.cameraRig)
            {
                game.BeginCinematic();
                game.cameraRig.SetFocus(focusPoint, 9f, 6f);
                yield return new WaitForSeconds(.6f);
                Trigger();
                yield return new WaitForSeconds(focusSeconds);
                game.EndCinematic();
            }
            else Trigger();
            if (game)
            {
                if (!string.IsNullOrEmpty(solvedNotice)) game.Notify(solvedNotice, Sfx.Discover);
                if (!string.IsNullOrEmpty(solvedObjective)) game.SetObjective(solvedObjective);
            }
        }

        void Trigger() { foreach (var t in onSolved) if (t is IActivatable a) a.Activate(); }
    }
}
