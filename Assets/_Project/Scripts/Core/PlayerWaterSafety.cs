using ArcaneRestoration.UI;
using ArcaneRestoration.World;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;

namespace ArcaneRestoration.Core
{
    [DefaultExecutionOrder(22000)]
    public class PlayerWaterSafety : MonoBehaviour
    {
        static PlayerWaterSafety s_Instance;
        XROrigin m_Origin;
        CharacterController m_Controller;
        WaterVolume[] m_Water;
        float m_NextCheck;

        public static void EnsureAvailable()
        {
            if (s_Instance != null)
                return;
            s_Instance = FindAnyObjectByType<PlayerWaterSafety>();
            if (s_Instance == null)
                new GameObject("Player Water Safety").AddComponent<PlayerWaterSafety>();
        }

        void Awake()
        {
            s_Instance = this;
            m_Origin = FindAnyObjectByType<XROrigin>();
            m_Water = FindObjectsByType<WaterVolume>(FindObjectsInactive.Exclude);
            if (m_Origin == null)
                return;
            m_Controller = m_Origin.GetComponentInChildren<CharacterController>(true);
            if (m_Controller != null)
            {
                m_Controller.radius = Mathf.Max(.2f, m_Controller.radius);
                m_Controller.skinWidth = Mathf.Min(.025f, m_Controller.skinWidth);
                m_Controller.stepOffset = Mathf.Min(.22f, m_Controller.stepOffset);
            }
        }

        void LateUpdate()
        {
            if (m_Origin == null || m_Origin.Camera == null || Time.unscaledTime < m_NextCheck)
                return;
            m_NextCheck = Time.unscaledTime + .2f;
            Vector3 feet = m_Origin.Camera.transform.position;
            feet.y = m_Controller != null ? Mathf.Min(m_Controller.bounds.min.y, feet.y - .8f)
                : feet.y - 1.6f;
            foreach (var water in m_Water)
            {
                if (water == null || !water.isActiveAndEnabled || !water.ContainsPlayer(feet, 0f)
                    || feet.y > water.surfaceHeight + .6f)
                    continue;
                if (TryFindShore(feet, out var shore))
                    ReturnToShore(shore, feet);
                break;
            }
        }

        bool TryFindShore(Vector3 feet, out Vector3 shore)
        {
            for (float radius = 1f; radius <= 9f; radius += .75f)
            for (int step = 0; step < 20; step++)
            {
                float angle = step * Mathf.PI * .1f;
                Vector3 target = feet + new Vector3(Mathf.Cos(angle) * radius, 2f, Mathf.Sin(angle) * radius);
                if (!NavMesh.SamplePosition(target, out var hit, 2.5f, NavMesh.AllAreas))
                    continue;
                bool dry = true;
                foreach (var water in m_Water)
                    if (water != null && water.ContainsPlayer(hit.position, .45f))
                    {
                        dry = false;
                        break;
                    }
                if (!dry || !HasHeadroom(hit.position))
                    continue;
                shore = hit.position;
                return true;
            }
            shore = default;
            return false;
        }

        bool HasHeadroom(Vector3 floor)
        {
            float height = m_Controller != null ? Mathf.Max(1f, m_Controller.height) : 1.7f;
            float radius = m_Controller != null ? m_Controller.radius : .2f;
            var hits = Physics.OverlapCapsule(floor + Vector3.up * (radius + .04f),
                floor + Vector3.up * (height - radius), radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
                if (!hit.transform.IsChildOf(m_Origin.transform))
                    return false;
            return true;
        }

        void ReturnToShore(Vector3 shore, Vector3 feet)
        {
            float eyeHeight = Mathf.Clamp(m_Origin.Camera.transform.position.y - feet.y, 1.2f, 1.9f);
            bool enabled = m_Controller != null && m_Controller.enabled;
            if (enabled)
                m_Controller.enabled = false;
            m_Origin.MoveCameraToWorldLocation(shore + Vector3.up * (eyeHeight + .05f));
            foreach (var gravity in m_Origin.GetComponentsInChildren<GravityProvider>())
                gravity.ResetFallForce();
            if (enabled)
                m_Controller.enabled = true;
            Physics.SyncTransforms();
            MessageFeed.Show("Back on the walkway. You can keep cleaning the water from the bank.", MessageFeed.Kind.Hint, 1, 4f);
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }
    }
}
