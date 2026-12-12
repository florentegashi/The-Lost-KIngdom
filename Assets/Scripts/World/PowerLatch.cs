using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// Collects power from pressure plates (or any ISwitchable source). Once enough sources are powered at the same
    /// time it fires its targets for good: opens doors, wakes platforms, reveals shrines. The result is saved as a
    /// level flag and survives the player respawning.
    /// </summary>
    public sealed class PowerLatch : MonoBehaviour, ISwitchable, IResettable
    {
        public string latchId = "mechanism";
        public int requiredPower = 2;
        public MonoBehaviour[] targets;
        public Transform focusPoint;
        public float focusSeconds = 3f;
        [TextArea] public string firedObjective;
        public string firedNotice;

        readonly HashSet<Object> power = new HashSet<Object>();
        public bool Fired { get; private set; }
        string FlagId => (Levels.Current != null ? Levels.Current.Scene : "Scene") + "/" + latchId;

        void Start()
        {
            if (GameProgress.HasFlag(FlagId)) { Fired = true; StartCoroutine(ReapplyNextFrame()); }
        }

        public void SetPowered(Object source, bool powered)
        {
            if (powered) power.Add(source); else power.Remove(source);
            if (!Fired && power.Count >= requiredPower) StartCoroutine(Fire());
        }

        // Respawning resets platforms to their dormant state: wake them again once everything has been reset.
        public void ResetState() { if (Fired && isActiveAndEnabled) StartCoroutine(ReapplyNextFrame()); }

        IEnumerator ReapplyNextFrame()
        {
            yield return null;
            foreach (var t in targets) if (t is IActivatable a) a.Activate();
        }

        IEnumerator Fire()
        {
            Fired = true;
            GameProgress.SetFlag(FlagId);
            var game = GameManager.Instance;
            AudioDirector.Instance.PlayAt(Sfx.MechanismClunk, transform.position, 1f, .8f);
            if (focusPoint && game && game.cameraRig) game.cameraRig.SetFocus(focusPoint, 14, 6);
            foreach (var t in targets) if (t is IActivatable a) a.Activate();
            if (game)
            {
                if (!string.IsNullOrEmpty(firedNotice)) game.Notify(firedNotice, Sfx.PuzzleSolved);
                if (!string.IsNullOrEmpty(firedObjective)) game.SetObjective(firedObjective);
            }
            if (focusPoint && game && game.cameraRig)
            {
                yield return new WaitForSeconds(focusSeconds);
                game.cameraRig.ClearFocus();
            }
        }
    }
}
