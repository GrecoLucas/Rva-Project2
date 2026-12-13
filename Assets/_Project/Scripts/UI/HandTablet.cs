using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// The tablet the player carries in the left hand. Its screen shows the tutorial, then the city progress
    /// (<see cref="WristMenu"/>), with the messages (<see cref="MessageFeed"/>) as notifications at the top.
    /// </summary>
    [DisallowMultipleComponent]
    public class HandTablet : MonoBehaviour
    {
        // Pose on the left controller: above it, with the top of the screen raised towards the player.
        static readonly Vector3 k_HandPosition = new Vector3(0f, .10f, .12f);
        static readonly Vector3 k_HandEuler = new Vector3(-30f, 0f, 0f);
        // Simulator only: where F1 holds the tablet, relative to the head.
        static readonly Vector3 k_DesktopOffset = new Vector3(0f, -.06f, .42f);

        const float k_ScreenWidth = .214f;
        const float k_PageHeight = .300f;
        const float k_PageCentre = -.026f;
        const float k_BannerCentre = .152f;
        const float k_ScreenBottom = -.174f;

        static HandTablet s_Instance;

        Transform m_Hand;
        Transform m_Body;
        GameObject m_ProgressPage;
        GameObject m_TutorialPage;
        HapticImpulsePlayer m_Haptics;
        bool m_Stowed;
        bool m_HeldUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;

        /// <summary>The tablet, created on first use. Null when the rig has no left controller.</summary>
        public static HandTablet Get()
        {
            if (s_Instance != null)
                return s_Instance;
            var modality = FindAnyObjectByType<XRInputModalityManager>();
            if (modality == null || modality.leftController == null)
            {
                Debug.LogWarning($"{nameof(HandTablet)}: no left controller in the XR Origin, there is no tablet.");
                return null;
            }
            var root = new GameObject("Hand Tablet");
            root.transform.SetParent(modality.leftController.transform, false);
            s_Instance = root.AddComponent<HandTablet>();
            s_Instance.Build(modality.leftController.transform);
            return s_Instance;
        }

        void Build(Transform hand)
        {
            m_Hand = hand;
            m_Haptics = hand.GetComponentInChildren<HapticImpulsePlayer>(true);
            m_Body = new GameObject("Body").transform;
            m_Body.SetParent(transform, false);
            Props.Spawn("Tablet", m_Body);
            PutInHand();
            Refresh();
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        void Update() => Refresh();

        void Refresh()
        {
            var state = GameFlow.state;
            bool tutorial = state == GameState.Tutorial;
            SetActive(m_Body.gameObject, !m_Stowed && state != GameState.Menu && state != GameState.Summary);
            SetActive(m_TutorialPage, tutorial);
            SetActive(m_ProgressPage, !tutorial);
        }

        static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
                go.SetActive(active);
        }

        public void SetProgressPage(Transform panel) => m_ProgressPage = MountPage(panel);

        public void SetTutorialPage(Transform panel) => m_TutorialPage = MountPage(panel);

        GameObject MountPage(Transform panel)
        {
            WorldCanvas.DisableDragging(panel);
            Vector2 size = ((RectTransform)panel).sizeDelta;
            Mount(panel, Mathf.Min(k_ScreenWidth / size.x, k_PageHeight / size.y), k_PageCentre, .002f);
            Refresh();
            return panel.gameObject;
        }

        /// <summary>Puts the message canvas at the top of the screen.</summary>
        public void SetBanner(RectTransform canvas) =>
            Mount(canvas, k_ScreenWidth / canvas.sizeDelta.x, k_BannerCentre, .003f);

        /// <summary>Puts a card over the bottom of the page.</summary>
        public void SetCard(RectTransform canvas)
        {
            float scale = k_ScreenWidth / canvas.sizeDelta.x;
            Mount(canvas, scale, k_ScreenBottom + canvas.sizeDelta.y * scale * .5f, .006f);
        }

        void Mount(Transform canvas, float scale, float centre, float height)
        {
            canvas.SetParent(m_Body, false);
            canvas.localPosition = new Vector3(0f, height, centre);
            canvas.localRotation = WorldCanvas.FaceUp;
            canvas.localScale = Vector3.one * scale;
        }

        /// <summary>Puts the tablet away or takes it out. In the simulator, holds it in front of the view or puts it back.</summary>
        public void Toggle()
        {
            if (XRSettings.isDeviceActive)
            {
                m_Stowed = !m_Stowed;
                Pulse();
                return;
            }
            m_HeldUp = !m_HeldUp;
            if (m_HeldUp && Camera.main != null)
                HoldUp(Camera.main.transform);
            else
                PutInHand();
        }

        public static void Pulse(float amplitude = .4f, float duration = .12f)
        {
            if (s_Instance != null && s_Instance.m_Haptics != null && s_Instance.m_Haptics.isActiveAndEnabled)
                s_Instance.m_Haptics.SendHapticImpulse(amplitude, duration);
        }

        void PutInHand()
        {
            m_HeldUp = false;
            transform.SetParent(m_Hand, false);
            transform.localPosition = k_HandPosition;
            transform.localRotation = Quaternion.Euler(k_HandEuler);
        }

        void HoldUp(Transform head)
        {
            transform.SetParent(head.parent, true);
            Vector3 position = head.TransformPoint(k_DesktopOffset);
            Vector3 towardsHead = (head.position - position).normalized;
            transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(head.up, towardsHead), towardsHead));
        }
    }
}
