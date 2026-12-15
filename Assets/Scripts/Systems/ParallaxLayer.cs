using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Offsets a background band relative to the camera.
    ///
    /// The tower camera only ever rises and never scrolls sideways, so a factor of
    /// 0 on both axes keeps a band locked to the frame, which is how the painted
    /// backdrop is built. Non-zero factors let a band drift for extra depth.
    ///
    /// Attach to each background sprite; 0 = locked to the camera, 1 = world locked.
    /// </summary>
    [AddComponentMenu("Platformer/Parallax Layer")]
    public class ParallaxLayer : MonoBehaviour
    {
        [Tooltip("0 = locked to the camera, 1 = fixed in the world.")]
        [Range(0f, 1f)]
        [SerializeField] private float factor = 0.5f;

        [Tooltip("Same, for the vertical axis.")]
        [Range(0f, 1f)]
        [SerializeField] private float verticalFactor = 0.1f;

        [Tooltip("Constant vertical offset from the camera, in world units.")]
        [SerializeField] private float verticalOffset;

        private Vector3 startPosition;
        private Transform cameraTransform;
        private bool initialised;

        /// <summary>Set by the level builder when a layer is created.</summary>
        public void SetFactor(float horizontal, float vertical, float offset)
        {
            factor = horizontal;
            verticalFactor = vertical;
            verticalOffset = offset;
        }

        /// <summary>
        /// Places the layer for a given camera position straight away, instead of
        /// waiting for LateUpdate. Used by the editor screenshot tool, which
        /// renders outside play mode where LateUpdate never runs.
        /// </summary>
        public void ApplyNow(Vector3 cameraPosition)
        {
            if (!initialised)
            {
                startPosition = transform.position;
                initialised = true;
            }

            transform.position = new Vector3(
                startPosition.x + (cameraPosition.x - startPosition.x) * (1f - factor),
                startPosition.y + (cameraPosition.y - startPosition.y) * (1f - verticalFactor)
                    + verticalOffset,
                startPosition.z);
        }

        private void Awake()
        {
            startPosition = transform.position;
            initialised = true;
        }

        private void Start()
        {
            Camera main = Camera.main;
            if (main != null) cameraTransform = main.transform;
        }

        private void LateUpdate()
        {
            if (cameraTransform == null)
            {
                Camera main = Camera.main;
                if (main == null) return;
                cameraTransform = main.transform;
            }

            Vector3 camPos = cameraTransform.position;
            transform.position = new Vector3(
                startPosition.x + (camPos.x - startPosition.x) * (1f - factor),
                startPosition.y + (camPos.y - startPosition.y) * (1f - verticalFactor) + verticalOffset,
                startPosition.z);
        }
    }
}
