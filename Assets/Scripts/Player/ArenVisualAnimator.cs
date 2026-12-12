using UnityEngine;

namespace LostKingdom
{
    /// <summary>Small presentation-only motion for Aren's clothing and gear.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class ArenVisualAnimator : MonoBehaviour
    {
        public Transform chest;
        public Transform cloak;
        public Transform backpack;

        Vector3 chestScale;
        Quaternion cloakRest;
        Quaternion packRest;
        PlayerMovement movement;
        CharacterController body;

        void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            body = GetComponent<CharacterController>();
            if (chest) chestScale = chest.localScale;
            if (cloak) cloakRest = cloak.localRotation;
            if (backpack) packRest = backpack.localRotation;
        }

        void LateUpdate()
        {
            if (!movement || !GameManager.Instance || !GameManager.Instance.IsPlaying) return;
            float dt = Time.deltaTime;
            float move = DemoInput.Move.magnitude;
            float airborne = body && !body.isGrounded ? 1f : 0f;
            float breath = Mathf.Sin(Time.time * 2.1f) * .006f * (1f - move);
            if (chest)
            {
                Vector3 target = chestScale + Vector3.up * breath;
                chest.localScale = Vector3.Lerp(chest.localScale, target, 1f - Mathf.Exp(-8f * dt));
            }
            float gait = Mathf.Sin(Time.time * (DemoInput.Sprint ? 12f : 7.5f)) * move;
            float wind = Mathf.Sin(Time.time * 1.35f + .7f);
            if (cloak)
            {
                Quaternion target = cloakRest * Quaternion.Euler(2f + airborne * 7f, wind * 2.2f + gait * 2f, wind * 1.4f);
                cloak.localRotation = Quaternion.Slerp(cloak.localRotation, target, 1f - Mathf.Exp(-5f * dt));
            }
            if (backpack)
            {
                Quaternion target = packRest * Quaternion.Euler(airborne * -3f + gait * .8f, 0f, -gait * .7f);
                backpack.localRotation = Quaternion.Slerp(backpack.localRotation, target, 1f - Mathf.Exp(-8f * dt));
            }
        }
    }
}
