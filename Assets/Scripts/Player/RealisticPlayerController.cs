using UnityEngine;

namespace LostKingdom
{
    /// <summary>CharacterController movement for a humanoid Animator (Speed, Grounded, VerticalSpeed, Jump, Land, Interact).</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class RealisticPlayerController : MonoBehaviour
    {
        public Transform cameraTransform;
        public Animator animator;
        public LayerMask groundMask = ~0;
        [Min(0)] public float walkSpeed = 4f, sprintSpeed = 6.5f, acceleration = 18f, turnSharpness = 14f;
        [Min(.1f)] public float jumpHeight = 1.5f;
        public float gravity = -24f;
        [Min(0)] public float coyoteTime = .15f, jumpBuffer = .15f, footstepInterval = .42f;
        public ParticleSystem footstepDust;
        public AudioSource audioSource;
        public AudioClip grassStep, woodStep, stoneStep, jumpClip, landClip;
        CharacterController controller; Vector3 planar, knockback; float vertical, coyote, buffered, stepClock; bool wasGrounded;
        static readonly int SpeedId = Animator.StringToHash("Speed"), GroundedId = Animator.StringToHash("Grounded"), VerticalId = Animator.StringToHash("VerticalSpeed"), JumpId = Animator.StringToHash("Jump"), LandId = Animator.StringToHash("Land"), InteractId = Animator.StringToHash("Interact");
        void Awake() { controller = GetComponent<CharacterController>(); if (!animator) animator = GetComponentInChildren<Animator>(); wasGrounded = controller.isGrounded; }
        public bool HasSafeGround()
        {
            if (!controller || !controller.isGrounded) return false;
            float bottom = controller.center.y - controller.height * .5f;
            Vector3 origin = transform.TransformPoint(new Vector3(controller.center.x, bottom + .22f, controller.center.z));
            return Physics.Raycast(origin, Vector3.down, out var hit, .34f, groundMask, QueryTriggerInteraction.Ignore) && hit.normal.y >= .65f;
        }
        void Update()
        {
            if (GameManager.Instance && !GameManager.Instance.IsPlaying) return;
            float dt = Time.deltaTime; bool grounded = controller.isGrounded;
            coyote = grounded ? coyoteTime : Mathf.Max(0, coyote - dt);
            if (DemoInput.Jump) buffered = jumpBuffer; else buffered = Mathf.Max(0, buffered - dt);
            Vector2 input = Vector2.ClampMagnitude(DemoInput.Move, 1);
            Vector3 forward = cameraTransform ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 direction = forward * input.y + right * input.x;
            bool sprint = DemoInput.Sprint && input.sqrMagnitude > .01f;
            planar = Vector3.MoveTowards(planar, direction * (sprint ? sprintSpeed : walkSpeed), acceleration * dt);
            if (direction.sqrMagnitude > .001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 1 - Mathf.Exp(-turnSharpness * dt));
            if (buffered > 0 && coyote > 0) { vertical = Mathf.Sqrt(jumpHeight * -2f * gravity); buffered = coyote = 0; grounded = false; Play(jumpClip); if (animator) animator.SetTrigger(JumpId); }
            if (grounded && vertical < 0) vertical = -2f;
            vertical += gravity * dt;
            knockback = Vector3.MoveTowards(knockback, Vector3.zero, 18f * dt);
            controller.Move((planar + knockback + Vector3.up * vertical) * dt);
            grounded = controller.isGrounded;
            if (grounded && !wasGrounded) { Play(landClip); if (animator) animator.SetTrigger(LandId); if (FeedbackManager.Instance) FeedbackManager.Instance.Land(Mathf.Abs(vertical)); }
            if (grounded && planar.magnitude > .8f) { stepClock += dt; if (stepClock >= footstepInterval / (sprint ? 1.3f : 1)) { stepClock = 0; Footstep(); } } else stepClock = 0;
            if (animator) { animator.SetFloat(SpeedId, planar.magnitude / sprintSpeed, .12f, dt); animator.SetBool(GroundedId, grounded); animator.SetFloat(VerticalId, vertical); }
            wasGrounded = grounded;
            if (transform.position.y < -10 && GameManager.Instance) GameManager.Instance.HandlePlayerFall(this);
        }
        void Footstep() { if (Physics.Raycast(transform.position + Vector3.up * .15f, Vector3.down, out var hit, 1.5f, groundMask, QueryTriggerInteraction.Ignore)) { string n = hit.collider.sharedMaterial ? hit.collider.sharedMaterial.name.ToLowerInvariant() : hit.collider.tag.ToLowerInvariant(); Play(n.Contains("wood") ? woodStep : n.Contains("stone") ? stoneStep : grassStep); if (footstepDust) { footstepDust.transform.position = hit.point; footstepDust.Play(); } } }
        void Play(AudioClip clip) { if (audioSource && clip) audioSource.PlayOneShot(clip); }
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var platform = hit.collider.GetComponentInParent<CrumblingPlatform>(); if (platform && hit.normal.y > .55f) platform.StepOn();
            var obstacle = hit.collider.GetComponentInParent<SwingingObstacle>(); if (obstacle) obstacle.Hit(transform);
        }
        public void TriggerInteract() { if (animator) animator.SetTrigger(InteractId); }
        public void ApplyKnockback(Vector3 impulse) { knockback += impulse; vertical = Mathf.Max(vertical, impulse.y); }
        public void Teleport(Vector3 position) { controller.enabled = false; transform.position = position; Physics.SyncTransforms(); controller.enabled = true; planar = knockback = Vector3.zero; vertical = 0; coyote = buffered = stepClock = 0; wasGrounded = false; }
    }
}
