using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Single persistent point of control for all audio.
    ///
    /// The background music lives on its own looping AudioSource that is started
    /// once when gameplay begins. Respawning the player never touches it, so the
    /// track keeps playing continuously no matter how many times the player falls.
    /// </summary>
    [AddComponentMenu("Platformer/Audio Manager")]
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Background Music")]
        [Tooltip("Drag your looping music track here. Leave empty and the game still "
                 + "runs - the inspector will just report that no track is assigned.")]
        [SerializeField] private AudioClip musicClip;

        [Range(0f, 1f)]
        [SerializeField] private float musicVolume = 0.35f;

        [Header("Sound Effects")]
        [Range(0f, 1f)]
        [SerializeField] private float sfxVolume = 0.7f;

        [Tooltip("Played once when the finish line is reached.")]
        [SerializeField] private AudioClip levelCompleteClip;

        private AudioSource musicSource;
        private AudioSource sfxSource;

        public bool IsMusicPlaying => musicSource != null && musicSource.isPlaying;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Create the sources automatically so the project works even if the
            // components were not added by hand in the Inspector. A child object
            // named "MusicSource" is used when the scene provides one.
            musicSource = gameObject.GetComponent<AudioSource>();
            if (musicSource == null)
            {
                Transform child = transform.Find("MusicSource");
                musicSource = child != null ? child.GetComponent<AudioSource>() : null;
            }
            if (musicSource == null) musicSource = gameObject.AddComponent<AudioSource>();

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;

            musicSource.playOnAwake = false;
            musicSource.loop = true;                 // continuous looping music
            musicSource.spatialBlend = 0f;
            musicSource.volume = musicVolume;
        }

        /// <summary>Starts the looping track. Safe to call more than once.</summary>
        public void StartMusic()
        {
            if (musicSource == null) return;

            if (musicClip == null)
            {
                Debug.LogWarning("[AudioManager] No music clip assigned. Drop an AudioClip into "
                                 + "AudioManager > Music Clip in the Inspector to hear music.", this);
                return;
            }

            if (musicSource.clip == musicClip && musicSource.isPlaying) return;

            musicSource.clip = musicClip;
            musicSource.loop = true;
            musicSource.volume = musicVolume;
            musicSource.Play();
        }

        public void StopMusic()
        {
            if (musicSource != null && musicSource.isPlaying)
            {
                musicSource.Stop();
            }
        }

        /// <summary>Fire-and-forget one shot, used for jumps, landings and pickups.</summary>
        public void PlaySfx(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null || sfxSource == null) return;
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(sfxVolume * volumeScale));
        }

        public void PlayLevelComplete()
        {
            PlaySfx(levelCompleteClip, 1f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
