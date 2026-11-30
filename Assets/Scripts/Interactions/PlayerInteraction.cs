using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LostKingdom
{
    public class PlayerInteraction : MonoBehaviour
    {
        [Tooltip("Press this key once to interact with the nearest available object.")]
        public Key interactKey = Key.Enter;
        [Min(0.5f)] public float interactionRadius = 2.5f;
        readonly List<InteractionTarget> nearby = new List<InteractionTarget>();
        public void Register(InteractionTarget target) { if (!nearby.Contains(target)) nearby.Add(target); }
        public void Unregister(InteractionTarget target) { nearby.Remove(target); }
        void Update()
        {
            if (!GameManager.Instance || !GameManager.Instance.IsPlaying) return;
            InteractionTarget closest = null;
            float best = float.MaxValue;
            for (int i = nearby.Count - 1; i >= 0; i--)
            {
                var item = nearby[i];
                if (!item) { nearby.RemoveAt(i); continue; }
                if (!item || !item.Available) continue;
                float d = (item.transform.position - transform.position).sqrMagnitude;
                if (d < best) { best = d; closest = item; }
            }
            // Trigger callbacks can be missed when a character controller is teleported,
            // respawned, or a target is activated while the player is already nearby.
            // A small overlap query keeps E interactions reliable in those cases too.
            var overlaps = Physics.OverlapSphere(transform.position, interactionRadius, Physics.AllLayers, QueryTriggerInteraction.Collide);
            foreach (var overlap in overlaps)
            {
                var item = overlap.GetComponentInParent<InteractionTarget>();
                if (!item || !item.Available) continue;
                float d = (item.transform.position - transform.position).sqrMagnitude;
                if (d < best) { best = d; closest = item; }
            }
            if (GameManager.Instance.ui) GameManager.Instance.ui.SetPrompt(closest ? closest.Prompt : "");
            if (closest && DemoInput.Interact(interactKey))
            {
                var realistic = GetComponent<RealisticPlayerController>();
                if (realistic) realistic.TriggerInteract();
                var mixamo = GetComponent<MixamoPlayerController>();
                if (mixamo) mixamo.CollectEvent();
                closest.Interact(transform);
            }
        }
    }
}
