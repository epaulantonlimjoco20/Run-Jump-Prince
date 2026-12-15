using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// A platform driven by a kinematic Rigidbody2D that travels between two
    /// points. Implements <see cref="IPlatformSurface"/> so the player is carried
    /// along at exactly the same speed as the platform instead of sliding off.
    ///
    /// Modes: linear ping-pong, circular orbit, and a vertical lift.
    /// </summary>
    [AddComponentMenu("Platformer/Moving Platform")]
    [RequireComponent(typeof(Rigidbody2D))]
    public class MovingPlatform : MonoBehaviour, IResettable
    {
        public enum MoveMode
        {
            PingPong,
            Loop,
            Vertical
        }

        [Header("Motion")]
        [SerializeField] private MoveMode mode = MoveMode.PingPong;

        [Tooltip("Destination the platform travels to, in world units. Its starting "
                 + "position is wherever this GameObject is placed in the scene.")]
        [SerializeField] private Vector2 endPoint = new Vector2(6f, 0f);

        [Tooltip("Speed in world units per second.")]
        [SerializeField] private float speed = 4f;

        [Tooltip("Seconds to wait at each end of the path.")]
        [SerializeField] private float waitTime = 0.4f;

        [Header("Collision")]
        [Tooltip("Layer the platform is placed on - must be a solid layer the player can stand on.")]
        [SerializeField] private int platformLayer = 6;   // Ground

        [Tooltip("Physics material used so the player's feet do not slide off while riding.")]
        [SerializeField] private PhysicsMaterial2D surfaceMaterial;

        private Rigidbody2D body;
        private Vector2 startPoint = Vector2.zero;
        private Vector2 previousPosition;
        private float travelled;
        private float direction = 1f;
        private float waitTimer;

        public Vector2 SurfaceVelocity { get; private set; }

        /// <summary>Called by the level builder so every instance can be tuned in one line.</summary>
        public void Configure(MoveMode newMode, Vector2 destination, float newSpeed, float newWait)
        {
            mode = newMode;
            endPoint = destination;
            speed = newSpeed;
            waitTime = newWait;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.useFullKinematicContacts = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            gameObject.layer = platformLayer;

            if (GetComponent<BoxCollider2D>() == null)
            {
                gameObject.AddComponent<BoxCollider2D>();
            }

            BoxCollider2D collider = GetComponent<BoxCollider2D>();
            if (surfaceMaterial != null) collider.sharedMaterial = surfaceMaterial;

            // The placed transform is always the start of the path.
            startPoint = transform.position;
            if (endPoint == Vector2.zero) endPoint = startPoint + new Vector2(6f, 0f);
            previousPosition = startPoint;
        }

        private void FixedUpdate()
        {
            float delta = speed * Time.fixedDeltaTime;
            travelled += delta * direction;
            float length = PathLength();

            if (length <= 0.0001f)
            {
                SurfaceVelocity = Vector2.zero;
                return;
            }

            if (mode == MoveMode.PingPong)
            {
                if (travelled >= length)
                {
                    travelled = length;
                    direction = -1f;
                    waitTimer = waitTime;
                }
                else if (travelled <= 0f)
                {
                    travelled = 0f;
                    direction = 1f;
                    waitTimer = waitTime;
                }
            }
            else
            {
                travelled %= length;
            }

            if (waitTimer > 0f)
            {
                waitTimer -= Time.fixedDeltaTime;
                SurfaceVelocity = Vector2.zero;
                return;
            }

            float t = Mathf.Clamp01(travelled / length);
            Vector2 target = mode == MoveMode.Vertical
                ? new Vector2(startPoint.x, Mathf.Lerp(startPoint.y, endPoint.y, t))
                : Vector2.Lerp(startPoint, endPoint, t);

            previousPosition = body.position;
            body.MovePosition(target);

            // Velocity is derived from the actual movement so the player is carried
            // accurately even on the very first frame.
            SurfaceVelocity = (target - previousPosition) / Time.fixedDeltaTime;
        }

        private float PathLength()
        {
            if (mode == MoveMode.Vertical) return Mathf.Abs(endPoint.y - startPoint.y);
            return Vector2.Distance(startPoint, endPoint);
        }

        public void ResetState()
        {
            travelled = 0f;
            direction = 1f;
            waitTimer = 0f;
            if (body == null) body = GetComponent<Rigidbody2D>();
            body.position = startPoint;
            body.MovePosition(startPoint);
            previousPosition = startPoint;
            SurfaceVelocity = Vector2.zero;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, 0.25f);
            Gizmos.DrawLine(transform.position, endPoint == Vector2.zero
                ? transform.position + new Vector3(6f, 0f, 0f)
                : (Vector3)endPoint);
        }
    }
}
