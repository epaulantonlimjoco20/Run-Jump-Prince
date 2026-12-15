using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Fall / death detection. A long trigger volume stretched across the whole
    /// course: whenever the player drops through a gap they enter it and the
    /// respawn system sends them back to the starting line.
    /// </summary>
    [AddComponentMenu("Platformer/Fall Detector")]
    [RequireComponent(typeof(BoxCollider2D))]
    public class FallDetector : MonoBehaviour
    {
        [SerializeField] private RespawnManager respawnManager;

        private void Awake()
        {
            if (respawnManager == null) respawnManager = FindAnyObjectByType<RespawnManager>();

            BoxCollider2D trigger = GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag("Player") || other.GetComponentInParent<PlayerController>() != null)
            {
                HandleFall();
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            // Covers the case where the player is teleported into the volume.
            if (other.CompareTag("Player"))
            {
                HandleFall();
            }
        }

        private void HandleFall()
        {
            if (respawnManager == null)
            {
                respawnManager = FindAnyObjectByType<RespawnManager>();
                if (respawnManager == null) return;
            }

            // RespawnPlayer also restores every crate / platform / hazard, so the
            // course is always left in a solvable state.
            respawnManager.RespawnPlayer();
        }

        private void OnDrawGizmos()
        {
            BoxCollider2D box = GetComponent<BoxCollider2D>();
            if (box == null) return;

            Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.25f);
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.offset, box.size);
            Gizmos.matrix = previous;
        }
    }
}
