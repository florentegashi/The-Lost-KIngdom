using UnityEngine;
namespace LostKingdom
{
    public sealed class SwingingObstacle : MonoBehaviour
    {
        public Vector3 swingAxis = Vector3.forward; [Min(0)] public float angle = 40, frequency = 1.2f, knockback = 9, lift = 3;
        Quaternion rest;
        float nextHitTime;
        void Awake() => rest = transform.localRotation;
        void Update() { float a = Mathf.Sin(Time.time * frequency * Mathf.PI * 2) * angle; transform.localRotation = rest * Quaternion.AngleAxis(a, swingAxis.normalized); }
        void OnCollisionEnter(Collision hit) { Hit(hit.collider.transform); }
        public void Hit(Transform playerTransform)
        {
            if (Time.time < nextHitTime || !playerTransform) return;
            nextHitTime = Time.time + .65f;
            Vector3 direction = (playerTransform.position - transform.position).normalized;
            Vector3 impulse = (direction + Vector3.up * .35f) * knockback + Vector3.up * lift;
            var p = playerTransform.GetComponentInParent<RealisticPlayerController>();
            var mixamo = playerTransform.GetComponentInParent<MixamoPlayerController>();
            if (p) p.ApplyKnockback(impulse); else if (mixamo) mixamo.ApplyKnockback(impulse); else { var legacy = playerTransform.GetComponentInParent<PlayerMovement>(); if (legacy) legacy.ApplyKnockback(impulse); else return; }
            if (FeedbackManager.Instance) FeedbackManager.Instance.Hazard();
        }
    }
}
