using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Platformer
{
    /// <summary>
    /// Deliberately minimal on-screen UI for the tower climb:
    ///
    ///  * the current floor, which the player genuinely needs
    ///  * a controls hint that fades itself out after a few seconds
    ///  * the "LEVEL COMPLETE!" panel, which only appears at the top
    ///
    /// Nothing else is drawn over the gameplay.
    /// </summary>
    [AddComponentMenu("Platformer/HUD Controller")]
    public class HUDController : MonoBehaviour
    {
        [Header("In Game")]
        [SerializeField] private Text controlsLabel;
        [SerializeField] private CanvasGroup controlsGroup;

        [Header("Level Complete Panel")]
        [SerializeField] private GameObject completePanel;
        [SerializeField] private Text completeTitle;
        [SerializeField] private Text completeStats;
        [SerializeField] private Text restartHint;
        [SerializeField] private CanvasGroup completeGroup;

        [Header("Presentation")]
        [SerializeField] private float controlsFadeDelay = 5f;
        [SerializeField] private float controlsFadeTime = 1.2f;
        [SerializeField] private float completeFadeIn = 0.45f;
        [SerializeField] private Color titleColour = new Color(1f, 0.97f, 0.9f, 1f);

        private GameManager game;

        private void Awake()
        {
            if (completePanel != null) completePanel.SetActive(false);
            SetGroup(completeGroup, 0f);
            if (controlsGroup != null) controlsGroup.blocksRaycasts = false;
        }

        private void Start()
        {
            Bind(FindAnyObjectByType<GameManager>());
            StartCoroutine(FadeControlsOut());
        }

        /// <summary>Connects the HUD to the game manager.</summary>
        public void Bind(GameManager manager)
        {
            game = manager;

            if (completeTitle != null)
            {
                completeTitle.text = "LEVEL COMPLETE!";
                completeTitle.color = titleColour;
            }

            if (restartHint != null) restartHint.text = "PRESS  R  TO RUN IT AGAIN";
        }

        private IEnumerator FadeControlsOut()
        {
            yield return new WaitForSecondsRealtime(controlsFadeDelay);
            if (controlsGroup == null) yield break;

            float t = 0f;
            while (t < controlsFadeTime)
            {
                t += Time.unscaledDeltaTime;
                SetGroup(controlsGroup, 1f - Mathf.Clamp01(t / controlsFadeTime));
                yield return null;
            }

            if (controlsLabel != null) controlsLabel.gameObject.SetActive(false);
        }

        /// <summary>Reveals the completion message. Runs on unscaled time.</summary>
        public void ShowLevelComplete(float elapsed, int deaths)
        {
            if (completePanel != null) completePanel.SetActive(true);
            SetGroup(completeGroup, 0f);

            if (completeStats != null)
            {
                int minutes = Mathf.FloorToInt(elapsed / 60f);
                int seconds = Mathf.FloorToInt(elapsed % 60f);
                completeStats.text = string.Format("TIME {0:00}:{1:00}     FALLS {2}",
                                                  minutes, seconds, deaths);
            }

            StartCoroutine(FadeComplete());
        }

        private IEnumerator FadeComplete()
        {
            float t = 0f;
            while (t < completeFadeIn)
            {
                t += Time.unscaledDeltaTime;
                SetGroup(completeGroup, Mathf.Clamp01(t / completeFadeIn));
                yield return null;
            }
            SetGroup(completeGroup, 1f);
        }

        private static void SetGroup(CanvasGroup group, float alpha)
        {
            if (group == null) return;
            group.alpha = alpha;
            group.blocksRaycasts = false;
        }
    }
}
