using UnityEngine;

namespace LostKingdom
{
    /// <summary>Heavy stone block the adventurer can shove along the ground (one axis at a time) onto pressure plates.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PushableBlock : MonoBehaviour, IResettable
    {
        public float speed = 1.4f;
        public LayerMask blockingMask = ~(1 << 2);
        Vector3 home; float lastSound; BoxCollider box;

        void Awake()
        {
            home = transform.position; box = GetComponent<BoxCollider>();
            // Pressure plates are triggers: they only notice a moved collider that has a (kinematic) rigidbody.
            var rb = GetComponent<Rigidbody>(); if (!rb) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false; rb.interpolation = RigidbodyInterpolation.None;
        }
        public void ResetState() { transform.position = home; }

        public void Push(Vector3 direction, PlayerMovement by)
        {
            direction.y = 0;
            direction = Mathf.Abs(direction.x) > Mathf.Abs(direction.z) ? new Vector3(Mathf.Sign(direction.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(direction.z));
            float step = speed * Time.deltaTime;
            Vector3 half = Vector3.Scale(box.size, transform.lossyScale) * .5f * .96f;
            Vector3 center = transform.TransformPoint(box.center);
            if (Physics.BoxCast(center + Vector3.up * .05f, half, direction, out var hit, transform.rotation, step + .03f, blockingMask, QueryTriggerInteraction.Ignore) && hit.collider != box) return;
            // Keep the block on the ground: no pushing off ledges.
            if (!Physics.Raycast(center + direction * (half.x + .2f), Vector3.down, half.y + .6f, blockingMask, QueryTriggerInteraction.Ignore)) return;
            transform.position += direction * step;
            if (Time.time - lastSound > .45f) { lastSound = Time.time; AudioDirector.Instance.PlayAt(Sfx.StoneGrind, transform.position, .45f, Random.Range(.85f, 1f), 20); }
        }
    }
}
