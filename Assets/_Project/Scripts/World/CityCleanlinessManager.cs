using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneRestoration.World
{
    public static class CityCleanlinessManager
    {
        static readonly List<CleanableZone> s_Zones = new List<CleanableZone>();

        public static event Action<WasteItem, RecyclingBin, bool> SortAttempted;
        public static event Action<float> ProgressChanged;
        public static event Action CityCleaned;

        public static int correctSorts { get; private set; }
        public static int wrongSorts { get; private set; }
        public static int residentSorts { get; private set; }
        public static bool cityCleaned { get; private set; }
        public static IReadOnlyList<CleanableZone> zones => s_Zones;

        /// <summary>Time.time when the run started (set by <see cref="ResetRun"/>).</summary>
        public static float runStartTime { get; private set; }
        static float s_RunEndTime = -1f;

        /// <summary>Seconds from the start of the run until the city was clean (or until now).</summary>
        public static float runDuration => (s_RunEndTime >= 0f ? s_RunEndTime : Time.time) - runStartTime;

        /// <summary>Graffiti washed clean, over all zones.</summary>
        public static int graffitiWashed
        {
            get
            {
                int washed = 0;
                foreach (var z in s_Zones)
                    washed += z.graffitiTotal - z.graffitiRemaining;
                return washed;
            }
        }

        public static float accuracy => correctSorts + wrongSorts == 0 ? 1f : (float)correctSorts / (correctSorts + wrongSorts);

        public static float progress
        {
            get
            {
                float total = 0f, sorted = 0f;
                foreach (var z in s_Zones) { total += z.cleaningTotal; sorted += z.cleanedAmount; }
                return total == 0 ? 0f : sorted / total;
            }
        }

        public static float trashProgress
        {
            get
            {
                int total = 0, sorted = 0;
                foreach (var zone in s_Zones)
                {
                    total += zone.total;
                    sorted += zone.sorted;
                }
                return total == 0 ? 0f : (float)sorted / total;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Zones.Clear();
            ResetRun();
            SortAttempted = null;
            ProgressChanged = null;
            CityCleaned = null;
        }

        public static void ResetRun()
        {
            correctSorts = 0;
            wrongSorts = 0;
            residentSorts = 0;
            cityCleaned = false;
            runStartTime = Time.time;
            s_RunEndTime = -1f;
        }

        public static void ReportResidentSort(WasteItem item) => residentSorts++;

        internal static void Register(CleanableZone zone)
        {
            if (!s_Zones.Contains(zone))
                s_Zones.Add(zone);
        }

        internal static void Unregister(CleanableZone zone) => s_Zones.Remove(zone);

        internal static void ReportSort(WasteItem item, RecyclingBin bin, bool correct)
        {
            if (correct) correctSorts++; else wrongSorts++;
            SortAttempted?.Invoke(item, bin, correct);
        }

        internal static void NotifyProgress()
        {
            ProgressChanged?.Invoke(progress);
            if (!cityCleaned && AllZonesClean())
            {
                cityCleaned = true;
                s_RunEndTime = Time.time;
                CityCleaned?.Invoke();
            }
        }

        static bool AllZonesClean()
        {
            if (s_Zones.Count == 0)
                return false;
            foreach (var z in s_Zones)
                if (z.cleaningTotal == 0 || z.progress < 1f)
                    return false;
            return true;
        }
    }
}
