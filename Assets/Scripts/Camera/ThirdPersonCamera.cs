using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// Orbiting third-person camera: mouse/stick look with sensitivity and invert settings, scroll zoom,
    /// collision against level geometry, optional gentle auto-follow when the player runs, shake, and a focus mode
    /// used by short in-game cinematics (crystal collection, mechanisms opening).
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 5.2f, minDistance = 2.2f, maxDistance = 8.5f;
        public float pivotHeight = 1.55f, shoulderOffset = .35f;
        public float minPitch = -25f, maxPitch = 68f;
        public LayerMask collisionMask = ~(1 << 2);
        [Tooltip("Drift behind the player while running without mouse input. Off: the view turns only with the mouse or stick.")]
        public bool autoFollow = true;

        float yaw, pitch = 16f, currentDistance, idleTime;
        float shakeUntil, shakeStrength;
        Transform focus; float focusDistance, focusOrbitSpeed, focusYaw;

        void Awake() { currentDistance = distance; }

        public void AddShake(float strength, float duration) { shakeStrength = Mathf.Max(shakeStrength, strength); shakeUntil = Time.unscaledTime + duration; }

        public void SnapBehindTarget()
        {
            if (!target) return;
            yaw = target.eulerAngles.y; pitch = 16f; currentDistance = distance;
            transform.position = Pivot() + Quaternion.Euler(pitch, yaw, 0) * Vector3.back * distance;
            transform.LookAt(Pivot());
        }

        /// <summary>Slowly orbits a point of interest until <see cref="ClearFocus"/> is called.</summary>
        public void SetFocus(Transform point, float orbitDistance, float orbitSpeed)
        {
            focus = point; focusDistance = orbitDistance; focusOrbitSpeed = orbitSpeed;
            Vector3 d = transform.position - point.position; d.y = 0;
            focusYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 180f;
        }

        public void ClearFocus() { focus = null; if (target) yaw = transform.eulerAngles.y; }

        Vector3 Pivot() => target.position + Vector3.up * pivotHeight;

        void LateUpdate()
        {
            if (!target) return;
            float dt = Time.unscaledDeltaTime;
            if (focus) { UpdateFocus(dt); return; }

            var game = GameManager.Instance;
            bool live = !game || game.IsPlaying;
            if (live)
            {
                Vector2 look = DemoInput.Look;
                float sens = GameSettings.Sensitivity * .11f;
                yaw += look.x * sens;
                pitch += look.y * sens * (GameSettings.InvertY ? 1 : -1);
                distance = Mathf.Clamp(distance - DemoInput.Zoom * .004f, minDistance, maxDistance);

                // When the player moves without touching the camera, drift gently behind them.
                idleTime = look.sqrMagnitude > .01f ? 0 : idleTime + dt;
                var mover = target.GetComponent<PlayerMovement>();
                if (autoFollow && mover && idleTime > 1.2f && mover.Velocity.sqrMagnitude > 4)
                {
                    float behind = Mathf.Atan2(mover.Velocity.x, mover.Velocity.z) * Mathf.Rad2Deg;
                    yaw = Mathf.LerpAngle(yaw, behind, 1 - Mathf.Exp(-.9f * dt));
                }
            }
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 pivot = Pivot() + rot * Vector3.right * shoulderOffset;
            Vector3 back = rot * Vector3.back;
            float wanted = distance;
            if (Physics.SphereCast(pivot, .25f, back, out RaycastHit hit, distance, collisionMask, QueryTriggerInteraction.Ignore))
                wanted = Mathf.Max(.45f, hit.distance - .1f);
            // Pull in fast when blocked, ease back out when clear.
            currentDistance = wanted < currentDistance ? wanted : Mathf.Lerp(currentDistance, wanted, 1 - Mathf.Exp(-4f * dt));

            Vector3 desired = pivot + back * currentDistance;
            transform.SetPositionAndRotation(desired, rot);
            ApplyShake();
        }

        void UpdateFocus(float dt)
        {
            focusYaw += focusOrbitSpeed * dt;
            Vector3 center = focus.position;
            Vector3 desired = center + Quaternion.Euler(12f, focusYaw, 0) * Vector3.back * focusDistance;
            if (Physics.Linecast(center, desired, out var hit, collisionMask, QueryTriggerInteraction.Ignore)) desired = hit.point + (center - desired).normalized * .3f;
            transform.position = Vector3.Lerp(transform.position, desired, 1 - Mathf.Exp(-3f * dt));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(center - transform.position), 1 - Mathf.Exp(-5f * dt));
            ApplyShake();
        }

        void ApplyShake()
        {
            if (Time.unscaledTime < shakeUntil) transform.position += Random.insideUnitSphere * shakeStrength;
            else shakeStrength = 0;
        }
    }
}
