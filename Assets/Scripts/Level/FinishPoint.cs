using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// The end of the course. When the player enters this trigger the level is
    /// marked complete, the completion message is shown and input is released.
    /// The application is never closed.
    /// </summary>
    [AddComponentMenu("Platformer/Finish Point")]
    [RequireComponent(typeof(BoxCollider2D))]
    public class FinishPoint : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;

        [Tooltip("Played when the player crosses the line.")]
        [SerializeField] private AudioClip finishClip;

        [Tooltip("Optional glow object enabled when the level is complete.")]
        [SerializeField] private GameObject celebration;

        private bool triggered;

        private void Awake()
        {
            if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();

            BoxCollider2D trigger = GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;

            if (celebration != null) celebration.SetActive(false);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (triggered) return;
            if (!other.CompareTag("Player")) return;

            triggered = true;

            if (celebration != null) celebration.SetActive(true);

            if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
            if (gameManager != null)
            {
                gameManager.CompleteLevel();
            }
            else
            {
                Debug.LogError("[FinishPoint] No GameManager found - level cannot be completed.", this);
            }

            AudioManager audio = FindAnyObjectByType<AudioManager>();
            if (audio != null && finishClip != null) audio.PlaySfx(finishClip);
        }

        /// <summary>Lets the level be replayed without reloading the scene.</summary>
        public void ResetFinish()
        {
            triggered = false;
            if (celebration != null) celebration.SetActive(false);
        }

        private void OnDrawGizmos()
        {
            BoxCollider2D box = GetComponent<BoxCollider2D>();
            if (box == null) return;

            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.3f);
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.offset, box.size);
            Gizmos.matrix = previous;
        }
    }
}
