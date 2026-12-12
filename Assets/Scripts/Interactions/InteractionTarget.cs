using UnityEngine;

namespace LostKingdom
{
    /// <summary>Anything the adventurer can use with the interact key. The prompt is a short verb phrase.</summary>
    public abstract class InteractionTarget : MonoBehaviour
    {
        public abstract string Prompt { get; }
        public virtual bool Available => true;
        /// <summary>Animator gesture played when used.</summary>
        public virtual bool Gesture => true;
        public abstract void Interact(PlayerMovement actor);
    }
}
