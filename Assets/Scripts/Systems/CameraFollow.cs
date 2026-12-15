using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Smooth 2D follow camera with a look-ahead offset and hard clamping to the
    /// level bounds, so the player is always visible and the camera never shows
    /// the empty space outside the course.
    /// </summary>
    [AddComponentMenu("Platformer/Camera Follow")]
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("The player. Found automatically if left empty.")]
        [SerializeField] private Transform target;

        [Header("Smoothing")]
        [Tooltip("Roughly how long the camera takes to catch up, in seconds. "
                 + "Smaller = tighter follow, larger = lazier drift.")]
        [SerializeField] private float smoothTime = 0.22f;

        [Tooltip("How far ahead of the player the camera leans, in world units.")]
        [SerializeField] private float lookAheadDistance = 2.6f;

        [Tooltip("How quickly the look-ahead value catches up.")]
        [SerializeField] private float lookAheadSmoothing = 3.5f;

        [Header("Vertical")]
        [Tooltip("Vertical offset applied to the target, in world units.")]
        [SerializeField] private float verticalOffset = 1.4f;

        [Tooltip("Height of the band the camera will not move inside. Stops the "
                 + "camera bouncing over every small step in the terrain.")]
        [SerializeField] private float verticalDeadZone = 1.2f;

        [Header("Level Bounds")]
        [Tooltip("Left edge of the playable area in world units.")]
        [SerializeField] private float minimumX = -14f;

        [Tooltip("Right edge of the playable area in world units.")]
        [SerializeField] private float maximumX = 960f;

        [Tooltip("Lowest point the camera is allowed to show, in world units.")]
        [SerializeField] private float minimumY = -4f;

        [Tooltip("Highest point the camera is allowed to show, in world units.")]
        [SerializeField] private float maximumY = 20f;

        [Header("Shake")]
        [SerializeField] private float shakeDecay = 4f;

        private Camera cam;
        private Vector3 velocity;
        private float currentLookAhead;
        private float shakeAmount;

        private void Awake()
        {
            cam = GetComponent<Camera>();
        }

        private void Start()
        {
            if (target == null)
            {
                PlayerController player = FindAnyObjectByType<PlayerController>();
                if (player != null) target = player.transform;
            }

            if (target != null)
            {
                // Start already framed on the player, no opening swoop.
                transform.position = ClampPosition(DesiredPosition(0f));
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;

            float targetVelocityX = 0f;
            Rigidbody2D body = target.GetComponent<Rigidbody2D>();
            if (body != null) targetVelocityX = body.linearVelocity.x;

            float desiredLookAhead = Mathf.Clamp(targetVelocityX / 9f, -1f, 1f) * lookAheadDistance;
            currentLookAhead = Mathf.Lerp(currentLookAhead, desiredLookAhead,
                                         lookAheadSmoothing * Time.deltaTime);

            Vector3 desired = DesiredPosition(currentLookAhead);
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity,
                                                    smoothTime, Mathf.Infinity, Time.deltaTime);

            if (shakeAmount > 0.0001f)
            {
                transform.position += new Vector3(
                    (Random.value - 0.5f) * shakeAmount,
                    (Random.value - 0.5f) * shakeAmount, 0f);
                shakeAmount = Mathf.Max(0f, shakeAmount - shakeDecay * shakeAmount * Time.deltaTime);
            }
        }

        private Vector3 DesiredPosition(float lookAhead)
        {
            float x = target.position.x + lookAhead;
            float y = target.position.y + verticalOffset;

            // Vertical dead zone: only chase the target when it leaves the band.
            float centreY = transform.position.y;
            if (Mathf.Abs(y - centreY) < verticalDeadZone)
            {
                y = centreY;
            }

            return ClampPosition(new Vector3(x, y, transform.position.z));
        }

        private Vector3 ClampPosition(Vector3 position)
        {
            if (cam == null) return position;

            // Keep the visible rectangle inside the authored level bounds.
            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * cam.aspect;

            position.x = Mathf.Clamp(position.x, minimumX + halfWidth, maximumX - halfWidth);
            position.y = Mathf.Clamp(position.y, minimumY + halfHeight, maximumY - halfHeight);

            // Guard against inverted ranges on unusual aspect ratios.
            if (minimumX + halfWidth > maximumX - halfWidth)
            {
                position.x = (minimumX + maximumX) * 0.5f;
            }
            if (minimumY + halfHeight > maximumY - halfHeight)
            {
                position.y = (minimumY + maximumY) * 0.5f;
            }

            return position;
        }

        /// <summary>Kicks the camera, used by explosions and heavy landings.</summary>
        public void Shake(float amount)
        {
            shakeAmount = Mathf.Max(shakeAmount, amount);
        }
    }
}
