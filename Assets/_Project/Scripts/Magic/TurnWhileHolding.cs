using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace ArcaneRestoration.Magic
{
    /// <summary>
    /// Keeps smooth turning available while the wand levitates an item.
    /// The Starter Assets <see cref="ControllerInputActionManager"/> turns off every locomotion action of a hand
    /// while its Near-Far Interactor holds something far away, because the thumbstick also pushes and pulls the item.
    /// This component stops the thumbstick's x-axis from spinning the held item and re-enables the turn action,
    /// so x turns the player and y still pushes and pulls the item.
    /// </summary>
    [DisallowMultipleComponent]
    public class TurnWhileHolding : MonoBehaviour
    {
        [Tooltip("The hand whose Near-Far Interactor is watched (the wand hand).")]
        [SerializeField] InteractorHandedness m_Hand = InteractorHandedness.Right;
        [Tooltip("The smooth (continuous) turn action of that hand, e.g. XRI Right Locomotion/Turn.")]
        [SerializeField] InputActionReference m_TurnAction;

        NearFarInteractor m_Interactor;
        ControllerInputActionManager m_InputManager;
        bool m_Forcing;

        void Start()
        {
            foreach (var interactor in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include))
            {
                if (interactor.handedness != m_Hand)
                    continue;
                m_Interactor = interactor;
                m_InputManager = interactor.GetComponentInParent<ControllerInputActionManager>(true);
                break;
            }

            if (m_Interactor == null)
            {
                Debug.LogWarning($"{nameof(TurnWhileHolding)}: no Near-Far Interactor found for the {m_Hand} hand.", this);
                enabled = false;
                return;
            }

            // Spinning the held item with the x-axis is not useful here; that axis turns the player instead.
            if (m_Interactor.interactionAttachController is InteractionAttachController attach)
                attach.manipulationXAxisMode = InteractionAttachController.ManipulationXAxisMode.None;
        }

        void LateUpdate()
        {
            var action = m_TurnAction != null ? m_TurnAction.action : null;
            if (action == null)
                return;

            // Snap turn would fight with pulling the item (pulling back is a 180° turn), so only smooth turn is kept.
            bool smoothTurn = m_InputManager == null || m_InputManager.smoothTurnEnabled;

            if (smoothTurn && m_Interactor.hasSelection)
            {
                // The input manager disables the action when the selection starts; enable it again after that.
                if (!action.enabled)
                    action.Enable();
                m_Forcing = true;
            }
            else if (m_Forcing)
            {
                // Hand control back to the input manager, which enables what the current settings allow.
                m_Forcing = false;
                if (!smoothTurn && action.enabled)
                    action.Disable();
            }
        }
    }
}
