using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// The player's starting line. Everything about respawning is driven from this
    /// object, so moving it in the scene moves the respawn point.
    /// </summary>
    [AddComponentMenu("Platformer/Player Spawn Point")]
    public class PlayerSpawnPoint : MonoBehaviour
    {
        [Tooltip("Extra distance the player is placed above this point when respawning, "
                 + "so they never spawn inside geometry.")]
        [SerializeField] private float spawnClearance = 1.5f;

        /// <summary>World position the player should be placed at.</summary>
        public Vector3 SpawnPosition => transform.position + Vector3.up * spawnClearance;

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.9f);
            Gizmos.DrawWireSphere(SpawnPosition, 0.6f);
            Gizmos.DrawLine(transform.position, SpawnPosition);
        }
    }
}
