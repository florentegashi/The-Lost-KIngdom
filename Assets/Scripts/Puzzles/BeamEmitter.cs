using UnityEngine;

namespace LostKingdom
{
    /// <summary>A shaft of sunlight through a temple opening. Traced each frame; mirrors redirect it and receivers drink it.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class BeamEmitter : MonoBehaviour
    {
        public float maxDistance = 60f;
        public int maxBounces = 6;
        public LayerMask mask = ~(1 << 2);
        public Light impactLight;
        LineRenderer line;
        readonly Vector3[] points = new Vector3[8];

        void Awake() { line = GetComponent<LineRenderer>(); line.useWorldSpace = true; }

        void LateUpdate()
        {
            Vector3 origin = transform.position, dir = transform.forward;
            int count = 0; points[count++] = origin;
            BeamReceiver receiver = null;
            for (int bounce = 0; bounce <= maxBounces && count < points.Length; bounce++)
            {
                if (!Physics.Raycast(origin, dir, out var hit, maxDistance, mask, QueryTriggerInteraction.Ignore)) { points[count++] = origin + dir * maxDistance; break; }
                points[count++] = hit.point;
                var mirror = hit.collider.GetComponentInParent<BeamMirror>();
                if (mirror && mirror.reflective == hit.collider)
                {
                    dir = Vector3.Reflect(dir, mirror.reflective.transform.forward * Mathf.Sign(Vector3.Dot(-dir, mirror.reflective.transform.forward)));
                    dir.y = 0; dir.Normalize();
                    origin = hit.point + dir * .02f;
                    continue;
                }
                receiver = hit.collider.GetComponentInParent<BeamReceiver>();
                break;
            }
            line.positionCount = count;
            line.SetPositions(points);
            if (impactLight) impactLight.transform.position = points[count - 1] - dir * .3f;
            if (receiver) receiver.Feed(Time.deltaTime);
        }
    }
}
