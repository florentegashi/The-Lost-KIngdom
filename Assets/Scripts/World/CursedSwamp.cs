using UnityEngine;
namespace LostKingdom
{
    [RequireComponent(typeof(Collider))]
    public sealed class CursedSwamp : MonoBehaviour
    {
        void Awake() => GetComponent<Collider>().isTrigger = true;
        void OnTriggerEnter(Collider other)
        {
            if (!GameManager.Instance) return;
            var legacy = other.GetComponentInParent<PlayerMovement>();
            var realistic = other.GetComponentInParent<RealisticPlayerController>();
            var mixamo = other.GetComponentInParent<MixamoPlayerController>();
            if (!legacy && !realistic && !mixamo) return;
            if (FeedbackManager.Instance) FeedbackManager.Instance.Hazard();
            if (legacy) GameManager.Instance.RespawnAtCheckpoint(legacy);
            else if (realistic) GameManager.Instance.RespawnAtCheckpoint(realistic);
            else GameManager.Instance.RespawnAtCheckpoint(mixamo);
        }
    }
}
