using System.Collections.Generic;
using ArcaneRestoration.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.UI.BodyUI;

namespace ArcaneRestoration.UI
{
    /// <summary>The city progress page of the <see cref="HandTablet"/>: zones, stats, Hints, Restart and Menu.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MenuRows))]
    public class WristMenu : MonoBehaviour
    {
        [Tooltip("Holds the panel in the prefab. It stays inactive: the panel moves to the tablet in the left hand.")]
        [SerializeField] HandMenu m_HandMenu;
        [Tooltip("Puts the tablet away or takes it out (left controller Menu button by default; F1 in the simulator).")]
        [SerializeField] InputActionProperty m_PinInput = new InputActionProperty(
            new InputAction("Pin Wrist Menu", InputActionType.Button, "<XRController>{LeftHand}/{MenuButton}"));

        MenuRows m_Rows;
        readonly List<CleanableZone> m_Zones = new List<CleanableZone>();
        readonly List<MenuRows.ProgressRow> m_ZoneRows = new List<MenuRows.ProgressRow>();
        TMP_Text m_Stats;
        HandTablet m_Tablet;

        void Awake()
        {
            m_Rows = GetComponent<MenuRows>();
            MoveToTablet();
        }

        void Start()
        {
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
            if (m_Tablet == null)
                return;
            var action = m_PinInput.action;
            var keyboard = Keyboard.current;
            if ((action != null && action.WasPressedThisFrame()) || (keyboard != null && keyboard.f1Key.wasPressedThisFrame))
                m_Tablet.Toggle();
        }

        void MoveToTablet()
        {
            var holder = m_HandMenu != null ? m_HandMenu.handMenuUIGameObject : null;
            if (holder == null || holder.transform.childCount == 0)
                return;
            m_Tablet = HandTablet.Get();
            if (m_Tablet != null)
                m_Tablet.SetProgressPage(holder.transform.GetChild(0));
        }

        void OnProgressChanged(float progress) => Refresh();

        void OnSortAttempted(WasteItem item, RecyclingBin bin, bool correct) => Refresh();

        void Refresh()
        {
            for (int i = 0; i < m_Zones.Count; i++)
            {
                var zone = m_Zones[i];
                if (zone != null && m_ZoneRows[i] != null)
                    m_ZoneRows[i].Set(zone.progress, $"{zone.sorted}/{zone.total} trash · {zone.graffitiRemaining} graffiti");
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
