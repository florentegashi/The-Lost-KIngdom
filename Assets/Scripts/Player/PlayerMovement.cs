using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// Third-person adventurer controller: camera-relative movement with acceleration, sprint, a single
    /// realistic jump with coyote time and buffering, moving-platform riding, pushing heavy blocks,
    /// health with hit reactions, and Animator parameters for the humanoid character.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        public static PlayerMovement Instance { get; private set; }

        public Transform cameraTransform;
        public Animator animator;

        [Header("Movement")]
        [Min(0f)] public float walkSpeed = 3.6f, runSpeed = 6.4f;
        [Min(0f)] public float acceleration = 22f, airControl = .45f;
        [Min(0f)] public float turnSharpness = 13f;
        [Header("Jump")]
        [Min(.1f)] public float jumpHeight = 1.35f;
        public float gravity = -22f;
        [Min(0)] public float coyoteTime = .14f, jumpBufferTime = .15f;
        [Header("Health")]
        [Min(1)] public int maxHealth = 3;
        public float killHeight = -25f;

        public int Health { get; private set; }
        public bool IsGrounded => controller && controller.isGrounded;
        public bool Busy => busyUntil > Time.time;
        public Vector3 Velocity => planar + Vector3.up * vertical;

        CharacterController controller;
        Vector3 planar, knockback;
        float vertical, coyote, buffer, stepClock, busyUntil, invulnerableUntil, airTime;
        bool wasGrounded = true;
        Transform platform; Vector3 platformLocalPos; Quaternion platformLastRot;

        static readonly int SpeedId = Animator.StringToHash("Speed"), GroundedId = Animator.StringToHash("Grounded"), VerticalId = Animator.StringToHash("VerticalSpeed"),
            JumpId = Animator.StringToHash("Jump"), LandId = Animator.StringToHash("Land"), InteractId = Animator.StringToHash("Interact"), CollectId = Animator.StringToHash("Collect"),
            HitId = Animator.StringToHash("Hit"), DeadId = Animator.StringToHash("Dead");

        void Awake()
        {
            Instance = this;
            controller = GetComponent<CharacterController>();
            controller.minMoveDistance = 0; controller.enableOverlapRecovery = true;
            if (!animator) animator = GetComponentInChildren<Animator>();
            Health = maxHealth;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public bool HasSafeGround()
        {
            if (!controller || !controller.isGrounded) return false;
            Vector3 origin = transform.position + Vector3.up * .25f;
            return Physics.SphereCast(origin, controller.radius * .6f, Vector3.down, out var hit, .45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                   && hit.normal.y > .7f && hit.collider.GetComponentInParent<IUnsafeGround>() == null;
        }

        void Update()
        {
            var game = GameManager.Instance;
            bool canAct = game && game.IsPlaying && !Busy && Health > 0;
            float dt = Time.deltaTime;
            if (game && game.State == GameManager.GameState.Paused) return;

            RidePlatform();

            bool grounded = controller.isGrounded;
            coyote = grounded ? coyoteTime : Mathf.Max(0, coyote - dt);
            if (canAct && DemoInput.Jump) buffer = jumpBufferTime; else buffer = Mathf.Max(0, buffer - dt);

            Vector2 input = canAct ? Vector2.ClampMagnitude(DemoInput.Move, 1) : Vector2.zero;
            Vector3 forward = cameraTransform ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized : transform.forward;
            if (forward.sqrMagnitude < .01f) forward = transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 direction = forward * input.y + right * input.x;
            bool sprint = canAct && DemoInput.Sprint && input.sqrMagnitude > .1f;
            Vector3 target = direction * (sprint ? runSpeed : walkSpeed);
            float accel = acceleration * (grounded ? 1 : airControl);
            planar = Vector3.MoveTowards(planar, target, accel * dt);

            if (direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 1 - Mathf.Exp(-turnSharpness * dt));

            if (buffer > 0 && coyote > 0)
            {
                vertical = Mathf.Sqrt(jumpHeight * -2f * gravity);
                buffer = coyote = 0; grounded = false; platform = null;
                if (animator) animator.SetTrigger(JumpId);
                AudioDirector.Instance?.PlayAt(Sfx.Jump, transform.position, .55f, Random.Range(.95f, 1.05f));
            }
            if (grounded && vertical < 0) vertical = -3f;
            vertical = Mathf.Max(vertical + gravity * dt, -40f);
            knockback = Vector3.MoveTowards(knockback, Vector3.zero, 16f * dt);

            controller.Move((planar + knockback + Vector3.up * vertical) * dt);
            if ((controller.collisionFlags & CollisionFlags.Above) != 0 && vertical > 0) vertical = 0;
            grounded = controller.isGrounded;

            airTime = grounded ? 0 : airTime + dt;
            if (grounded && !wasGrounded)
            {
                float impact = -vertical;
                if (animator) animator.SetTrigger(LandId);
                AudioDirector.Instance?.PlayAt(Sfx.Land, transform.position, Mathf.Clamp01(.3f + impact * .05f));
                if (impact > 9 && game && game.cameraRig) game.cameraRig.AddShake(.06f, .15f);
            }
            if (grounded && planar.magnitude > .8f)
            {
                stepClock += dt * planar.magnitude;
                if (stepClock >= 2.1f) { stepClock = 0; Footstep(); }
            }
            wasGrounded = grounded;

            if (animator)
            {
                animator.SetFloat(SpeedId, Mathf.Clamp01(planar.magnitude / runSpeed), .1f, dt);
                animator.SetBool(GroundedId, grounded || airTime < .12f);
                animator.SetFloat(VerticalId, vertical);
            }

            if (transform.position.y < killHeight && game) game.PlayerFell();
        }

        void RidePlatform()
        {
            // Follow whatever kinematic platform we stand on (moving platforms, rotating rings).
            if (platform)
            {
                Vector3 newWorld = platform.TransformPoint(platformLocalPos);
                Vector3 delta = newWorld - transform.position;
                Quaternion rotDelta = platform.rotation * Quaternion.Inverse(platformLastRot);
                if (delta.sqrMagnitude > 0 && delta.sqrMagnitude < 4) controller.Move(delta);
                transform.rotation = Quaternion.Euler(0, rotDelta.eulerAngles.y, 0) * transform.rotation;
            }
            platform = null;
            if (!controller.isGrounded) return;
            if (Physics.Raycast(transform.position + Vector3.up * .3f, Vector3.down, out var hit, .6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var mover = hit.collider.GetComponentInParent<MovingPlatform>();
                if (mover)
                {
                    platform = mover.transform;
                    platformLocalPos = platform.InverseTransformPoint(transform.position);
                    platformLastRot = platform.rotation;
                }
            }
        }

        void LateUpdate()
        {
            if (platform) { platformLocalPos = platform.InverseTransformPoint(transform.position); platformLastRot = platform.rotation; }
        }

        void Footstep()
        {
            if (!Physics.Raycast(transform.position + Vector3.up * .3f, Vector3.down, out var hit, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            string n = (hit.collider.sharedMaterial ? hit.collider.sharedMaterial.name : hit.collider.name).ToLowerInvariant();
            bool stone = n.Contains("stone") || n.Contains("rock") || n.Contains("ledge") || n.Contains("plate") || n.Contains("floor") || n.Contains("stair") || n.Contains("bridge") || n.Contains("platform");
            AudioDirector.Instance?.PlayAt(stone ? Sfx.FootstepStone : Sfx.Footstep, hit.point, stone ? .32f : .4f, Random.Range(.88f, 1.12f), 18);
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var crumbling = hit.collider.GetComponentInParent<CrumblingPlatform>(); if (crumbling && hit.normal.y > .55f) crumbling.StepOn();
            var obstacle = hit.collider.GetComponentInParent<SwingingObstacle>(); if (obstacle) obstacle.Hit(transform);
            var hazard = hit.collider.GetComponentInParent<Hazard>(); if (hazard) hazard.Touch(hit.collider);
            var push = hit.collider.GetComponentInParent<PushableBlock>();
            if (push && Mathf.Abs(hit.normal.y) < .3f && controller.isGrounded && planar.magnitude > .5f) push.Push(-hit.normal, this);
        }

        // ---------------- public API ----------------
        public void TriggerInteract(float lockSeconds = .6f) { if (animator) animator.SetTrigger(InteractId); Lock(lockSeconds); }
        public void TriggerCollect(float lockSeconds = 1.4f) { if (animator) animator.SetTrigger(CollectId); Lock(lockSeconds); }
        public void Lock(float seconds) { busyUntil = Mathf.Max(busyUntil, Time.time + seconds); planar = Vector3.zero; }
        public void FaceTowards(Vector3 point) { Vector3 d = point - transform.position; d.y = 0; if (d.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(d); }
        public void ApplyKnockback(Vector3 impulse) { knockback += new Vector3(impulse.x, 0, impulse.z); vertical = Mathf.Max(vertical, impulse.y); }

        /// <summary>Deals damage; returns false while briefly invulnerable after a previous hit.</summary>
        public bool Damage(int amount, Vector3 from, float push = 6f)
        {
            if (Health <= 0 || Time.time < invulnerableUntil) return false;
            invulnerableUntil = Time.time + 1.1f;
            Health = Mathf.Max(0, Health - amount);
            Vector3 dir = transform.position - from; dir.y = 0;
            if (dir.sqrMagnitude < .01f) dir = -transform.forward;
            ApplyKnockback(dir.normalized * push + Vector3.up * 3.5f);
            if (animator) { animator.SetTrigger(HitId); }
            AudioDirector.Instance?.PlayAt(Sfx.Hurt, transform.position, .8f);
            var game = GameManager.Instance;
            if (game) game.OnPlayerDamaged(Health);
            if (Health <= 0 && animator) animator.SetBool(DeadId, true);
            return true;
        }

        public void Heal() { Health = maxHealth; if (animator) animator.SetBool(DeadId, false); }

        public void Teleport(Vector3 position, Quaternion? rotation = null)
        {
            controller.enabled = false;
            transform.position = position;
            if (rotation.HasValue) transform.rotation = rotation.Value;
            Physics.SyncTransforms();
            controller.enabled = true;
            planar = knockback = Vector3.zero; vertical = 0; coyote = buffer = 0; platform = null; wasGrounded = true;
        }

        public void Respawn(Vector3 position) => Teleport(position);
    }

    /// <summary>Marker for colliders that must never become a respawn point (hazards, crumbling stones).</summary>
    public interface IUnsafeGround { }
}
