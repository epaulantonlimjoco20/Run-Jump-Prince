using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// A dynamic Rigidbody2D prop the player can push, carry, stand on or knock
    /// off a ledge: crates, explosive barrels and heavy steel balls.
    ///
    /// Also implements <see cref="IResettable"/> so the object snaps back to its
    /// authored transform whenever the player dies, which stops a pushed crate
    /// from permanently blocking a jump.
    /// </summary>
    [AddComponentMenu("Platformer/Physics Crate")]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(BoxCollider2D))]
    public class PhysicsCrate : MonoBehaviour, IResettable
    {
        public enum CrateKind
        {
            Crate,
            Barrel,
            Ball
        }

        [Header("Identity")]
        [SerializeField] private CrateKind kind = CrateKind.Crate;

        [Header("Physics")]
        [Tooltip("Higher = pushes the player around more and slides further.")]
        [SerializeField] private float mass = 2.5f;

        [Tooltip("Rotates as it tumbles. Turn off for crates that should stay upright.")]
        [SerializeField] private bool allowRotation = true;

        [Tooltip("Extra downward force used to keep heavy props resting on slopes.")]
        [SerializeField] private float extraGravity = 0f;

        [Header("Reset")]
        [Tooltip("Below this world Y the prop is considered lost and is restored.")]
        [SerializeField] private float resetBelowY = -40f;

        private Rigidbody2D body;
        private Vector3 startPosition;
        private Quaternion startRotation;

        public CrateKind Kind => kind;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.mass = mass;
            body.gravityScale = 1f + extraGravity;
            body.constraints = allowRotation
                ? RigidbodyConstraints2D.None
                : RigidbodyConstraints2D.FreezeRotation;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.sleepMode = RigidbodySleepMode2D.StartAwake;

            startPosition = transform.position;
            startRotation = transform.rotation;
        }

        private void FixedUpdate()
        {
            if (transform.position.y < resetBelowY)
            {
                ResetState();
            }
        }

        /// <summary>Restores the prop to its authored position and clears its motion.</summary>
        public void ResetState()
        {
            if (body == null) body = GetComponent<Rigidbody2D>();

            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.position = startPosition;
            body.rotation = startRotation.eulerAngles.z;
            transform.SetPositionAndRotation(startPosition, startRotation);
            Physics2D.SyncTransforms();
        }
    }
}
