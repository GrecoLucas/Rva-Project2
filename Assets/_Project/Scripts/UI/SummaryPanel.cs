using System.Collections.Generic;
using ArcaneRestoration.World;
using TMPro;
using UnityEngine;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// The end screen (<see cref="GameState.Summary"/>), floating in front of the player: "The change starts with you",
    /// the run's numbers, one recycling fact, and Play again / Menu.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MenuRows))]
    public class SummaryPanel : FloatingPanel
    {
        TMP_Text m_Stats;
        TMP_Text m_Fact;
        readonly List<WasteCategory> m_Sorted = new List<WasteCategory>();

        void Awake()
        {
            var rows = GetComponent<MenuRows>();
            rows.AddText("The city is clean! Every item you sorted brought colour and people back.", 110f);
            m_Stats = rows.AddText("", 230f);
            m_Fact = rows.AddText("", 120f);
            rows.AddButton("Clean it again", "Play again", OnPlayAgain);
            rows.AddButton("Back to the start", "Menu", OnMenu);
        }

        void OnEnable()
        {
            GameFlow.StateChanged += OnStateChanged;
            CityCleanlinessManager.SortAttempted += OnSortAttempted;
        }

        void OnDisable()
        {
            GameFlow.StateChanged -= OnStateChanged;
            CityCleanlinessManager.SortAttempted -= OnSortAttempted;
        }

        void Start() => SetVisible(GameFlow.state == GameState.Summary);

        void OnStateChanged(GameState state)
        {
            if (state == GameState.Summary)
                Fill();
            SetVisible(state == GameState.Summary);
        }

        void OnSortAttempted(WasteItem item, RecyclingBin bin, bool correct)
        {
            if (correct && GameFlow.state == GameState.Playing && !m_Sorted.Contains(item.category))
                m_Sorted.Add(item.category);
        }

        void Fill()
        {
            float seconds = CityCleanlinessManager.runDuration;
            int minutes = Mathf.FloorToInt(seconds / 60f);
            int rest = Mathf.FloorToInt(seconds % 60f);
            if (m_Stats != null)
                m_Stats.text =
                    $"Time<pos=62%>{minutes}:{rest:00}\n" +
                    $"Sorted by you<pos=62%>{CityCleanlinessManager.correctSorts}\n" +
                    $"Sorted by the neighbours<pos=62%>{CityCleanlinessManager.residentSorts}\n" +
                    $"Accuracy<pos=62%>{Mathf.RoundToInt(CityCleanlinessManager.accuracy * 100f)}%\n" +
                    $"Graffiti washed<pos=62%>{CityCleanlinessManager.graffitiWashed}";
            var category = m_Sorted.Count > 0
                ? m_Sorted[Random.Range(0, m_Sorted.Count)]
                : (WasteCategory)Random.Range(0, 5);
            if (m_Fact != null)
                m_Fact.text = $"<b>Did you know?</b> {Fact(category)}";
        }

        static string Fact(WasteCategory category) => category switch
        {
            WasteCategory.Packaging => "Metal cans can be recycled again and again without losing quality.",
            WasteCategory.Paper => "Paper fibres can be recycled several times before they get too short to use.",
            WasteCategory.Glass => "Glass can be recycled endlessly: an old bottle can become a new one.",
            WasteCategory.Organic => "Food scraps and peels can become compost that feeds new plants.",
            _ => "The less that ends up in the grey bin, the less goes to landfill.",
        };

        static void OnPlayAgain()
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
