using UnityEngine;

namespace LostKingdom
{
    /// <summary>A natural resting spot (campfire stones, a shrine) that saves the respawn position when reached.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class Checkpoint : MonoBehaviour
    {
        public string displayName = "Resting place";
        public Transform respawnPoint;
        public Light glowLight;
        public Color glowColor = new Color(1f, .7f, .35f);
        bool reached;

        void Awake() { GetComponent<Collider>().isTrigger = true; if (glowLight) glowLight.enabled = false; Vfx.SetGlow(this, Color.black); }

        void Start()
        {
            // The player resumed here from an earlier session: keep the fire burning.
            var game = GameManager.Instance;
            if (!game || game.Level == null || !GameProgress.HasCheckpoint(game.Level.Scene) || GameProgress.Data.checkpoint.name != displayName) return;
            reached = true;
            if (glowLight) glowLight.enabled = true;
            Vfx.SetGlow(this, glowColor * 2.2f);
        }

        void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<PlayerMovement>();
            var game = GameManager.Instance;
            if (reached || !player || !game || !game.IsPlaying) return;
            Transform p = respawnPoint ? respawnPoint : transform;
            if (!game.RegisterCheckpoint(p.position, p.rotation, displayName)) return;
            reached = true;
            if (glowLight) glowLight.enabled = true;
            Vfx.SetGlow(this, glowColor * 2.2f);
            Vfx.Burst(transform.position + Vector3.up, glowColor, 24, 1.6f);
            AudioDirector.Instance.PlayAt(Sfx.Shimmer, transform.position, .7f);
            player.Heal(); game.ui.SetHealth(player.Health, player.maxHealth);
            game.ui.Notify("Resting place reached");
        }
    }
}
