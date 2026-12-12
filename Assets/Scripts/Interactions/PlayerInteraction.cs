using UnityEngine;

namespace LostKingdom
{
    /// <summary>Finds the closest usable <see cref="InteractionTarget"/> in front of the adventurer and uses it on E / gamepad X.</summary>
    [RequireComponent(typeof(PlayerMovement))]
    public class PlayerInteraction : MonoBehaviour
    {
        [Min(.5f)] public float interactionRadius = 2.4f;
        public InteractionTarget Current { get; private set; }
        readonly Collider[] buffer = new Collider[32];
        PlayerMovement player;

        void Awake() => player = GetComponent<PlayerMovement>();

        void Update()
        {
            var game = GameManager.Instance;
            if (!game || !game.IsPlaying) { if (game && game.ui && Current) game.ui.SetPrompt(""); Current = null; return; }
            InteractionTarget best = null; float bestScore = float.MaxValue;
            int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, interactionRadius, buffer, Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var item = buffer[i].GetComponentInParent<InteractionTarget>();
                if (!item || !item.Available) continue;
                Vector3 d = item.transform.position - transform.position; d.y = 0;
                // Prefer targets in front of the adventurer.
                float score = d.magnitude * (1.6f - Vector3.Dot(transform.forward, d.normalized) * .6f);
                if (score < bestScore) { bestScore = score; best = item; }
            }
            if (best != Current) { Current = best; game.ui.SetPrompt(best ? best.Prompt : ""); }
            else if (best) game.ui.SetPrompt(best.Prompt);
            if (best && !player.Busy && DemoInput.Interact(UnityEngine.InputSystem.Key.E))
            {
                player.FaceTowards(best.transform.position);
                if (best.Gesture) player.TriggerInteract();
                best.Interact(player);
            }
        }
    }
}
