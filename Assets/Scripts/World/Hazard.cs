using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// Damages the player on contact (thorns, spikes, blades, darts). A fatal hazard (chasm, deep water, abyss)
    /// instead sends the player back to the last resting place.
    /// </summary>
    public sealed class Hazard : MonoBehaviour, IUnsafeGround
    {
        public int damage = 1;
        public bool fatal;
        public float push = 6f;
        public bool armed = true;

        void OnTriggerEnter(Collider other) => Touch(other);
        void OnTriggerStay(Collider other) => Touch(other);
        void OnCollisionEnter(Collision c) => Touch(c.collider);

        public void Touch(Collider other)
        {
            if (!armed || !other) return;
            var player = other.GetComponentInParent<PlayerMovement>();
            var game = GameManager.Instance;
            if (!player || !game || !game.IsPlaying) return;
            if (fatal) { AudioDirector.Instance.PlayAt(Sfx.Whoosh, player.transform.position, .6f); game.PlayerFell(); }
            else player.Damage(damage, transform.position, push);
        }
    }
}
