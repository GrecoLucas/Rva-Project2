using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ArcaneRestoration.World
{
    [RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public class LightBundle : MonoBehaviour
    {
        const float k_ReturnDelay = 20f;

        XRGrabInteractable m_Grab;
        Rigidbody m_Body;
        XRBaseInputInteractor m_LastHand;
        Vector3 m_Home;
        float m_TimeDropped;
        bool m_Grabbed;
        bool m_Used;

        bool isHeld => m_Grab.isSelected;

        void Awake()
        {
            m_Home = transform.position;
            m_Body = GetComponent<Rigidbody>();
            m_Grab = GetComponent<XRGrabInteractable>();
        }

        void OnEnable() => m_Grab.selectEntered.AddListener(OnGrabbed);

        void OnDisable() => m_Grab.selectEntered.RemoveListener(OnGrabbed);

        void OnGrabbed(SelectEnterEventArgs args)
        {
            m_Grabbed = true;
            m_TimeDropped = 0f;
            m_LastHand = args.interactorObject as XRBaseInputInteractor;
            Feedback.Play(Feedback.Sound.Lift, transform.position);
        }

        void Update()
        {
            if (m_Used || isHeld)
                return;

            if (m_Grabbed)
                m_TimeDropped += Time.deltaTime;

            Vector3 position = transform.position;
            if (m_TimeDropped >= k_ReturnDelay || position.y < -2f || position.sqrMagnitude > 45f * 45f)
            {
                m_Grabbed = false;
                m_TimeDropped = 0f;
                m_LastHand = null;
                m_Body.linearVelocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
                m_Body.position = m_Home;
                m_Body.rotation = Quaternion.identity;
            }
        }

        internal bool TryUse()
        {
            if (!m_Grabbed || m_Used)
                return false;

            m_Used = true;
            if (m_LastHand != null)
                m_LastHand.SendHapticImpulse(.55f, .12f);
            if (isHeld && m_Grab.interactionManager != null)
                m_Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)m_Grab);

            gameObject.SetActive(false);
            Destroy(gameObject);
            return true;
        }
    }
}
