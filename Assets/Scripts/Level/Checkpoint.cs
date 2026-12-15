using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Optional mid-level progress marker. Lights up when the player passes it and
    /// can become the respawn location - but only when
    /// <c>RespawnManager.useCheckpoints</c> is switched on. The default is off so
    /// that falling always sends the player back to the starting line, as the
    /// assignment requires.
    /// </summary>
    [AddComponentMenu("Platformer/Checkpoint")]
    [RequireComponent(typeof(BoxCollider2D))]
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField] private PlayerSpawnPoint spawnPoint;
        [SerializeField] private RespawnManager respawnManager;
        [SerializeField] private SpriteRenderer flagRenderer;
        [SerializeField] private Color inactiveColour = new Color(0.55f, 0.55f, 0.6f, 1f);
        [SerializeField] private Color activeColour = new Color(0.85f, 0.25f, 0.3f, 1f);

        private bool reached;

        private void Awake()
        {
            if (respawnManager == null) respawnManager = FindAnyObjectByType<RespawnManager>();
            if (flagRenderer == null) flagRenderer = GetComponentInChildren<SpriteRenderer>();

            BoxCollider2D trigger = GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;

            SetReached(false);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (reached || !other.CompareTag("Player")) return;

            reached = true;
            SetReached(true);
            respawnManager?.OverrideSpawnPoint(spawnPoint != null ? spawnPoint : null);
        }

        private void SetReached(bool value)
        {
            if (flagRenderer != null)
            {
                flagRenderer.color = value ? activeColour : inactiveColour;
            }
        }
    }
}
