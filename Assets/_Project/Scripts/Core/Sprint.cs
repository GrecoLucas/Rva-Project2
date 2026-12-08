using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

namespace ArcaneRestoration.Core
{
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
            bool moving = m_MoveProvider != null
                && (m_MoveProvider.leftHandMoveInput.ReadValue() + m_MoveProvider.rightHandMoveInput.ReadValue()).sqrMagnitude > .01f;
            bool pressed;
            if (DesktopLocomotion.active)
            {
                var keyboard = Keyboard.current;
                pressed = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            }
            else
                pressed = m_SprintInput.action != null && m_SprintInput.action.IsPressed();
            SetSprinting(Application.isFocused && GameFlow.state == GameState.Playing && moving && pressed);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
                SetSprinting(false);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                SetSprinting(false);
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
