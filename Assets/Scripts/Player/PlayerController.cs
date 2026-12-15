using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// 2D platformer character controller.
    ///
    /// Uses a dynamic Rigidbody2D so all movement is resolved by Box2D: the
    /// controller only ever *asks* for a horizontal velocity and a jump impulse,
    /// which keeps the player colliding correctly with every platform, crate and
    /// hazard instead of teleporting through them.
    ///
    /// Controls: A / D or Left / Right arrows to move, Space or W to jump.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CapsuleCollider2D))]
    [AddComponentMenu("Platformer/Player Controller")]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [Tooltip("Top running speed in world units per second. Kept modest: the tower is "
                 + "only 13 units wide, so a faster character overshoots every ledge.")]
        [SerializeField] private float moveSpeed = 6.5f;

        [Tooltip("How quickly the character reaches top speed on the ground.")]
        [SerializeField] private float groundAcceleration = 70f;

        [Tooltip("How quickly the character stops on the ground.")]
        [SerializeField] private float groundDeceleration = 80f;

        [Tooltip("Air control. Lower than ground acceleration so jumps can be steered.")]
        [SerializeField] private float airAcceleration = 30f;

        [Tooltip("Air deceleration, keeps the character from drifting when no key is held.")]
        [SerializeField] private float airDeceleration = 18f;

        [Header("Jumping")]
        [Tooltip("Peak height of a full jump, in world units. Force is derived from gravity.")]
        [SerializeField] private float jumpHeight = 6.5f;

        [Tooltip("Extra multiplier on top of the project gravity while rising.")]
        [SerializeField] private float riseGravityMultiplier = 1f;

        [Tooltip("Gravity multiplier once the jump button is released early (short hop).")]
        [SerializeField] private float shortHopGravityMultiplier = 2.4f;

        [Tooltip("Gravity multiplier while falling, gives the arc a snappier feel.")]
        [SerializeField] private float fallGravityMultiplier = 1.5f;

        [Tooltip("Grace period after walking off a ledge where a jump is still allowed.")]
        [SerializeField] private float coyoteTime = 0.12f;

        [Tooltip("How early a jump press is remembered before landing.")]
        [SerializeField] private float jumpBufferTime = 0.13f;

        [Tooltip("Terminal velocity, stops the character accelerating forever.")]
        [SerializeField] private float maxFallSpeed = 30f;

        [Header("Ground Detection")]
        [Tooltip("Layers that count as standable ground.")]
        [SerializeField] private LayerMask groundMask;

        [Tooltip("Size of the foot sensor, in local units.")]
        [SerializeField] private Vector2 groundCheckSize = new Vector2(0.56f, 0.14f);

        [Tooltip("Vertical offset of the foot sensor from the body origin.")]
        [SerializeField] private float groundCheckOffset = -0.80f;

        [Header("References")]
        [SerializeField] private PlayerVisual visual;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private AudioClip jumpClip;
        [SerializeField] private AudioClip landClip;

        // --- runtime state -------------------------------------------------
        private Rigidbody2D body;
        private CapsuleCollider2D capsule;
        private float lastGroundedTime = -999f;
        private float lastJumpPressedTime = -999f;
        private float jumpVelocity;
        private bool jumpHeldLastFrame;
        private bool wasGroundedLastFrame;
        private Vector2 surfaceVelocity;

        /// <summary>True while the foot sensor overlaps a standable surface.</summary>
        public bool IsGrounded { get; private set; }

        /// <summary>-1 left, +1 right, 0 idle. Drives the animation state.</summary>
        public int FacingDirection { get; private set; }

        /// <summary>Set to false to freeze the player (level complete, cutscene).</summary>
        public bool ControlEnabled { get; set; } = true;

        /// <summary>A frame of input, used by the scripted-input override below.</summary>
        public struct InputFrame
        {
            public float Horizontal;
            public bool JumpPressed;
            public bool JumpHeld;

            public InputFrame(float horizontal, bool jumpPressed, bool jumpHeld)
            {
                Horizontal = horizontal;
                JumpPressed = jumpPressed;
                JumpHeld = jumpHeld;
            }
        }

        /// <summary>
        /// Optional scripted input used by automated play-mode tests, which cannot
        /// press real keys. Leave it null during normal play and the character reads
        /// the keyboard as normal.
        /// </summary>
        public InputFrame? ScriptedInput
        {
            get => scriptedInput;
            set => scriptedInput = value;
        }
        private InputFrame? scriptedInput;

        /// <summary>Raised the frame the character touches down after being airborne.</summary>
        public event System.Action Landed;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();

            // Gravity is applied by hand in ApplyGravity so the rise / fall / short
            // hop multipliers work. Turning the engine gravity off here stops it
            // being applied twice, which would halve the jump height.
            body.gravityScale = 0f;

            if (groundMask.value == 0)
            {
                groundMask = LayerMask.GetMask("Ground", "PhysicsObject");
            }

            // Derive the impulse needed to reach the requested jump height using
            // the project's gravity, so designers tune a height and not a force.
            float gravity = Mathf.Abs(Physics2D.gravity.y) * riseGravityMultiplier;
            jumpVelocity = Mathf.Sqrt(2f * gravity * Mathf.Max(0.1f, jumpHeight));
        }

        private void Update()
        {
            ReadInput();
        }

        private void FixedUpdate()
        {
            UpdateGroundState();
            ApplyHorizontalMovement();
            ApplyJump();
            ApplyGravity();
            PublishVisuals();
        }

        // ------------------------------------------------------------------
        // Input
        // ------------------------------------------------------------------
        private void ReadInput()
        {
            float horizontal = 0f;
            bool jumpPressed = false;
            bool jumpHeld = false;

            if (scriptedInput.HasValue)
            {
                // Automated tests drive the character through this override.
                horizontal = scriptedInput.Value.Horizontal;
                jumpPressed = scriptedInput.Value.JumpPressed;
                jumpHeld = scriptedInput.Value.JumpHeld;
            }
            else if (ControlEnabled)
            {
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) horizontal -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) horizontal += 1f;

                jumpPressed = Input.GetKeyDown(KeyCode.Space)
                           || Input.GetKeyDown(KeyCode.W)
                           || Input.GetKeyDown(KeyCode.UpArrow);
                jumpHeld = Input.GetKey(KeyCode.Space)
                        || Input.GetKey(KeyCode.W)
                        || Input.GetKey(KeyCode.UpArrow);
            }

            if (horizontal != 0f)
            {
                FacingDirection = horizontal > 0f ? 1 : -1;
            }

            if (jumpPressed)
            {
                lastJumpPressedTime = Time.time;
            }

            jumpHeldLastFrame = jumpHeld;
        }

        // ------------------------------------------------------------------
        // Ground detection
        // ------------------------------------------------------------------
        private void UpdateGroundState()
        {
            Vector2 centre = (Vector2)transform.position + new Vector2(0f, groundCheckOffset);
            Collider2D[] hits = Physics2D.OverlapBoxAll(centre, groundCheckSize, 0f, groundMask);

            bool grounded = false;
            surfaceVelocity = Vector2.zero;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hit = hits[i];
                if (hit == null || hit.isTrigger) continue;
                if (hit.attachedRigidbody == body) continue;   // never ground on ourselves
                grounded = true;

                // If we are standing on a moving platform, inherit its motion so the
                // player is carried instead of sliding off.
                IPlatformSurface surface = hit.GetComponentInParent<IPlatformSurface>();
                if (surface != null)
                {
                    surfaceVelocity = surface.SurfaceVelocity;
                }
                break;
            }

            IsGrounded = grounded;

            if (grounded)
            {
                lastGroundedTime = Time.time;
            }

            if (grounded && !wasGroundedLastFrame)
            {
                float impact = Mathf.Abs(body.linearVelocity.y);
                if (impact > 6f)
                {
                    Landed?.Invoke();
                    PlayClip(landClip, 0.55f);
                }
            }

            wasGroundedLastFrame = grounded;
        }

        // ------------------------------------------------------------------
        // Movement
        // ------------------------------------------------------------------
        private void ApplyHorizontalMovement()
        {
            float horizontal = 0f;

            if (scriptedInput.HasValue)
            {
                horizontal = scriptedInput.Value.Horizontal;
            }
            else if (ControlEnabled)
            {
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) horizontal -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) horizontal += 1f;
            }

            Vector2 velocity = body.linearVelocity;
            float target = horizontal * moveSpeed;

            // On a moving platform the target is offset by the platform's own
            // velocity, which is what actually carries the player.
            if (IsGrounded && surfaceVelocity.sqrMagnitude > 0.0001f)
            {
                target += surfaceVelocity.x;
            }

            float rate = IsGrounded
                ? (horizontal != 0f ? groundAcceleration : groundDeceleration)
                : (horizontal != 0f ? airAcceleration : airDeceleration);

            if (Mathf.Abs(target) > 0.001f)
            {
                velocity.x = Mathf.MoveTowards(velocity.x, target, rate * Time.fixedDeltaTime);
            }
            else
            {
                velocity.x = Mathf.MoveTowards(velocity.x, 0f, rate * Time.fixedDeltaTime);
            }

            body.linearVelocity = velocity;
        }

        private void ApplyJump()
        {
            bool jumpRequested = scriptedInput.HasValue
                ? scriptedInput.Value.JumpPressed
                : ControlEnabled &&
                  (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) ||
                   Input.GetKeyDown(KeyCode.UpArrow));

            if (!jumpRequested) return;

            // Scripted input has to fill the buffer itself; real key presses are
            // already buffered in ReadInput.
            lastJumpPressedTime = Time.time;

            bool canJump = IsGrounded || (Time.time - lastGroundedTime) <= coyoteTime;
            bool buffered = (Time.time - lastJumpPressedTime) <= jumpBufferTime;

            if (canJump && buffered)
            {
                Vector2 velocity = body.linearVelocity;
                velocity.y = jumpVelocity;
                body.linearVelocity = velocity;

                lastGroundedTime = -999f;   // consume, no double jump
                lastJumpPressedTime = -999f;
                PlayClip(jumpClip, 0.7f);
            }
        }

        private void ApplyGravity()
        {
            if (IsGrounded) return;

            Vector2 velocity = body.linearVelocity;
            bool rising = velocity.y > 0.01f;
            bool holdingJump = jumpHeldLastFrame;

            float multiplier = 1f;
            if (rising && !holdingJump)
            {
                multiplier = shortHopGravityMultiplier;
            }
            else if (!rising)
            {
                multiplier = fallGravityMultiplier;
            }

            velocity.y -= Mathf.Abs(Physics2D.gravity.y) * multiplier * Time.fixedDeltaTime;
            velocity.y = Mathf.Max(velocity.y, -maxFallSpeed);

            body.linearVelocity = velocity;
        }

        // ------------------------------------------------------------------
        // Presentation + external control
        // ------------------------------------------------------------------
        private void PublishVisuals()
        {
            if (visual == null) return;

            visual.SetFacing(FacingDirection);
            visual.SetGrounded(IsGrounded);
            visual.SetSpeed(Mathf.Abs(body.linearVelocity.x) / Mathf.Max(0.01f, moveSpeed));
            visual.SetVerticalVelocity(body.linearVelocity.y);
        }

        private void PlayClip(AudioClip clip, float volume)
        {
            if (audioManager != null && clip != null)
            {
                audioManager.PlaySfx(clip, volume);
            }
        }

        /// <summary>
        /// Hard reset used by the respawn system: parks the character at a position
        /// with all motion cleared so it can never be stuck inside geometry.
        /// </summary>
        public void Teleport(Vector3 position)
        {
            bool wasEnabled = ControlEnabled;
            ControlEnabled = false;

            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.position = position;
            transform.SetPositionAndRotation(position, Quaternion.identity);
            Physics2D.SyncTransforms();

            IsGrounded = false;
            wasGroundedLastFrame = false;
            lastGroundedTime = -999f;
            lastJumpPressedTime = -999f;
            surfaceVelocity = Vector2.zero;
            FacingDirection = 1;

            if (visual != null)
            {
                visual.ResetVisuals();
            }

            ControlEnabled = wasEnabled;
        }

        /// <summary>Jump apex height, exposed so the level design can be sanity checked.</summary>
        public float JumpVelocityForHeight => jumpVelocity;

        private void OnDrawGizmosSelected()
        {
            Vector2 centre = (Vector2)transform.position + new Vector2(0f, groundCheckOffset);
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(centre, groundCheckSize);
        }
    }
}
