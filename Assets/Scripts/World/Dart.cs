using UnityEngine;

namespace LostKingdom
{
    /// <summary>Projectile fired by a <see cref="DartTrap"/>; damages the player it passes through.</summary>
    public sealed class Dart : MonoBehaviour
    {
        Vector3 velocity; float life;
        public void Launch(Vector3 v, float seconds) { velocity = v; life = seconds; }

        void Update()
        {
            Vector3 step = velocity * Time.deltaTime;
            if (Physics.SphereCast(transform.position, .12f, velocity.normalized, out var hit, step.magnitude, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                var p = hit.collider.GetComponentInParent<PlayerMovement>();
                if (p && GameManager.Instance && GameManager.Instance.IsPlaying) p.Damage(1, transform.position - velocity.normalized, 4);
                Destroy(gameObject); return;
            }
            transform.position += step;
            life -= Time.deltaTime;
            if (life <= 0) Destroy(gameObject);
        }
    }
}
