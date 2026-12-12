using System.Collections;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>Bronze mirror on a stone pivot. Each use turns it 45 degrees; its polished face reflects the sunbeam.</summary>
    public sealed class BeamMirror : InteractionTarget, IResettable
    {
        public Transform pivot;
        public Collider reflective;
        public float step = 45f;
        bool turning;

        public override string Prompt => "Turn the mirror";
        public override bool Available => !turning;
        public void ResetState() { }

        public override void Interact(PlayerMovement actor) { if (!turning) StartCoroutine(Turn()); }

        IEnumerator Turn()
        {
            turning = true;
            AudioDirector.Instance.PlayAt(Sfx.StoneGrind, transform.position, .6f, 1.25f);
            Quaternion from = pivot.localRotation, to = from * Quaternion.Euler(0, step, 0);
            for (float t = 0; t < 1; t += Time.deltaTime / .6f) { pivot.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t)); yield return null; }
            pivot.localRotation = to;
            AudioDirector.Instance.PlayAt(Sfx.MechanismClunk, transform.position, .5f, 1.4f);
            turning = false;
        }
    }
}
