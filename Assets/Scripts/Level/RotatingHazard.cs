using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Spinning saw blade, optionally sliding up and down a rail. The blade
    /// collider is offset from the pivot so it only sweeps the space it is
    /// supposed to sweep, and the whole thing resets when the player dies.
    /// </summary>
    [AddComponentMenu("Platformer/Rotating Hazard")]
    public class RotatingHazard : MonoBehaviour, IResettable
    {
        [Header("Spin")]
        [Tooltip("Degrees per second.")]
        [SerializeField] private float spinSpeed = 360f;

        [SerializeField] private bool spinClockwise = true;

        [Header("Vertical Travel")]
        [Tooltip("How far the blade slides up and down, in world units. 0 = fixed.")]
        [SerializeField] private float travelDistance;

        [Tooltip("Seconds for one full up-and-down cycle.")]
        [SerializeField] private float travelPeriod = 2.6f;

        [Tooltip("Stagger this hazard in its travel cycle, 0-1.")]
        [SerializeField] private float phase;

        [Header("References")]
        [SerializeField] private Transform blade;
        [SerializeField] private SpriteRenderer bladeRenderer;

        private Vector3 startPosition;
        private float time;
        private float angle;

        public void Configure(float speed, bool clockwise, float travel, float travelSeconds, float startPhase)
        {
            spinSpeed = speed;
            spinClockwise = clockwise;
            travelDistance = travel;
            travelPeriod = Mathf.Max(0.2f, travelSeconds);
            phase = startPhase;
        }

        private void Awake()
        {
            if (blade == null) blade = transform;
            if (bladeRenderer == null) bladeRenderer = blade.GetComponent<SpriteRenderer>();

            startPosition = transform.position;
            time = phase * travelPeriod;
        }

        private void Update()
        {
            time += Time.deltaTime;
            angle += spinSpeed * (spinClockwise ? 1f : -1f) * Time.deltaTime;

            if (blade != null)
            {
                blade.localRotation = Quaternion.Euler(0f, 0f, angle);
            }

            if (travelDistance > 0.001f)
            {
                float cycle = Mathf.Repeat(time, travelPeriod) / Mathf.Max(0.001f, travelPeriod);
                float offset = Mathf.Sin(cycle * Mathf.PI * 2f) * travelDistance;
                transform.position = startPosition + new Vector3(0f, offset, 0f);
            }

            if (bladeRenderer != null)
            {
                // Subtle pulse so the blade reads as dangerous at a glance.
                float pulse = 0.92f + 0.08f * Mathf.Sin(time * 12f);
                bladeRenderer.color = new Color(pulse, pulse, pulse, bladeRenderer.color.a);
            }
        }

        public void ResetState()
        {
            time = phase * travelPeriod;
            angle = 0f;
            transform.position = startPosition;
            if (blade != null) blade.localRotation = Quaternion.identity;
        }

        private void OnDrawGizmos()
        {
            if (travelDistance > 0.001f)
            {
                Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.7f);
                Gizmos.DrawLine(startPosition - Vector3.up * travelDistance,
                                startPosition + Vector3.up * travelDistance);
            }
        }
    }
}
