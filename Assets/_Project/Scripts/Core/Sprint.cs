using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

namespace ArcaneRestoration.Core
{
    /// <summary>
    /// Makes the player walk faster while a button is held (A on the right Quest controller by default).
    /// It scales the move speed of the <see cref="ContinuousMoveProvider"/> and restores it on release.
    /// </summary>
    [DisallowMultipleComponent]
    public class Sprint : MonoBehaviour
    {
        [Tooltip("The move provider to speed up. Found in the scene when left empty.")]
        [SerializeField] ContinuousMoveProvider m_MoveProvider;
        [Tooltip("Hold to sprint.")]
        [SerializeField] InputActionProperty m_SprintInput = new InputActionProperty(
            new InputAction("Sprint", InputActionType.Button, "<XRController>{RightHand}/{PrimaryButton}"));
        [SerializeField, Range(1f, 4f)] float m_SpeedMultiplier = 2f;

        float m_BaseSpeed;
        bool m_Sprinting;

        public bool isSprinting => m_Sprinting;

        void Awake()
        {
            if (m_MoveProvider == null)
                m_MoveProvider = FindAnyObjectByType<ContinuousMoveProvider>(FindObjectsInactive.Include);
            if (m_MoveProvider != null)
                m_BaseSpeed = m_MoveProvider.moveSpeed;
        }

        void OnEnable() => m_SprintInput.action?.Enable();

        void OnDisable()
        {
            m_SprintInput.action?.Disable();
            SetSprinting(false);
        }

        void Update()
        {
            var action = m_SprintInput.action;
            SetSprinting(action != null && action.IsPressed());
        }

        void SetSprinting(bool sprinting)
        {
            if (sprinting == m_Sprinting || m_MoveProvider == null)
                return;
            m_Sprinting = sprinting;
            m_MoveProvider.moveSpeed = sprinting ? m_BaseSpeed * m_SpeedMultiplier : m_BaseSpeed;
        }
    }
}
