using UnityEngine;
namespace LostKingdom
{
    [RequireComponent(typeof(Collider))]
    public sealed class CheckpointSystem : MonoBehaviour
    {
        public Transform respawnPoint; public Renderer runeRenderer; public Color activeColor = new Color(.2f, 1f, .75f); public Light runeLight;
        bool activated;
        void Awake() { GetComponent<Collider>().isTrigger = true; SetGlow(false); }
        void OnTriggerEnter(Collider other)
        {
            var p = other.GetComponentInParent<RealisticPlayerController>();
            var mixamo = other.GetComponentInParent<MixamoPlayerController>();
            Transform player = p ? p.transform : mixamo ? mixamo.transform : null;
            bool grounded = p ? p.HasSafeGround() : mixamo && mixamo.HasSafeGround();
            if (!player || activated || !GameManager.Instance || !GameManager.Instance.IsPlaying || !grounded) return;
            if (!GameManager.Instance.RegisterCheckpoint(respawnPoint ? respawnPoint.position : player.position, gameObject.name)) return;
            activated = true; SetGlow(true); if (FeedbackManager.Instance) FeedbackManager.Instance.Checkpoint();
        }
        void SetGlow(bool on) { if (runeRenderer) foreach (var m in runeRenderer.materials) { if (m.HasProperty("_EmissionColor")) { if (on) m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", on ? activeColor * 2.5f : Color.black); } } if (runeLight) runeLight.enabled = on; }
    }
}
