using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace ArcaneRestoration.Core
{
    /// <summary>
    /// Applies the comfort options of <see cref="GameSettings"/> to the player rig, at start and whenever they change:
    /// smooth or snap turn on both controllers, and the Starter Assets tunneling vignette while moving and turning.
    /// Everything is found at runtime, so the nested XR Origin prefab is left untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public class ComfortSettings : MonoBehaviour
    {
        [Tooltip("The Starter Assets TunnelingVignette prefab, spawned under the main camera.")]
        [SerializeField] GameObject m_VignettePrefab;

        readonly List<ControllerInputActionManager> m_Hands = new List<ControllerInputActionManager>();
        TunnelingVignetteController m_Vignette;
        bool m_Started;

        void OnEnable() => GameSettings.Changed += Apply;

        void OnDisable() => GameSettings.Changed -= Apply;

        void Start()
        {
            m_Hands.AddRange(FindObjectsByType<ControllerInputActionManager>(FindObjectsInactive.Include));
            CreateVignette();
            m_Started = true;
            Apply();
        }

        void Apply()
        {
            if (!m_Started)
                return;
            bool smooth = GameSettings.smoothTurn;
            foreach (var hand in m_Hands)
                if (hand != null && hand.smoothTurnEnabled != smooth)
                    hand.smoothTurnEnabled = smooth;
            if (m_Vignette != null)
                m_Vignette.gameObject.SetActive(GameSettings.vignette);
        }

        void CreateVignette()
        {
            var cam = Camera.main;
            if (m_VignettePrefab == null || cam == null)
            {
                Debug.LogWarning($"{nameof(ComfortSettings)}: no vignette prefab or main camera, the vignette is off.", this);
                return;
            }
            var go = Instantiate(m_VignettePrefab, cam.transform, false);
            go.name = m_VignettePrefab.name;
            m_Vignette = go.GetComponent<TunnelingVignetteController>();
            if (m_Vignette == null)
                return;

            // Only moving and turning darken the view (not gravity or the teleport that is switched off).
            var providers = new List<LocomotionVignetteProvider>();
            foreach (var provider in FindObjectsByType<LocomotionProvider>(FindObjectsInactive.Include))
                if (provider is ContinuousMoveProvider || provider is ContinuousTurnProvider || provider is SnapTurnProvider)
                    providers.Add(new LocomotionVignetteProvider { locomotionProvider = provider, enabled = true });
            m_Vignette.locomotionVignetteProviders = providers;
        }
    }
}
