using UnityEngine;
namespace LostKingdom
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class LevelExitPortal : MonoBehaviour
    {
        public GameObject activeVisuals;
        BoxCollider trigger;
        void Awake() { trigger = GetComponent<BoxCollider>(); trigger.isTrigger = true; trigger.enabled = false; if (activeVisuals) activeVisuals.SetActive(false); }
        public void Activate() { if (activeVisuals) activeVisuals.SetActive(true); if (trigger) trigger.enabled = true; }
        void OnTriggerEnter(Collider other)
        {
            if (!trigger || !trigger.enabled || !GameManager.Instance) return;
            if (other.GetComponentInParent<PlayerMovement>() || other.GetComponentInParent<RealisticPlayerController>() || other.GetComponentInParent<MixamoPlayerController>()) GameManager.Instance.CompleteLevel();
        }
    }
}
