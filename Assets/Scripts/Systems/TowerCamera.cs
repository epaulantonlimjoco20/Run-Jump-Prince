using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Smooth follow camera for the tower climb.
    ///
    /// It is locked horizontally over the middle of the tower and follows the
    /// character up and down with a little look-ahead, so you can always see
    /// where you are and where to jump next.
    ///
    /// Nothing kills the player here: falling off is handled by the fall
    /// detector, which returns the character to the starting line.
    /// </summary>
    [AddComponentMenu("Platformer/Tower Camera")]
    [RequireComponent(typeof(Camera))]
    public class TowerCamera : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("The player. Found automatically if left empty.")]
        [SerializeField] private Transform target;

        [Header("Framing")]
        [Tooltip("Horizontal centre of the tower. The camera never scrolls sideways.")]
        [SerializeField] private float centreX = 9f;

        [Tooltip("How far above the character the camera sits, in world units. Keep "
                 + "this small: it is what decides whether the character is jammed "
                 + "against the bottom of the screen with nothing visible below them.")]
        [SerializeField] private float heightAbovePlayer = 0.6f;

        [Tooltip("Seconds the camera takes to catch up. Lower = tighter, higher = softer.")]
        [SerializeField] private float smoothTime = 0.2f;

        [Tooltip("How far the camera leans toward the direction of travel.")]
        [SerializeField] private float lookAhead = 0.6f;

        [Tooltip("How far the camera drops ahead of a fast fall, so a long drop shows "
                 + "where you are about to land instead of empty sky.")]
        [SerializeField] private float fallLookAhead = 2.4f;

        [Tooltip("Seconds the fall lead takes to catch up. Deliberately slower than "
                 + "the vertical follow, so it does not twitch on every landing.")]
        [SerializeField] private float fallSmoothTime = 0.35f;

        [Header("Bounds")]
        [Tooltip("Lowest point the camera is allowed to show.")]
        [SerializeField] private float minimumY = 4.8f;

        private Camera cam;
        private Vector3 velocity;
        private float lookAheadCurrent;
        private float fallLead;
        private bool initialised;

        /// <summary>World Y of the bottom edge of the screen.</summary>
        public float BottomEdge => transform.position.y - (cam != null ? cam.orthographicSize : 4.8f);

        private void Awake()
        {
            cam = GetComponent<Camera>();
        }

        private void Start()
        {
            if (target == null) target = FindPlayer();

            if (target != null)
            {
                float y = Mathf.Max(minimumY, target.position.y + heightAbovePlayer);
                transform.position = new Vector3(centreX, y, transform.position.z);
            }

            initialised = true;
        }

        private void LateUpdate()
        {
            if (!initialised) return;
            if (target == null) target = FindPlayer();
            if (target == null) return;

            Rigidbody2D body = target.GetComponent<Rigidbody2D>();
            float travelX = body != null ? body.linearVelocity.x : 0f;
            float travelY = body != null ? body.linearVelocity.y : 0f;

            float wantedLookAhead = Mathf.Clamp(travelX / 6.5f, -1f, 1f) * lookAhead;
            lookAheadCurrent = Mathf.Lerp(lookAheadCurrent, wantedLookAhead, 6f * Time.deltaTime);

            // Lead the fall. Without this, dropping a whole floor or two means
            // watching the character sink toward the bottom of a screen full of
            // empty sky with no sight of where they are going to land.
            float wantedFall = Mathf.Clamp(-travelY / 22f, 0f, 1f) * fallLookAhead;
            fallLead = Mathf.Lerp(fallLead, wantedFall, fallSmoothTime * 6f * Time.deltaTime);

            Vector3 wanted = new Vector3(
                centreX + lookAheadCurrent,
                Mathf.Max(minimumY, target.position.y + heightAbovePlayer - fallLead),
                transform.position.z);

            transform.position = Vector3.SmoothDamp(transform.position, wanted, ref velocity,
                                                    smoothTime, Mathf.Infinity, Time.deltaTime);
        }

        private static Transform FindPlayer()
        {
            PlayerController player = FindAnyObjectByType<PlayerController>();
            return player != null ? player.transform : null;
        }

        /// <summary>Snaps the camera to a height, used when the player respawns.</summary>
        public void SnapTo(float y)
        {
            velocity = Vector3.zero;
            lookAheadCurrent = 0f;
            transform.position = new Vector3(centreX, Mathf.Max(minimumY, y), transform.position.z);
        }
    }
}
