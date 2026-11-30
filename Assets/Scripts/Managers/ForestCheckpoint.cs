using UnityEngine;

namespace LostKingdom
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ForestCheckpoint : MonoBehaviour
    {
        public string checkpointName = "Forest trail";
        bool activated;
        void Reset() => GetComponent<BoxCollider>().isTrigger = true;
        void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<PlayerMovement>();
            var modern = other.GetComponentInParent<RealisticPlayerController>();
            var mixamo = other.GetComponentInParent<MixamoPlayerController>();
            if ((!player && !modern && !mixamo) || !GameManager.Instance || !GameManager.Instance.IsPlaying || activated) return;
            bool grounded = player ? player.HasSafeGround() : modern ? modern.HasSafeGround() : mixamo.HasSafeGround();
            if (!grounded) return;
            Transform target = player ? player.transform : modern ? modern.transform : mixamo.transform;
            if (!GameManager.Instance.RegisterCheckpoint(target.position, checkpointName)) return;
            activated = true;
            if (FeedbackManager.Instance) FeedbackManager.Instance.Checkpoint();
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", new Color(.2f, .95f, .65f) * 2f); renderer.SetPropertyBlock(block);
            }
        }
    }
}
