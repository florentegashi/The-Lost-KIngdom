using UnityEngine;

namespace LostKingdom
{
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 6f;
        float yaw, pitch = 22f;
        float shakeUntil, shakeStrength;
        public void AddShake(float strength, float duration) { shakeStrength = Mathf.Max(shakeStrength, strength); shakeUntil = Time.unscaledTime + duration; }
        void LateUpdate()
        {
            if (!target) return;
            var game = GameManager.Instance;
            if (game && game.IsPlaying)
            {
                yaw += DemoInput.Look.x * .12f * PlayerPrefs.GetFloat("Sensitivity", 1f);
                pitch = Mathf.Clamp(pitch - DemoInput.Look.y * .12f * PlayerPrefs.GetFloat("Sensitivity", 1f), -15, 65);
            }
            else if (game && game.State == GameManager.GameState.Menu)
                yaw += Time.unscaledDeltaTime * 2.5f;
            Vector3 pivot = target.position + Vector3.up * 1.45f;
            Vector3 offset = Quaternion.Euler(pitch, yaw, 0) * Vector3.back;
            float safeDistance = distance;
            // Player lives on Ignore Raycast, so this cast cannot hit Aren himself.
            if (Physics.SphereCast(pivot, .23f, offset, out RaycastHit hit, distance, ~((1 << 2)), QueryTriggerInteraction.Ignore))
                safeDistance = Mathf.Max(.3f, hit.distance - .15f);
            Vector3 desired = pivot + offset * safeDistance;
            if (Time.unscaledTime < shakeUntil) desired += Random.insideUnitSphere * shakeStrength;
            else shakeStrength = 0;
            transform.position = Vector3.Lerp(transform.position, desired, 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime));
            transform.LookAt(pivot);
        }
    }
}
