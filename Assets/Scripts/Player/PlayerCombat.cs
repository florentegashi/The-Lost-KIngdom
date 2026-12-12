using System.Collections;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// The adventurer's sword swing (left mouse / F / gamepad north). Turns towards the nearest creature in reach,
    /// plays the swing and strikes everything in a short arc in front.
    /// </summary>
    [RequireComponent(typeof(PlayerMovement))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        public float reach = 2.6f, arcRadius = 1.9f, cooldown = .55f, hitDelay = .2f, autoAimRange = 5f;
        static readonly int AttackId = Animator.StringToHash("Attack");
        PlayerMovement move; float ready;
        readonly Collider[] buffer = new Collider[24];

        void Awake() => move = GetComponent<PlayerMovement>();

        void Update()
        {
            var game = GameManager.Instance;
            if (!game || !game.IsPlaying || move.Health <= 0) return;
            if (!DemoInput.Attack || Time.time < ready || move.Busy) return;
            ready = Time.time + cooldown;
            var target = Nearest();
            if (target) move.FaceTowards(target.transform.position);
            if (move.animator) move.animator.SetTrigger(AttackId);
            AudioDirector.Instance?.PlayAt(Sfx.Whoosh, transform.position + Vector3.up, .45f, 1.5f, 20);
            StartCoroutine(Strike());
        }

        Creature Nearest()
        {
            Creature best = null; float bestD = autoAimRange;
            foreach (var c in FindObjectsByType<Creature>(FindObjectsSortMode.None))
            {
                if (!c.Alive) continue;
                float d = Vector3.Distance(c.transform.position, transform.position + Vector3.up * 1.2f);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        IEnumerator Strike()
        {
            yield return new WaitForSeconds(hitDelay);
            Vector3 centre = transform.position + Vector3.up * 1.3f + transform.forward * (reach * .55f);
            int n = Physics.OverlapSphereNonAlloc(centre, arcRadius, buffer, Physics.AllLayers, QueryTriggerInteraction.Collide);
            var struck = new System.Collections.Generic.HashSet<Creature>();
            for (int i = 0; i < n; i++)
            {
                var c = buffer[i].GetComponentInParent<Creature>();
                if (c && c.Alive && struck.Add(c)) c.Hit(transform.position + Vector3.up * 1.2f);
            }
        }
    }
}
