using System.Collections;
using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Top level game state. Owns the run timer, the level-complete flow and the
    /// restart action, and is the single place the rest of the game asks
    /// "is the player currently allowed to play?".
    /// </summary>
    [AddComponentMenu("Platformer/Game Manager")]
    public class GameManager : MonoBehaviour
    {
        public enum GameState
        {
            Playing,
            LevelComplete
        }

        [Header("References")]
        [Tooltip("Drag the respawn manager here. Found automatically if left empty.")]
        [SerializeField] private RespawnManager respawnManager;

        [Tooltip("Drag the audio manager here. Found automatically if left empty.")]
        [SerializeField] private AudioManager audioManager;

        [Tooltip("Drag the HUD here. Found automatically if left empty.")]
        [SerializeField] private HUDController hud;

        [Header("Level")]
        [SerializeField] private string levelName = "SECTION 1 - TRAINING GROUNDS";
        [SerializeField] private string gameTitle = "RUN JUMP PRINCE";

        [Header("Options")]
        [SerializeField] private bool pauseTimeOnComplete = true;
        [SerializeField] private KeyCode restartKey = KeyCode.R;

        public GameState State { get; private set; } = GameState.Playing;
        public float ElapsedTime { get; private set; }
        public int Deaths { get; private set; }
        public string LevelName => levelName;
        public string GameTitle => gameTitle;

        private bool levelCompleteAnnounced;

        private void Awake()
        {
            if (respawnManager == null) respawnManager = FindAnyObjectByType<RespawnManager>();
            if (audioManager == null) audioManager = FindAnyObjectByType<AudioManager>();
            if (hud == null) hud = FindAnyObjectByType<HUDController>();
        }

        private void Start()
        {
            // Music starts once, here, and is never touched again by the respawn
            // system - so it keeps looping across deaths.
            if (audioManager != null)
            {
                audioManager.StartMusic();
            }

            if (hud != null)
            {
                hud.Bind(this);
            }
        }

        private void Update()
        {
            if (State == GameState.Playing)
            {
                ElapsedTime += Time.deltaTime;
            }

            if (restartKey != KeyCode.None && Input.GetKeyDown(restartKey))
            {
                RestartLevel();
            }
        }

        /// <summary>Called by the respawn manager every time the player falls.</summary>
        public void OnPlayerDied()
        {
            Deaths++;
        }

        /// <summary>
        /// Called by the finish trigger. Shows the completion message and stops the
        /// run, but never closes the application.
        /// </summary>
        public void CompleteLevel()
        {
            if (State == GameState.LevelComplete) return;

            State = GameState.LevelComplete;
            levelCompleteAnnounced = true;

            PlayerController player = FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                player.ControlEnabled = false;
            }

            if (audioManager != null)
            {
                audioManager.PlayLevelComplete();
            }

            StartCoroutine(CompleteSequence());

            Debug.Log($"[GameManager] Level complete in {ElapsedTime:F1}s with {Deaths} fall(s).");
        }

        private IEnumerator CompleteSequence()
        {
            if (pauseTimeOnComplete)
            {
                Time.timeScale = 0f;
            }

            yield return new WaitForSecondsRealtime(0.35f);
            hud?.ShowLevelComplete(ElapsedTime, Deaths);
        }

        /// <summary>Restarts the course from the beginning.</summary>
        public void RestartLevel()
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        private void OnDestroy()
        {
            if (levelCompleteAnnounced) Time.timeScale = 1f;
        }
    }
}
