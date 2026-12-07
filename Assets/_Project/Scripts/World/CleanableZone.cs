using System;
using UnityEngine;

namespace ArcaneRestoration.World
{
    /// <summary>
    /// One area of the plaza. Counts the waste items placed under it and, as they are sorted,
    /// brings its region of the <see cref="CityColorMap"/> from grey to full colour.
    /// </summary>
    [DisallowMultipleComponent]
    public class CleanableZone : MonoBehaviour
    {
        [Tooltip("Name shown to the player (wrist menu, messages).")]
        [SerializeField] string m_DisplayName = "Main Street";
        [Tooltip("Name of the matching region in the CityColorMap.")]
        [SerializeField] string m_RegionName = "MainStreet";
        [Tooltip("Speed of the colour transition (colour amount per second).")]
        [SerializeField] float m_ColourSpeed = 0.35f;

        CityColorMap m_Map;
        int m_Total;
        int m_Sorted;
        float m_DisplayedColour;

        static readonly float[] k_Thresholds = { 0.25f, 0.5f, 0.75f, 1f };

        public event Action<CleanableZone> ProgressChanged;
        /// <summary>Raised once for each of 25%, 50%, 75% and 100% when the zone's progress reaches it.</summary>
        public event Action<CleanableZone, float> ThresholdReached;

        public string regionName => m_RegionName;
        /// <summary>Name shown to the player, e.g. "Fountain & Canal".</summary>
        public string displayName => string.IsNullOrEmpty(m_DisplayName) ? name : m_DisplayName;
        public int total => m_Total;
        public int sorted => m_Sorted;
        /// <summary>Share of the zone's trash already sorted (0 while the zone has no trash yet).</summary>
        public float progress => m_Total == 0 ? 0f : (float)m_Sorted / m_Total;

        void Awake()
        {
            m_Total = GetComponentsInChildren<WasteItem>(true).Length;
            m_Map = FindAnyObjectByType<CityColorMap>();
        }

        /// <summary>Counts the zone's waste items again and restarts its progress (after the trash is spawned).</summary>
        public void Recount()
        {
            m_Total = GetComponentsInChildren<WasteItem>(true).Length;
            m_Sorted = 0;
            m_DisplayedColour = 0f;
            if (m_Map != null)
                m_Map.SetRegionColour(m_RegionName, 0f);
            ProgressChanged?.Invoke(this);
            CityCleanlinessManager.NotifyProgress();
        }

        void Start()
        {
            if (m_Map != null)
            {
                m_DisplayedColour = progress >= 1f ? 1f : 0f;
                m_Map.SetRegionColour(m_RegionName, m_DisplayedColour);
            }
            CityCleanlinessManager.Register(this);
        }

        void OnDestroy() => CityCleanlinessManager.Unregister(this);

        void Update()
        {
            if (m_Map == null)
                return;
            float target = progress;
            if (Mathf.Approximately(m_DisplayedColour, target))
                return;
            m_DisplayedColour = Mathf.MoveTowards(m_DisplayedColour, target, m_ColourSpeed * Time.deltaTime);
            m_Map.SetRegionColour(m_RegionName, m_DisplayedColour);
        }

        /// <summary>Called by a <see cref="WasteItem"/> once it has been sorted into the right bin.</summary>
        public void ReportSorted(WasteItem item)
        {
            float before = progress;
            m_Sorted = Mathf.Min(m_Sorted + 1, m_Total);
            float after = progress;
            ProgressChanged?.Invoke(this);
            foreach (float t in k_Thresholds)
                if (before < t && after >= t)
                    ThresholdReached?.Invoke(this, t);
            CityCleanlinessManager.NotifyProgress();
        }
    }
}
