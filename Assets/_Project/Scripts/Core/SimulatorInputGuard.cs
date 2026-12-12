using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace ArcaneRestoration.Core
{
    [DefaultExecutionOrder(10000)]
    public class SimulatorInputGuard : MonoBehaviour
    {
        static readonly FieldInfo ScrollCache = typeof(XRInteractionSimulator).GetField(
            "m_MouseScrollValue", BindingFlags.NonPublic | BindingFlags.Instance);
        XRInteractionSimulator m_Simulator;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            if (FindAnyObjectByType<GameFlow>() != null && FindAnyObjectByType<SimulatorInputGuard>() == null)
                new GameObject("Simulator Input Guard").AddComponent<SimulatorInputGuard>();
        }

        void LateUpdate()
        {
            if (m_Simulator == null)
                m_Simulator = FindAnyObjectByType<XRInteractionSimulator>();
            if (m_Simulator == null || !m_Simulator.isActiveAndEnabled)
                return;
            ScrollCache?.SetValue(m_Simulator, Vector2.zero);
            if (m_Simulator.axis2DInput.ReadValue().sqrMagnitude > .0001f)
                return;
            foreach (var device in InputSystem.devices)
            {
                if (device is XRSimulatedController controller)
                {
                    if (controller.primary2DAxis.ReadValue() != Vector2.zero)
                        InputState.Change(controller.primary2DAxis, Vector2.zero);
                    if (controller.secondary2DAxis.ReadValue() != Vector2.zero)
                        InputState.Change(controller.secondary2DAxis, Vector2.zero);
                }
            }
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && m_Simulator != null && Keyboard.current != null)
                InputSystem.ResetDevice(Keyboard.current);
        }
    }
}
