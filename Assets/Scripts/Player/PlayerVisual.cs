using UnityEngine;

namespace Platformer
{
    /// <summary>
    /// Presentation layer for the player: sprite flipping plus the two Animator
    /// parameters the controller needs (grounded + horizontal speed).
    ///
    /// Kept separate from <see cref="PlayerController"/> so all input/physics work
    /// stays in one file and all animation work stays in another.
    /// </summary>
    [AddComponentMenu("Platformer/Player Visual")]
    public class PlayerVisual : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Animation Parameters")]
        [SerializeField] private string groundedParameter = "Grounded";
        [SerializeField] private string speedParameter = "Speed";
        [SerializeField] private string verticalParameter = "VerticalVelocity";
        [SerializeField] private float smoothSpeed = 12f;

        private Animator animator;
        private float smoothedSpeed;

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            animator = GetComponentInChildren<Animator>();
        }

        public void SetFacing(int direction)
        {
            if (spriteRenderer == null || direction == 0) return;

            // The supplied artwork faces right, so the default pose is unflipped.
            spriteRenderer.flipX = direction < 0;
        }

        public void SetGrounded(bool grounded)
        {
            if (animator == null) return;

            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == Animator.StringToHash(groundedParameter)
                    && parameter.type == AnimatorControllerParameterType.Bool)
                {
                    animator.SetBool(groundedParameter, grounded);
                }
            }
        }

        public void SetSpeed(float normalisedSpeed)
        {
            smoothedSpeed = Mathf.MoveTowards(smoothedSpeed, Mathf.Clamp01(normalisedSpeed),
                                              smoothSpeed * Time.deltaTime);
            if (animator == null) return;

            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == Animator.StringToHash(speedParameter)
                    && parameter.type == AnimatorControllerParameterType.Float)
                {
                    animator.SetFloat(speedParameter, smoothedSpeed);
                }
            }
        }

        /// <summary>Raw Y velocity, used to pick the rising / falling airborne poses.</summary>
        public void SetVerticalVelocity(float verticalVelocity)
        {
            if (animator == null) return;

            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == Animator.StringToHash(verticalParameter)
                    && parameter.type == AnimatorControllerParameterType.Float)
                {
                    animator.SetFloat(verticalParameter, verticalVelocity);
                }
            }
        }

        /// <summary>Called by the respawn system so animation never restarts mid pose.</summary>
        public void ResetVisuals()
        {
            smoothedSpeed = 0f;
            if (animator != null)
            {
                animator.Rebind();
                animator.Update(0f);
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = false;
            }
        }
    }
}
