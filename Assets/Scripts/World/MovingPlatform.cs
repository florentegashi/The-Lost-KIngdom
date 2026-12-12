using UnityEngine;

namespace LostKingdom
{
    /// <summary>Kinematic platform moving between waypoints (ping-pong). Can start dormant and be activated by a mechanism.</summary>
    public sealed class MovingPlatform : MonoBehaviour, IActivatable, IResettable
    {
        public Vector3[] localWaypoints = { Vector3.zero, new Vector3(0, 0, 6) };
        public float speed = 2f, pause = 1f;
        public bool running = true;

        Vector3 origin; int index, direction = 1; float wait; bool startRunning;

        void Awake() { origin = transform.position; startRunning = running; }
        public void Activate() { if (!running) { running = true; AudioDirector.Instance.PlayAt(Sfx.MechanismClunk, transform.position, .8f); } }
        public void ResetState() { if (!startRunning) { running = false; transform.position = origin; index = 0; direction = 1; } }

        void FixedUpdate()
        {
            if (!running || localWaypoints.Length < 2) return;
            if (wait > 0) { wait -= Time.fixedDeltaTime; return; }
            Vector3 target = origin + localWaypoints[index];
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.fixedDeltaTime);
            if ((transform.position - target).sqrMagnitude < .0001f)
            {
                wait = pause;
                if (index + direction >= localWaypoints.Length || index + direction < 0) direction = -direction;
                index += direction;
            }
        }

        void OnDrawGizmosSelected()
        {
            Vector3 o = Application.isPlaying ? origin : transform.position;
            Gizmos.color = Color.cyan;
            for (int i = 0; i + 1 < localWaypoints.Length; i++) Gizmos.DrawLine(o + localWaypoints[i], o + localWaypoints[i + 1]);
        }
    }
}
