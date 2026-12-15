using UnityEngine;
using UnityEngine.UI;

namespace Platformer
{
    /// <summary>
    /// The only piece of permanent on-screen information: how high the player
    /// has climbed. A tower game is unreadable without it.
    /// </summary>
    [AddComponentMenu("Platformer/Floor Counter")]
    public class FloorCounter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform player;
        [SerializeField] private Text label;

        [Header("Tower")]
        [Tooltip("World Y that counts as floor zero.")]
        [SerializeField] private float baseY = 0f;

        [Tooltip("Vertical distance between two floors, in world units.")]
        [SerializeField] private float floorHeight = 4f;

        [Header("Look")]
        [SerializeField] private Color textColour = new Color(1f, 1f, 1f, 0.92f);
        [SerializeField] private Color shadowColour = new Color(0f, 0f, 0f, 0.55f);

        private int highest = -1;

        private void Awake()
        {
            if (player == null)
            {
                PlayerController controller = FindAnyObjectByType<PlayerController>();
                if (controller != null) player = controller.transform;
            }

            if (label != null)
            {
                label.color = textColour;
                if (label.GetComponent<Shadow>() == null) label.gameObject.AddComponent<Shadow>();
                Shadow shadow = label.GetComponent<Shadow>();
                shadow.effectColor = shadowColour;
                shadow.effectDistance = new Vector2(2f, -2f);
            }
        }

        private void Update()
        {
            if (label == null) return;
            if (player == null)
            {
                PlayerController controller = FindAnyObjectByType<PlayerController>();
                if (controller == null) return;
                player = controller.transform;
            }

            int floor = Mathf.Max(0, Mathf.FloorToInt((player.position.y - baseY) / floorHeight));

            // Only show a new value when it changes, so the number does not flicker.
            if (floor == highest) return;
            highest = floor;
            label.text = "FLOOR " + floor;
        }

        /// <summary>Clears the cached value so the label refreshes after a respawn.</summary>
        public void Refresh()
        {
            highest = -1;
        }
    }
}
