using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace ArcaneRestoration.Magic
{
    [DisallowMultipleComponent]
    public class TurnWhileHolding : MonoBehaviour
    {
        [Tooltip("The hand whose Near-Far Interactor is watched (the wand hand).")]
        [SerializeField] InteractorHandedness m_Hand = InteractorHandedness.Right;
        void Start()
        {
            foreach (var interactor in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include))
            {
                if (interactor.handedness != m_Hand)
                    continue;

                if (interactor.interactionAttachController is InteractionAttachController attach)
                    attach.manipulationXAxisMode = InteractionAttachController.ManipulationXAxisMode.None;

                var manager = interactor.GetComponentInParent<ControllerInputActionManager>(true);
                if (manager != null)
                    manager.keepTurnDuringManipulation = true;
            }
        }
    }
}
