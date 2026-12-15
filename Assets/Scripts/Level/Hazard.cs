using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Lethal contact hazard: spike strips, spinning saw blades and swinging
    /// wrecking balls. Touching one respawns the player at the starting line.
    /// </summary>
    [AddComponentMenu("Platformer/Hazard")]
    public class Hazard : MonoBehaviour
    {
        [SerializeField] private RespawnManager respawnManager;
        [Tooltip("Small grace period so a hazard cannot kill twice in the same frame.")]
        [SerializeField] private float cooldown = 0.6f;

        private float nextAllowedHit;

        private void Awake()
        {
            if (respawnManager == null) respawnManager = FindAnyObjectByType<RespawnManager>();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            HandleContact(other);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            HandleContact(collision.collider);
        }

        private void HandleContact(Collider2D other)
        {
            if (other == null) return;
            if (Time.time < nextAllowedHit) return;
            if (!other.CompareTag("Player")) return;

            nextAllowedHit = Time.time + cooldown;

            if (respawnManager == null)
            {
                respawnManager = FindAnyObjectByType<RespawnManager>();
            }

            respawnManager?.RespawnPlayer();
        }
    }
}
