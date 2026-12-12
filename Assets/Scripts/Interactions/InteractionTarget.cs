using UnityEngine;

namespace LostKingdom
{
    public abstract class InteractionTarget : MonoBehaviour
    {
        public abstract string Prompt { get; }
        public virtual bool Available => true;
        public abstract void Interact();
        public virtual void Interact(Transform actor) => Interact();
        protected virtual void OnTriggerEnter(Collider other) { var player = other.GetComponentInParent<PlayerInteraction>(); if (player) player.Register(this); }
        protected virtual void OnTriggerExit(Collider other) { var player = other.GetComponentInParent<PlayerInteraction>(); if (player) player.Unregister(this); }
    }
}
