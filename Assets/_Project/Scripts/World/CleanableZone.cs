using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneRestoration.World
{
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
        readonly List<GraffitiSurface> m_Graffiti = new List<GraffitiSurface>();
        float m_DisplayedColour;

        static readonly float[] k_Thresholds = { 0.25f, 0.5f, 0.75f, 1f };

        public event Action<CleanableZone> ProgressChanged;
        public event Action<CleanableZone, float> ThresholdReached;

        public string regionName => m_RegionName;
        public string displayName => string.IsNullOrEmpty(m_DisplayName) ? name : m_DisplayName;
        public int total => m_Total;
        public int sorted => m_Sorted;
        public int remainingTrash => m_Total - m_Sorted;
        public float trashProgress => m_Total == 0 ? 0f : (float)m_Sorted / m_Total;
        public float cleaningTotal => m_Total + m_Graffiti.Count;
        public float cleanedAmount
        {
            get
            {
                float amount = m_Sorted;
                foreach (var graffiti in m_Graffiti)
                    amount += graffiti.progress;
                return amount;
            }
        }
        public int graffitiTotal => m_Graffiti.Count;
        public int graffitiRemaining => m_Graffiti.FindAll(g => g.progress < 1f).Count;
        public float progress => cleaningTotal == 0 ? 0f : cleanedAmount / cleaningTotal;

        public void RegisterGraffiti(GraffitiSurface surface)
        {
            if (!m_Graffiti.Contains(surface))
                m_Graffiti.Add(surface);
        }

        public void ReportGraffitiProgress(float before) => NotifyChange(before);

        void Awake()
        {
            m_Total = GetComponentsInChildren<WasteItem>(true).Length;
            m_Map = FindAnyObjectByType<CityColorMap>();
        }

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

        public void ReportSorted(WasteItem item)
        {
            float before = progress;
            m_Sorted = Mathf.Min(m_Sorted + 1, m_Total);
            NotifyChange(before);
        }

        void NotifyChange(float before)
        {
            float after = progress;
            ProgressChanged?.Invoke(this);
            foreach (float t in k_Thresholds)
                if (before < t && after >= t)
                    ThresholdReached?.Invoke(this, t);
            CityCleanlinessManager.NotifyProgress();
        }
    }
}
