using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// A platform that holds still until the player stands on it, shakes for a
    /// moment to warn them, then drops out from under them and falls away. After
    /// a short delay it fades back to its start position so the level stays
    /// completable.
    /// </summary>
    [AddComponentMenu("Platformer/Falling Platform")]
    [RequireComponent(typeof(Rigidbody2D))]
    public class FallingPlatform : MonoBehaviour, IResettable, IPlatformSurface
    {
        private enum State
        {
            Waiting,
            Shaking,
            Falling,
            Gone,
            Returning
        }

        [Header("Timing")]
        [Tooltip("Seconds the platform stays solid after the player steps on.")]
        [SerializeField] private float shakeDuration = 0.65f;

        [Tooltip("Shake travel in world units, purely visual.")]
        [SerializeField] private float shakeAmount = 0.09f;

        [Tooltip("Shakes per second.")]
        [SerializeField] private float shakeFrequency = 22f;

        [Tooltip("Seconds before the platform is restored after it drops.")]
        [SerializeField] private float respawnDelay = 2.2f;

        [Tooltip("Seconds spent fading back to the start position.")]
        [SerializeField] private float returnDuration = 0.35f;

        [Header("Physics")]
        [Tooltip("Layer used while solid. Set to a non-colliding layer while falling away.")]
        [SerializeField] private int solidLayer = 6;      // Ground
        [SerializeField] private int fallingLayer = 7;    // Obstacle
        [SerializeField] private float fallAcceleration = 6f;

        [Header("Look")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color solidColour = Color.white;
        [SerializeField] private Color goneColour = new Color(1f, 1f, 1f, 0.25f);

        private Rigidbody2D body;
        private BoxCollider2D box;
        private Vector3 startPosition;
        private State state = State.Waiting;
        private float timer;
        private float shakeSeed;

        public Vector2 SurfaceVelocity => Vector2.zero;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.useFullKinematicContacts = true;

            box = GetComponent<BoxCollider2D>();
            if (box == null) box = gameObject.AddComponent<BoxCollider2D>();
            box.sharedMaterial = null;

            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

            gameObject.layer = solidLayer;
            startPosition = transform.position;
            shakeSeed = Random.value * 10f;
        }

        private void Update()
        {
            timer += Time.deltaTime;

            switch (state)
            {
                case State.Waiting:
                    if (IsPlayerStandingOn())
                    {
                        EnterState(State.Shaking);
                    }
                    break;

                case State.Shaking:
                    // Visual nudge only - the collider stays perfectly solid so the
                    // player is never dropped early.
                    float offset = Mathf.Sin((timer + shakeSeed) * shakeFrequency) * shakeAmount;
                    transform.position = startPosition + new Vector3(offset, 0f, 0f);
                    if (timer >= shakeDuration) EnterState(State.Falling);
                    break;

                case State.Falling:
                    // Real gravity, then simply let it drop out of the level.
                    body.MovePosition(body.position + Vector2.down * (fallAcceleration * Time.deltaTime));
                    if (body.position.y < startPosition.y - 30f) EnterState(State.Gone);
                    break;

                case State.Gone:
                    if (timer >= respawnDelay) EnterState(State.Returning);
                    break;

                case State.Returning:
                    // Snap back to the start position while still transparent so
                    // the player never sees it fly through the level.
                    if (transform.position != startPosition) transform.position = startPosition;
                    if (spriteRenderer != null)
                    {
                        spriteRenderer.color = Color.Lerp(goneColour, solidColour,
                            Mathf.Clamp01((timer - respawnDelay) / Mathf.Max(0.01f, returnDuration)));
                    }
                    if (timer >= respawnDelay + returnDuration) EnterState(State.Waiting);
                    break;
            }
        }

        private bool IsPlayerStandingOn()
        {
            if (box == null) return false;

            Vector2 centre = (Vector2)transform.position + box.offset;
            Collider2D[] hits = Physics2D.OverlapBoxAll(centre,
                new Vector2(box.size.x * 0.9f, 0.25f), 0f);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].CompareTag("Player")) return true;
            }
            return false;
        }

        private void EnterState(State next)
        {
            state = next;
            timer = 0f;

            switch (next)
            {
                case State.Waiting:
                    SetSolid(true);
                    transform.position = startPosition;
                    if (spriteRenderer != null) spriteRenderer.color = solidColour;
                    break;

                case State.Falling:
                    SetSolid(false);
                    if (spriteRenderer != null) spriteRenderer.color = goneColour;
                    break;

                case State.Returning:
                    if (spriteRenderer != null) spriteRenderer.color = solidColour;
                    break;

                case State.Gone:
                    if (timer >= respawnDelay) EnterState(State.Returning);
                    break;
            }
        }

        private void SetSolid(bool solid)
        {
            gameObject.layer = solid ? solidLayer : fallingLayer;
            if (box != null) box.enabled = solid;
        }

        public void ResetState()
        {
            EnterState(State.Waiting);
            if (body != null) body.position = startPosition;
            transform.position = startPosition;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.7f, 0.1f, 0.5f);
            Gizmos.DrawWireCube(startPosition, Vector3.one);
        }
    }
}
