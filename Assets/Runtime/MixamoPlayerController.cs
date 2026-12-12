using UnityEngine;

namespace LostKingdom
{
    /// <summary>Camera-relative CharacterController locomotion for a Humanoid/Mixamo Animator.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class MixamoPlayerController : MonoBehaviour
    {
        public Transform cameraTransform;
        public Animator animator;
        public LayerMask groundMask = ~0;
        [Min(.1f)] public float walkSpeed = 3.5f, runSpeed = 6f, acceleration = 18f, turnSharpness = 14f;
        [Min(.1f)] public float jumpHeight = 1.4f;
        public float gravity = -22f;
        [Min(0)] public float coyoteTime = .16f, footstepInterval = .42f;
        public AudioSource audioSource;
        public AudioClip grassStep, woodStep, stoneStep, jumpClip, landClip;
        public ParticleSystem dustPuff;

        CharacterController body;
        Vector3 planarVelocity;
        Vector3 knockback;
        Vector3 initialSpawn;
        float verticalVelocity, coyoteRemaining, footstepClock;
        bool wasGrounded, collectTriggerActive;
        static readonly int Speed = Animator.StringToHash("Speed");
        static readonly int Grounded = Animator.StringToHash("IsGrounded");
        static readonly int Jump = Animator.StringToHash("Jump");
        static readonly int Collect = Animator.StringToHash("Collect");

        void Awake()
        {
            body = GetComponent<CharacterController>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (!cameraTransform && Camera.main) cameraTransform = Camera.main.transform;
            initialSpawn = transform.position;
            wasGrounded = body.isGrounded;
        }

        void Update()
        {
            if (GameManager.Instance && !GameManager.Instance.IsPlaying) return;
            float dt = Time.deltaTime;
            bool grounded = body.isGrounded;
            coyoteRemaining = grounded ? coyoteTime : Mathf.Max(0, coyoteRemaining - dt);

            Vector2 input = DemoInput.Move;
            Vector3 forward = cameraTransform ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 direction = forward * input.y + right * input.x;
            bool sprinting = DemoInput.Sprint && input.sqrMagnitude > .01f;
            float targetSpeed = sprinting ? runSpeed : walkSpeed;
            planarVelocity = Vector3.MoveTowards(planarVelocity, direction * targetSpeed, acceleration * dt);
            if (direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 1f - Mathf.Exp(-turnSharpness * dt));

            if (DemoInput.Jump && coyoteRemaining > 0)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                coyoteRemaining = 0;
                grounded = false;
                Play(jumpClip);
                if (animator) animator.SetTrigger(Jump);
            }
            if (grounded && verticalVelocity < 0) verticalVelocity = -2f;
            verticalVelocity += gravity * dt;
            knockback = Vector3.MoveTowards(knockback, Vector3.zero, 18f * dt);
            body.Move((planarVelocity + knockback + Vector3.up * verticalVelocity) * dt);
            grounded = body.isGrounded;
            if (grounded && !wasGrounded) Play(landClip);

            float horizontalSpeed = new Vector3(planarVelocity.x, 0, planarVelocity.z).magnitude;
            if (grounded && horizontalSpeed > .65f)
            {
                footstepClock += dt;
                float interval = footstepInterval * (sprinting ? .76f : 1f);
                if (footstepClock >= interval) { footstepClock = 0; PlayFootstep(); }
            }
            else footstepClock = 0;

            if (animator)
            {
                animator.SetFloat(Speed, horizontalSpeed / Mathf.Max(.01f, runSpeed), .1f, dt);
                animator.SetBool(Grounded, grounded);
            }
            wasGrounded = grounded;
            if (transform.position.y < -10)
            {
                if (GameManager.Instance) GameManager.Instance.HandlePlayerFall(this);
                else Teleport(initialSpawn);
            }
        }

        void PlayFootstep()
        {
            if (!Physics.Raycast(transform.position + Vector3.up * .2f, Vector3.down, out RaycastHit hit, 1.6f, groundMask, QueryTriggerInteraction.Ignore)) return;
            string materialName = hit.collider.sharedMaterial ? hit.collider.sharedMaterial.name.ToLowerInvariant() : string.Empty;
            string surface = (hit.collider.tag + " " + LayerMask.LayerToName(hit.collider.gameObject.layer) + " " + materialName).ToLowerInvariant();
            AudioClip clip = surface.Contains("wood") ? woodStep : (surface.Contains("stone") || surface.Contains("rock")) ? stoneStep : grassStep;
            Play(clip);
            if (dustPuff)
            {
                dustPuff.transform.position = hit.point;
                dustPuff.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
                dustPuff.Play();
            }
        }

        void Play(AudioClip clip) { if (audioSource && clip) audioSource.PlayOneShot(clip); }

        public bool HasSafeGround()
        {
            if (!body || !body.isGrounded) return false;
            float bottom = body.center.y - body.height * .5f;
            Vector3 origin = transform.TransformPoint(new Vector3(body.center.x, bottom + .22f, body.center.z));
            return Physics.Raycast(origin, Vector3.down, out var hit, .34f, groundMask, QueryTriggerInteraction.Ignore) && hit.normal.y >= .65f;
        }

        public void ApplyKnockback(Vector3 impulse)
        {
            knockback += impulse;
            verticalVelocity = Mathf.Max(verticalVelocity, impulse.y);
        }

        // Optional Animation Event hooks. Place FootstepEvent on Mixamo walk/run clips.
        public void FootstepEvent() { PlayFootstep(); }
        public void CollectEvent() { if (animator) animator.SetTrigger(Collect); }
        public void SetCollecting(bool active)
        {
            if (active && !collectTriggerActive && animator) animator.SetTrigger(Collect);
            collectTriggerActive = active;
        }

        public void Teleport(Vector3 position)
        {
            body.enabled = false;
            transform.position = position;
            Physics.SyncTransforms();
            body.enabled = true;
            planarVelocity = Vector3.zero;
            knockback = Vector3.zero;
            verticalVelocity = 0;
            coyoteRemaining = footstepClock = 0;
            wasGrounded = false;
        }
    }
}
