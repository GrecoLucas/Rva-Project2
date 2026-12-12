using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace ArcaneRestoration.Core
{
    [DefaultExecutionOrder(-1000)]
    public class DesktopLocomotion : MonoBehaviour, IXRInputValueReader<Vector2>
    {
        static DesktopLocomotion s_Instance;
        readonly XRInputValueReader<Vector2> m_ZeroMove = new XRInputValueReader<Vector2>(
            "No desktop movement on the right stick", XRInputValueReader.InputSourceMode.Unused);
        readonly XRInputValueReader<float> m_ZeroTranslation = new XRInputValueReader<float>(
            "No simulator body translation", XRInputValueReader.InputSourceMode.Unused);
        ContinuousMoveProvider m_Provider;
        XRInteractionSimulator m_Simulator;
        IXRInputValueReader<Vector2> m_LeftBypass;
        IXRInputValueReader<Vector2> m_RightBypass;
        IXRInputValueReader<float> m_XBypass;
        IXRInputValueReader<float> m_ZBypass;
        DynamicMoveProvider.MovementDirection m_LeftDirection;
        float m_NextSearch;

        public static bool active => s_Instance != null && s_Instance.m_Provider != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() => s_Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            if (FindAnyObjectByType<GameFlow>() != null && FindAnyObjectByType<DesktopLocomotion>() == null)
                new GameObject("Desktop Locomotion").AddComponent<DesktopLocomotion>();
        }

        void OnEnable() => s_Instance = this;

        void Update()
        {
            if (XRSettings.isDeviceActive)
            {
                Restore();
                return;
            }
            if (m_Provider != null || Time.unscaledTime < m_NextSearch)
                return;
            m_NextSearch = Time.unscaledTime + .5f;
            m_Simulator = FindAnyObjectByType<XRInteractionSimulator>();
            if (m_Simulator == null || !m_Simulator.isActiveAndEnabled)
                return;
            m_Provider = FindAnyObjectByType<ContinuousMoveProvider>();
            if (m_Provider == null)
                return;

            m_LeftBypass = m_Provider.leftHandMoveInput.bypass;
            m_RightBypass = m_Provider.rightHandMoveInput.bypass;
            m_XBypass = m_Simulator.translateXInput.bypass;
            m_ZBypass = m_Simulator.translateZInput.bypass;
            m_Provider.leftHandMoveInput.bypass = this;
            m_Provider.rightHandMoveInput.bypass = m_ZeroMove;
            m_Simulator.translateXInput.bypass = m_ZeroTranslation;
            m_Simulator.translateZInput.bypass = m_ZeroTranslation;
            if (m_Provider is DynamicMoveProvider dynamicMove)
            {
                m_LeftDirection = dynamicMove.leftHandMovementDirection;
                dynamicMove.leftHandMovementDirection = DynamicMoveProvider.MovementDirection.HeadRelative;
            }
        }

        public Vector2 ReadValue()
        {
            var keyboard = Keyboard.current;
            if (!Application.isFocused || keyboard == null || (GameFlow.state != GameState.Playing && GameFlow.state != GameState.Tutorial))
                return Vector2.zero;
            float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            float y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }

        public bool TryReadValue(out Vector2 value)
        {
            value = ReadValue();
            return value != Vector2.zero;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && active && Keyboard.current != null)
                InputSystem.ResetDevice(Keyboard.current);
        }

        void OnDisable()
        {
            Restore();
            if (s_Instance == this)
                s_Instance = null;
        }

        void Restore()
        {
            if (m_Provider != null)
            {
                m_Provider.leftHandMoveInput.bypass = m_LeftBypass;
                m_Provider.rightHandMoveInput.bypass = m_RightBypass;
                if (m_Provider is DynamicMoveProvider dynamicMove)
                    dynamicMove.leftHandMovementDirection = m_LeftDirection;
            }
            if (m_Simulator != null && m_Provider != null)
            {
                m_Simulator.translateXInput.bypass = m_XBypass;
                m_Simulator.translateZInput.bypass = m_ZBypass;
            }
            m_Provider = null;
        }
    }
}
