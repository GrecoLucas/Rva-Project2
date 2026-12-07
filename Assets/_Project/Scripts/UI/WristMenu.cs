using System.Collections.Generic;
using ArcaneRestoration.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.UI.BodyUI;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// Wrist menu on the left controller: progress per zone, items sorted, accuracy, what the city cleaned,
    /// a hints toggle, Restart and Menu. The XRI <see cref="HandMenu"/> shows it when the left controller is turned
    /// towards the player; the left Menu button pins it in front of the player (and unpins it).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MenuRows))]
    public class WristMenu : MonoBehaviour
    {
        [Tooltip("The XRI Hand Menu, on a GameObject left inactive in the prefab: its palm anchors are set before it wakes up.")]
        [SerializeField] HandMenu m_HandMenu;
        [Tooltip("Toggles the pinned menu (left controller Menu button by default).")]
        [SerializeField] InputActionProperty m_PinInput = new InputActionProperty(
            new InputAction("Pin Wrist Menu", InputActionType.Button, "<XRController>{LeftHand}/{MenuButton}"));
        [Tooltip("Where the pinned menu goes, relative to the head (metres).")]
        [SerializeField] Vector3 m_PinnedOffset = new Vector3(0f, -0.15f, 0.5f);

        MenuRows m_Rows;
        readonly List<CleanableZone> m_Zones = new List<CleanableZone>();
        readonly List<MenuRows.ProgressRow> m_ZoneRows = new List<MenuRows.ProgressRow>();
        TMP_Text m_Stats;
        bool m_Pinned;

        public bool isPinned => m_Pinned;

        void Awake()
        {
            m_Rows = GetComponent<MenuRows>();
            SetUpHandMenu();
        }

        void Start()
        {
            // Zones in hierarchy order, the same order as on the plaza map.
            var zones = FindObjectsByType<CleanableZone>(FindObjectsInactive.Exclude);
            System.Array.Sort(zones, (a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
            foreach (var zone in zones)
            {
                m_Zones.Add(zone);
                m_ZoneRows.Add(m_Rows.AddProgress(zone.displayName));
            }
            m_Stats = m_Rows.AddText("", 90f);
            m_Rows.AddToggle("Hints", () => GameSettings.hints, v => GameSettings.hints = v);
            m_Rows.AddButton("New run", "Restart", OnRestart);
            m_Rows.AddButton("Start menu", "Menu", OnMenu);
            Refresh();
        }

        void OnEnable()
        {
            m_PinInput.action?.Enable();
            CityCleanlinessManager.ProgressChanged += OnProgressChanged;
            CityCleanlinessManager.SortAttempted += OnSortAttempted;
            GameSettings.Changed += m_Rows.Refresh;
        }

        void OnDisable()
        {
            m_PinInput.action?.Disable();
            CityCleanlinessManager.ProgressChanged -= OnProgressChanged;
            CityCleanlinessManager.SortAttempted -= OnSortAttempted;
            GameSettings.Changed -= m_Rows.Refresh;
        }

        void Update()
        {
            var action = m_PinInput.action;
            if (action != null && action.WasPressedThisFrame())
                SetPinned(!m_Pinned);
        }

        /// <summary>Pins the menu in front of the player, or gives it back to the wrist.</summary>
        public void SetPinned(bool pinned)
        {
            if (m_HandMenu == null || m_Pinned == pinned)
                return;
            m_Pinned = pinned;
            // Disabling the Hand Menu leaves its UI visible at full scale; enabling it again hides it until the wrist turns.
            m_HandMenu.enabled = !pinned;
            if (!pinned)
                return;

            var cam = Camera.main;
            var ui = m_HandMenu.handMenuUIGameObject;
            if (cam == null || ui == null)
                return;
            var head = cam.transform;
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f)
                forward = head.up;
            var flat = Quaternion.LookRotation(forward.normalized, Vector3.up);
            ui.transform.SetPositionAndRotation(head.position + flat * m_PinnedOffset, flat);
            Refresh();
        }

        void SetUpHandMenu()
        {
            if (m_HandMenu == null)
                return;
            var modality = FindAnyObjectByType<XRInputModalityManager>();
            Transform left = modality != null && modality.leftController != null ? modality.leftController.transform : null;
            Transform right = modality != null && modality.rightController != null ? modality.rightController.transform : null;
            if (left == null || right == null)
            {
                Debug.LogWarning($"{nameof(WristMenu)}: controllers not found in the XR Origin, the wrist menu stays off.", this);
                return;
            }
            m_HandMenu.leftPalmAnchor = left;
            m_HandMenu.rightPalmAnchor = right;
            m_HandMenu.menuHandedness = HandMenu.MenuHandedness.Left;
            m_HandMenu.gameObject.SetActive(true);
        }

        void OnProgressChanged(float progress) => Refresh();

        void OnSortAttempted(WasteItem item, RecyclingBin bin, bool correct) => Refresh();

        void Refresh()
        {
            for (int i = 0; i < m_Zones.Count; i++)
            {
                var zone = m_Zones[i];
                if (zone != null && m_ZoneRows[i] != null)
                    m_ZoneRows[i].Set(zone.progress, $"{zone.sorted}/{zone.total}");
            }
            if (m_Stats != null)
                m_Stats.text = $"Items sorted: {CityCleanlinessManager.correctSorts}\n" +
                               $"Accuracy: {Mathf.RoundToInt(CityCleanlinessManager.accuracy * 100f)}%\n" +
                               $"The city helped: {CityCleanlinessManager.residentSorts}";
        }

        static void OnRestart()
        {
            if (GameFlow.instance != null)
                GameFlow.instance.Restart();
        }

        static void OnMenu()
        {
            if (GameFlow.instance != null)
                GameFlow.instance.BackToMenu();
        }
    }
}
