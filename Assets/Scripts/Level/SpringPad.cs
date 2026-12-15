using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// A launch pad. Standing on it fires the character several floors upward,
    /// which is the main tool for skipping parts of the tower.
    /// </summary>
    [AddComponentMenu("Platformer/Spring Pad")]
    [RequireComponent(typeof(BoxCollider2D))]
    public class SpringPad : MonoBehaviour
    {
        [Header("Launch")]
        [Tooltip("Upward speed given to the player. With gravity of 40 this "
                 + "corresponds to a height of speed^2 / (2 * 40) units.")]
        [SerializeField] private float launchSpeed = 26f;

        [Tooltip("Seconds before the pad can fire again.")]
        [SerializeField] private float cooldown = 0.3f;

        [Header("Look")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private float squashTime = 0.18f;
        [SerializeField] private float squashAmount = 0.35f;

        private float lastLaunch = -999f;
        private float squashTimer;

        private void Awake()
        {
            BoxCollider2D box = GetComponent<BoxCollider2D>();
            box.isTrigger = true;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryLaunch(other);
        }

        /// <summary>
        /// Also checked every frame the player is overlapping the pad. Without
        /// this, walking onto a pad that is already overlapping the character
        /// (or standing still on one) never fires, because OnTriggerEnter2D only
        /// runs on the frame contact begins.
        /// </summary>
        private void OnTriggerStay2D(Collider2D other)
        {
            TryLaunch(other);
        }

        private void TryLaunch(Collider2D other)
        {
            if (Time.time < lastLaunch + cooldown) return;

            PlayerController player = other.GetComponentInParent<PlayerController>();
            if (player == null) return;

            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            if (body == null) return;

            // Only fire when the character is resting on or falling onto the pad, so
            // a pad left alone under a bouncing character does not spam.
            if (body.linearVelocity.y > 0.5f) return;

            // The pad has to actually be under the player, otherwise a pad on a
            // neighbouring floor could fire from across the tower.
            if (Mathf.Abs(player.transform.position.x - transform.position.x) > 1.4f) return;

            Vector2 velocity = body.linearVelocity;
            velocity.y = launchSpeed;
            body.linearVelocity = velocity;

            lastLaunch = Time.time;
            squashTimer = squashTime;
        }

        private void Update()
        {
            if (spriteRenderer == null || squashTimer <= 0f) return;

            squashTimer = Mathf.Max(0f, squashTimer - Time.deltaTime);
            float t = 1f - (squashTimer / squashTime);
            float squash = Mathf.Sin(t * Mathf.PI) * squashAmount;
            spriteRenderer.transform.localScale = new Vector3(1f + squash * 0.6f, 1f - squash, 1f);
        }
    }
}
