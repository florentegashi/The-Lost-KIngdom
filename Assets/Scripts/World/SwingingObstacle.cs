using UnityEngine;

namespace LostKingdom
{
    /// <summary>Pendulum blade or log: swings around its local axis and knocks the player back on contact.</summary>
    public sealed class SwingingObstacle : MonoBehaviour
    {
        public Vector3 swingAxis = Vector3.forward;
        [Min(0)] public float angle = 55, frequency = .45f, knockback = 9, phase;
        public int damage = 1;
        Quaternion rest; float lastSign;

        void Awake() => rest = transform.localRotation;

        void Update()
        {
            float s = Mathf.Sin((Time.time * frequency + phase) * Mathf.PI * 2);
            transform.localRotation = rest * Quaternion.AngleAxis(s * angle, swingAxis.normalized);
            float c = Mathf.Cos((Time.time * frequency + phase) * Mathf.PI * 2);
            if (Mathf.Sign(c) != lastSign && Mathf.Abs(s) < .2f)
            {
                var p = PlayerMovement.Instance;
                if (p && (p.transform.position - transform.position).sqrMagnitude < 225) AudioDirector.Instance.PlayAt(Sfx.Whoosh, transform.position, .35f, 1.1f, 18);
            }
            lastSign = Mathf.Sign(c);
        }

        void OnTriggerEnter(Collider other) { var p = other.GetComponentInParent<PlayerMovement>(); if (p) Hit(p.transform); }
        void OnCollisionEnter(Collision c) { var p = c.collider.GetComponentInParent<PlayerMovement>(); if (p) Hit(p.transform); }

        public void Hit(Transform playerTransform)
        {
            var p = playerTransform ? playerTransform.GetComponentInParent<PlayerMovement>() : null;
            if (!p || !GameManager.Instance || !GameManager.Instance.IsPlaying) return;
            p.Damage(damage, transform.position - transform.up * 2f, knockback);
        }
    }
}
