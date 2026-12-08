using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ArcaneRestoration.World
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public class WasteItem : MonoBehaviour
    {
        public static event Action<WasteItem> AnyGrabbed;
        public static event Action<WasteItem> AnyReleased;

        static readonly List<WasteItem> s_All = new List<WasteItem>();

        public static IReadOnlyList<WasteItem> all => s_All;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_All.Clear();

        [SerializeField] WasteCategory m_Category;
        [SerializeField] string m_DisplayName = "Trash";
        [Tooltip("Short material description shown on the floating label, e.g. \"PET plastic\".")]
        [SerializeField] string m_MaterialDescription = "";

        [Header("Holding feedback")]
        [SerializeField, Range(0f, 1f)] float m_HoldRumbleAmplitude = 0.06f;
        [SerializeField] float m_HoldRumbleInterval = 0.12f;

        [Header("Safety net")]
        [Tooltip("An item that stays below this height (fell out of the world) is put back where it started.")]
        [SerializeField] float m_LostBelowHeight = -3f;
        [Tooltip("An item that stays farther than this from the plaza centre is put back where it started.")]
        [SerializeField] float m_PlayAreaRadius = 45f;
        [Tooltip("Seconds an item has to stay lost before it is put back.")]
        [SerializeField] float m_LostDelay = 2f;

        XRGrabInteractable m_Grab;
        Rigidbody m_Body;
        bool m_MakeDynamicOnRelease;
        Coroutine m_ReleaseRoutine;
        bool m_Consumed;
        float m_NextRumble;
        Vector3 m_HomePosition;
        Quaternion m_HomeRotation;
        bool m_HomeKinematic;
        float m_LostFor;

        public WasteCategory category => m_Category;
        public string displayName => m_DisplayName;
        public string materialDescription => m_MaterialDescription;
        public bool isHeld => m_Grab != null && m_Grab.isSelected;
        public bool isConsumed => m_Consumed;
        public bool isFloating { get; private set; }
        public CleanableZone zone { get; private set; }
        public bool isCarried { get; private set; }
        public object reservedBy { get; set; }

        public XRBaseInputInteractor lastInteractor { get; private set; }

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Body = GetComponent<Rigidbody>();
            RecordHome();
            zone = GetComponentInParent<CleanableZone>();
        }

        public void RecordHome()
        {
            m_MakeDynamicOnRelease = m_Body.isKinematic;
            m_HomeKinematic = m_Body.isKinematic;
            m_HomePosition = transform.position;
            m_HomeRotation = transform.rotation;
        }

        void OnEnable()
        {
            s_All.Add(this);
            m_Grab.selectEntered.AddListener(OnSelectEntered);
            m_Grab.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            s_All.Remove(this);
            m_Grab.selectEntered.RemoveListener(OnSelectEntered);
            m_Grab.selectExited.RemoveListener(OnSelectExited);
        }

        void Update()
        {
            if (!isHeld)
            {
                CheckLost();
                return;
            }

            m_LostFor = 0f;
            if (lastInteractor == null || Time.time < m_NextRumble)
                return;
            m_NextRumble = Time.time + m_HoldRumbleInterval;
            lastInteractor.SendHapticImpulse(m_HoldRumbleAmplitude, m_HoldRumbleInterval);
        }

        void CheckLost()
        {
            if (m_Consumed || isCarried)
                return;
            Vector3 p = transform.position;
            bool lost = p.y < m_LostBelowHeight || p.x * p.x + p.z * p.z > m_PlayAreaRadius * m_PlayAreaRadius;
            m_LostFor = lost ? m_LostFor + Time.deltaTime : 0f;
            if (m_LostFor >= m_LostDelay)
                ReturnHome();
        }

        public void ReturnHome()
        {
            if (m_Consumed)
                return;
            ForceRelease();
            StopReleaseRoutine();
            m_LostFor = 0f;
            isFloating = false;
            if (!m_Body.isKinematic)
            {
                m_Body.linearVelocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
            }
            m_Body.isKinematic = m_HomeKinematic;
            m_MakeDynamicOnRelease = m_HomeKinematic;
            m_Body.position = m_HomePosition;
            m_Body.rotation = m_HomeRotation;
            transform.SetPositionAndRotation(m_HomePosition, m_HomeRotation);
            Feedback.Sparkle(m_HomePosition, Color.white);
        }

        public void BeginFloating()
        {
            StopReleaseRoutine();
            if (!m_Body.isKinematic)
            {
                m_Body.linearVelocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
            }
            m_Body.isKinematic = true;
            m_MakeDynamicOnRelease = true;
            m_LostFor = 0f;
            isFloating = true;
        }

        void StopReleaseRoutine()
        {
            if (m_ReleaseRoutine == null)
                return;
            StopCoroutine(m_ReleaseRoutine);
            m_ReleaseRoutine = null;
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            isFloating = false;
            lastInteractor = args.interactorObject as XRBaseInputInteractor;
            Feedback.Play(Feedback.Sound.Lift, transform.position);
            AnyGrabbed?.Invoke(this);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (m_Consumed)
                return;
            if (m_MakeDynamicOnRelease)
                m_ReleaseRoutine = StartCoroutine(MakeDynamicNextFrame());
            Feedback.Play(Feedback.Sound.Release, transform.position, 0.6f);
            AnyReleased?.Invoke(this);
        }

        IEnumerator MakeDynamicNextFrame()
        {
            yield return null;
            m_ReleaseRoutine = null;
            m_MakeDynamicOnRelease = false;
            m_Body.isKinematic = false;
        }

        public void Haptic(float amplitude, float duration)
        {
            if (lastInteractor != null)
                lastInteractor.SendHapticImpulse(amplitude, duration);
        }

        public void ForceRelease()
        {
            if (m_Grab.isSelected && m_Grab.interactionManager != null)
                m_Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)m_Grab);
        }

        public void BeginCarry()
        {
            if (m_Consumed || isCarried)
                return;
            ForceRelease();
            StopReleaseRoutine();
            isFloating = false;
            isCarried = true;
            m_LostFor = 0f;
            if (!m_Body.isKinematic)
            {
                m_Body.linearVelocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
            }
            m_Body.isKinematic = true;
            m_Grab.enabled = false;
            SetColliders(false);
        }

        public void EndCarry()
        {
            if (!isCarried)
                return;
            isCarried = false;
            reservedBy = null;
            if (m_Consumed)
                return;
            m_Grab.enabled = true;
            SetColliders(true);
            m_MakeDynamicOnRelease = false;
            m_Body.isKinematic = false;
        }

        void SetColliders(bool enabled)
        {
            foreach (var c in GetComponentsInChildren<Collider>())
                c.enabled = enabled;
        }

        public void ConsumeInto(Transform mouth, Action onFinished)
        {
            if (m_Consumed)
                return;
            m_Consumed = true;
            isCarried = false;
            bool wasHeld = isHeld;
            ForceRelease();
            if (wasHeld)
                AnyReleased?.Invoke(this);
            m_Grab.enabled = false;
            m_Body.isKinematic = true;
            SetColliders(false);
            StartCoroutine(ConsumeRoutine(mouth, onFinished));
        }

        IEnumerator ConsumeRoutine(Transform mouth, Action onFinished)
        {
            const float duration = 0.35f;
            Vector3 startPos = transform.position;
            Vector3 startScale = transform.localScale;
            Vector3 inside = mouth.position + mouth.forward * 0.25f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                transform.position = Vector3.Lerp(startPos, inside, k * k);
                transform.localScale = startScale * (1f - k * 0.9f);
                transform.Rotate(0f, 720f * Time.deltaTime, 0f, Space.World);
                yield return null;
            }
            gameObject.SetActive(false);
            if (zone != null)
                zone.ReportSorted(this);
            onFinished?.Invoke();
        }
    }
}
