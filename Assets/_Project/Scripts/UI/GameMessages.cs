using System.Collections.Generic;
using ArcaneRestoration.People;
using ArcaneRestoration.World;
using UnityEngine;

namespace ArcaneRestoration.UI
{
    [DisallowMultipleComponent]
    public class GameMessages : MonoBehaviour
    {
        [Tooltip("Seconds without sorting before a reminder of where trash is left (hints on).")]
        [SerializeField] float m_IdleSeconds = 45f;

        readonly HashSet<WasteCategory> m_WrongShown = new HashSet<WasteCategory>();
        readonly List<CleanableZone> m_Zones = new List<CleanableZone>();
        float m_LastActivity;
        float m_NextGraffitiCheck;
        bool m_GraffitiHintShown;
        bool m_HelpShown;

        void OnEnable()
        {
            GameFlow.StateChanged += OnStateChanged;
            CityCleanlinessManager.SortAttempted += OnSortAttempted;
            CityCleanlinessManager.CityCleaned += OnCityCleaned;
            Resident.StartedHelping += OnResidentHelping;
        }

        void OnDisable()
        {
            GameFlow.StateChanged -= OnStateChanged;
            CityCleanlinessManager.SortAttempted -= OnSortAttempted;
            CityCleanlinessManager.CityCleaned -= OnCityCleaned;
            Resident.StartedHelping -= OnResidentHelping;
            foreach (var zone in m_Zones)
                if (zone != null)
                    zone.ThresholdReached -= OnThresholdReached;
            m_Zones.Clear();
        }

        void Start()
        {
            foreach (var zone in FindObjectsByType<CleanableZone>(FindObjectsInactive.Exclude))
            {
                zone.ThresholdReached += OnThresholdReached;
                m_Zones.Add(zone);
            }
            m_LastActivity = Time.time;
            if (GameFlow.state == GameState.Playing)
                OnStateChanged(GameState.Playing);
        }

        void Update()
        {
            if (GameFlow.state != GameState.Playing || !GameSettings.hints)
            {
                m_LastActivity = Time.time;
                return;
            }
            CheckForNearbyGraffiti();
            if (Time.time - m_LastActivity < m_IdleSeconds)
                return;
            m_LastActivity = Time.time;

            CleanableZone dirtiest = null;
            foreach (var zone in m_Zones)
                if (zone != null && (dirtiest == null || zone.total - zone.sorted > dirtiest.total - dirtiest.sorted))
                    dirtiest = zone;
            if (dirtiest == null)
                return;
            int left = dirtiest.total - dirtiest.sorted;
            if (left > 0 || dirtiest.graffitiRemaining > 0)
                MessageFeed.Show($"Still {left} {Items(left)} and {dirtiest.graffitiRemaining} graffiti left at {dirtiest.displayName}. Check its ecoponto and wash nearby graffiti (hold T / right trigger).",
                    MessageFeed.Kind.Hint, 0, 5f);
        }

        void CheckForNearbyGraffiti()
        {
            if (m_GraffitiHintShown || Time.time < m_NextGraffitiCheck)
                return;
            m_NextGraffitiCheck = Time.time + 0.5f;

            var camera = Camera.main;
            if (camera == null)
                return;

            const float distance = 6f;
            foreach (var graffiti in FindObjectsByType<GraffitiSurface>(FindObjectsInactive.Exclude))
            {
                if (graffiti.progress >= 1f
                    || (graffiti.transform.position - camera.transform.position).sqrMagnitude > distance * distance)
                    continue;

                MessageFeed.Show("Aim at graffiti within 5 m and hold T on keyboard or the right trigger on Quest. Water starts automatically.",
                    MessageFeed.Kind.Hint, 1, 7f);
                m_GraffitiHintShown = true;
                return;
            }
        }

        void OnStateChanged(GameState state)
        {
            if (state == GameState.Finale)
                MessageFeed.Show("Everyone is gathering in the plaza. Join them!", MessageFeed.Kind.Progress, 2, 5f);
            if (state == GameState.Summary)
                MessageFeed.Show("The change starts with you.", MessageFeed.Kind.Progress, 3, 6f);
            if (state != GameState.Playing)
                return;
            m_LastActivity = Time.time;
            MessageFeed.Show("The city is grey and quiet. Sort the trash to bring it back to life.",
                MessageFeed.Kind.Progress, 2, 5f);
        }

        void OnThresholdReached(CleanableZone zone, float threshold)
        {
            if (GameFlow.state != GameState.Playing)
                return;
            string name = zone.displayName;
            int left = zone.total - zone.sorted;
            if (Mathf.Approximately(threshold, 0.25f))
                MessageFeed.Show(GameSettings.residents > 0
                    ? $"{name} is getting its colour back. People are peeking out."
                    : $"{name} is getting its colour back.", MessageFeed.Kind.Progress, 1, 4f);
            else if (Mathf.Approximately(threshold, 0.75f))
                MessageFeed.Show($"Almost there: {left} {Items(left)} and {zone.graffitiRemaining} graffiti left at {name}.", MessageFeed.Kind.Progress, 1, 4f);
            else if (threshold >= 1f)
                MessageFeed.Show($"{name} is clean! {CleanLine(zone)}", MessageFeed.Kind.Progress, 2, 5f);
        }

        void OnSortAttempted(WasteItem item, RecyclingBin bin, bool correct)
        {
            m_LastActivity = Time.time;
            if (correct || !GameSettings.hints || GameFlow.state != GameState.Playing)
                return;
            if (!m_WrongShown.Add(item.category))
                return;
            MessageFeed.Show($"{item.displayName} goes in the {item.category.BinName().ToLowerInvariant()}. {Tip(item.category)}",
                MessageFeed.Kind.Hint, 1, 5f);
        }

        void OnResidentHelping(Resident resident)
        {
            if (m_HelpShown || GameFlow.state != GameState.Playing)
                return;
            m_HelpShown = true;
            MessageFeed.Show($"The neighbours at {resident.zone.displayName} came out to help!", MessageFeed.Kind.Progress, 1, 4f);
        }

        void OnCityCleaned()
        {
            MessageFeed.Show("The whole city is clean! Colour, light and life are back.", MessageFeed.Kind.Progress, 3, 6f);
        }

        static string Items(int count) => count == 1 ? "item" : "items";

        static string CleanLine(CleanableZone zone) => zone.regionName switch
        {
            "FountainCanal" => "The water is clear again.",
            "Market" => "The trash pile is gone.",
            "BusStopPlay" => "The kids can play again.",
            _ => "The shops look alive again.",
        };

        static string Tip(WasteCategory category) => category switch
        {
            WasteCategory.Packaging => "Plastic and metal packaging is recycled in the yellow bin.",
            WasteCategory.Paper => "Paper and cardboard go to the blue bin, clean and dry.",
            WasteCategory.Glass => "Glass bottles and jars can be recycled again and again.",
            WasteCategory.Organic => "Food leftovers and peels become compost.",
            _ => "Whatever can't be recycled goes in the grey bin.",
        };
    }
}
