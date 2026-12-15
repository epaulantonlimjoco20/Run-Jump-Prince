using System.Collections.Generic;
using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Owns the respawn system.
    ///
    /// Responsibilities:
    ///  * knows the starting line (<see cref="PlayerSpawnPoint"/>)
    ///  * returns the player there after a fall, zeroing all physics state
    ///  * restores every <see cref="IResettable"/> in the level (crates, barrels,
    ///    falling platforms, swinging hazards) so the course stays solvable
    ///
    /// Deliberately does NOT reload the scene - the player simply continues.
    /// </summary>
    [AddComponentMenu("Platformer/Respawn Manager")]
    public class RespawnManager : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The starting line. The player always returns here.")]
        [SerializeField] private PlayerSpawnPoint spawnPoint;

        [Tooltip("Layer used to find the player if no player reference is assigned.")]
        [SerializeField] private LayerMask playerMask = 0;

        [Header("Safety Net")]
        [Tooltip("Absolute Y below which the player counts as fallen. The rising death "
                 + "line is the real killer in a tower climb; this is only a backstop "
                 + "in case something slips underneath it.")]
        [SerializeField] private float absoluteKillY = -60f;

        [Header("Options")]
        [Tooltip("When enabled, activated checkpoints become the respawn point instead "
                 + "of the starting line. Off by default so the player always respawns "
                 + "at the start, as the assignment requires.")]
        [SerializeField] private bool useCheckpoints;

        private readonly List<IResettable> resettables = new List<IResettable>();
        private Transform player;
        private PlayerController playerController;
        private GameManager gameManager;
        private TowerCamera towerCamera;
        private float respawnLockUntil;
        private const float RespawnLockDuration = 0.35f;

        public PlayerSpawnPoint SpawnPoint => spawnPoint;
        public bool UseCheckpoints => useCheckpoints;
        public int RespawnCount { get; private set; }

        private void Awake()
        {
            gameManager = FindAnyObjectByType<GameManager>();
            towerCamera = FindAnyObjectByType<TowerCamera>();

            if (spawnPoint == null)
            {
                spawnPoint = FindAnyObjectByType<PlayerSpawnPoint>();
            }

            ResettablesCollector collector = GetComponent<ResettablesCollector>();
            if (collector != null)
            {
                resettables.AddRange(collector.Collect());
            }
            else
            {
                MonoBehaviour[] found = FindObjectsByType<MonoBehaviour>();
                for (int i = 0; i < found.Length; i++)
                {
                    if (found[i] is IResettable resettable) resettables.Add(resettable);
                }
            }
        }

        private void Start()
        {
            CachePlayer();
        }

        private void Update()
        {
            // Belt-and-braces fall detection in case the trigger volume is missed.
            if (player == null)
            {
                CachePlayer();
                return;
            }

            if (player.position.y < absoluteKillY)
            {
                RespawnPlayer();
            }
        }

        private void CachePlayer()
        {
            if (player == null)
            {
                PlayerController found = FindAnyObjectByType<PlayerController>();
                if (found != null)
                {
                    player = found.transform;
                    playerController = found;
                    return;
                }
            }

            if (player != null && playerController == null)
            {
                playerController = player.GetComponent<PlayerController>();
            }
        }

        /// <summary>
        /// Sends the player back to the starting line and clears every physics
        /// value that could leave the character stuck or still moving.
        /// </summary>
        public void RespawnPlayer()
        {
            if (Time.time < respawnLockUntil) return;

            if (player == null)
            {
                CachePlayer();
                if (player == null) return;
            }

            if (spawnPoint == null)
            {
                Debug.LogError("[RespawnManager] No PlayerSpawnPoint in the scene - cannot respawn.", this);
                return;
            }

            respawnLockUntil = Time.time + RespawnLockDuration;

            Vector3 target = spawnPoint.SpawnPosition;

            if (playerController != null)
            {
                playerController.Teleport(target);
            }
            else
            {
                Rigidbody2D body = player.GetComponent<Rigidbody2D>();
                if (body != null)
                {
                    body.linearVelocity = Vector2.zero;
                    body.angularVelocity = 0f;
                }
                player.SetPositionAndRotation(target, Quaternion.identity);
                Physics2D.SyncTransforms();
            }

            RespawnCount++;

            // Drag the camera back down with the character, so a respawn puts the
            // player and the view back at the starting line together.
            if (towerCamera != null) towerCamera.SnapTo(target.y + 0.6f);

            ResetLevelObjects();
            gameManager?.OnPlayerDied();
        }

        /// <summary>Returns every crate, barrel, ball, platform and hazard to its start state.</summary>
        public void ResetLevelObjects()
        {
            for (int i = 0; i < resettables.Count; i++)
            {
                resettables[i]?.ResetState();
            }
        }

        /// <summary>Called by a checkpoint. Only takes effect when checkpoints are enabled.</summary>
        public void OverrideSpawnPoint(PlayerSpawnPoint newSpawn)
        {
            if (useCheckpoints && newSpawn != null)
            {
                spawnPoint = newSpawn;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (spawnPoint == null) return;

            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.6f);
            Gizmos.DrawLine(spawnPoint.transform.position, spawnPoint.SpawnPosition);
            Gizmos.DrawWireCube(
                new Vector3(spawnPoint.SpawnPosition.x, absoluteKillY, 0f),
                new Vector3(5000f, 1f, 1f));
        }
    }
}
