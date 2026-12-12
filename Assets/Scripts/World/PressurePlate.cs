using System.Collections.Generic;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>Receives power while something heavy (the player or a pushable block) rests on it.</summary>
    public interface ISwitchable { void SetPowered(Object source, bool powered); }

    [RequireComponent(typeof(BoxCollider))]
    public sealed class PressurePlate : MonoBehaviour
    {
        public Transform plate;
        public MonoBehaviour[] targets;
        public bool playerCounts = true;
        public Color glowColor = new Color(.4f, .9f, 1f);

        readonly HashSet<Collider> occupants = new HashSet<Collider>();
        bool pressed; Vector3 plateHome;

        void Awake() { GetComponent<BoxCollider>().isTrigger = true; if (plate) plateHome = plate.localPosition; Vfx.SetGlow(plate ? plate : transform, Color.black); }

        bool Heavy(Collider c) => c && (c.GetComponentInParent<PushableBlock>() || (playerCounts && c.GetComponentInParent<PlayerMovement>()));
        void OnTriggerEnter(Collider other) { if (Heavy(other)) { occupants.Add(other); Refresh(); } }
        void OnTriggerExit(Collider other) { if (occupants.Remove(other)) Refresh(); }

        void Update()
        {
            // Teleports and disabled colliders do not raise exit events: prune stale occupants.
            if (occupants.RemoveWhere(c => !c || !c.enabled || !c.gameObject.activeInHierarchy || !GetComponent<Collider>().bounds.Intersects(c.bounds)) > 0) Refresh();
            if (plate) plate.localPosition = Vector3.Lerp(plate.localPosition, plateHome + (pressed ? Vector3.down * .07f : Vector3.zero), 1 - Mathf.Exp(-12 * Time.deltaTime));
        }

        void Refresh()
        {
            bool now = occupants.Count > 0;
            if (now == pressed) return;
            pressed = now;
            AudioDirector.Instance.PlayAt(Sfx.PlateDown, transform.position, .8f, pressed ? 1f : .8f);
            Vfx.SetGlow(plate ? plate : transform, pressed ? glowColor * 2f : Color.black);
            foreach (var t in targets) if (t is ISwitchable s) s.SetPowered(this, pressed);
        }
    }
}
