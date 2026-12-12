using System.Collections.Generic;
using ArcaneRestoration.World;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// The end screen (<see cref="GameState.Summary"/>): the next day's newspaper, on a stand in front of the player, with
    /// "The change starts with you", the run's numbers, one recycling fact, and Play again / Menu.
    /// </summary>
    [DisallowMultipleComponent]
    public class SummaryPanel : MonoBehaviour
    {
        [Tooltip("The old floating panel of the prefab. It stays hidden: the newspaper stand replaces it.")]
        [SerializeField] Transform m_Panel;
        [Tooltip("Distance from the player to the newspaper stand, in metres.")]
        [SerializeField] float m_StandDistance = 1.3f;

        static readonly Color k_Paper = new Color(.95f, .94f, .89f);
        static readonly Color k_Ink = new Color(.12f, .12f, .13f);
        const float k_PageHeight = 1.30f;

        readonly List<WasteCategory> m_Sorted = new List<WasteCategory>();
        Transform m_Stand;

        void Awake()
        {
            if (m_Panel != null)
                m_Panel.gameObject.SetActive(false);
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

        void OnStateChanged(GameState state)
        {
            if (state == GameState.Summary && m_Stand == null)
                ShowNewspaper();
            else if (state != GameState.Summary && m_Stand != null)
                Destroy(m_Stand.gameObject);
        }

        void OnSortAttempted(WasteItem item, RecyclingBin bin, bool correct)
        {
            if (correct && GameFlow.state == GameState.Playing && !m_Sorted.Contains(item.category))
                m_Sorted.Add(item.category);
        }

        void ShowNewspaper()
        {
            var head = Camera.main;
            if (head == null)
                return;
            m_Stand = Props.Spawn("NewspaperStand", null);
            if (m_Stand == null)
                m_Stand = new GameObject("Newspaper").transform;
            Place(head.transform);
            Print();
            Feedback.Sparkle(m_Stand.position + Vector3.up * k_PageHeight, Color.white);
        }

        // In front of the player, or to a side when something (the fountain, the plinth) is in the way.
        void Place(Transform head)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            forward = forward.sqrMagnitude < 1e-4f ? Vector3.forward : forward.normalized;
            Vector3 feet = NavMesh.SamplePosition(head.position + Vector3.down * 1.5f, out var ground, 2f, NavMesh.AllAreas)
                ? new Vector3(head.position.x, ground.position.y, head.position.z)
                : head.position + Vector3.down * 1.6f;

            Vector3 direction = forward;
            Vector3 position = feet + forward * m_StandDistance;
            foreach (float angle in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 180f })
            {
                Vector3 candidate = Quaternion.Euler(0f, angle, 0f) * forward;
                Vector3 spot = feet + candidate * m_StandDistance;
                if (!NavMesh.SamplePosition(spot, out var hit, .5f, NavMesh.AllAreas)
                    || Vector2.Distance(new Vector2(hit.position.x, hit.position.z), new Vector2(spot.x, spot.z)) > .1f)
                    continue;
                direction = candidate;
                position = hit.position;
                break;
            }
            m_Stand.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
        }

        void Print()
        {
            var page = WorldCanvas.Create("Front page", m_Stand, new Vector2(900f, 1150f), .0008f, true);
            page.localPosition = new Vector3(0f, k_PageHeight, -.003f);

            WorldCanvas.AddText(page, "<b>THE CITY GAZETTE</b>", new Rect(40f, 24f, 820f, 80f), 66f, k_Ink, TextAlignmentOptions.Center);
            WorldCanvas.AddBox(page, "Rule", new Rect(40f, 110f, 820f, 4f), k_Ink);
            WorldCanvas.AddText(page, "<b>The change starts with you</b>", new Rect(40f, 126f, 820f, 150f), 78f, k_Ink, TextAlignmentOptions.Center);
            WorldCanvas.AddText(page, "The city is clean! Every item you sorted brought colour and people back.",
                new Rect(40f, 286f, 820f, 100f), 38f, k_Ink, TextAlignmentOptions.Center);
            WorldCanvas.AddBox(page, "Rule", new Rect(40f, 400f, 820f, 2f), k_Ink);

            int seconds = Mathf.FloorToInt(CityCleanlinessManager.runDuration);
            WorldCanvas.AddText(page,
                $"Time<pos=70%>{seconds / 60}:{seconds % 60:00}\n" +
                $"Sorted by you<pos=70%>{CityCleanlinessManager.correctSorts}\n" +
                $"Sorted by the neighbours<pos=70%>{CityCleanlinessManager.residentSorts}\n" +
                $"Accuracy<pos=70%>{Mathf.RoundToInt(CityCleanlinessManager.accuracy * 100f)}%\n" +
                $"Graffiti washed<pos=70%>{CityCleanlinessManager.graffitiWashed}",
                new Rect(80f, 420f, 740f, 290f), 42f, k_Ink);
            WorldCanvas.AddBox(page, "Rule", new Rect(40f, 728f, 820f, 2f), k_Ink);

            var category = m_Sorted.Count > 0
                ? m_Sorted[Random.Range(0, m_Sorted.Count)]
                : (WasteCategory)Random.Range(0, 5);
            WorldCanvas.AddText(page, $"<b>Did you know?</b> {Fact(category)}", new Rect(60f, 748f, 780f, 170f), 38f, k_Ink);

            AddButton(page, "Play again", new Rect(60f, 970f, 375f, 130f), OnPlayAgain);
            AddButton(page, "Menu", new Rect(465f, 970f, 375f, 130f), OnMenu);
        }

        static void AddButton(Transform page, string text, Rect area, UnityAction onClick)
        {
            WorldCanvas.AddBox(page, "Border", area, k_Ink);
            var inside = new Rect(area.x + 4f, area.y + 4f, area.width - 8f, area.height - 8f);
            var button = WorldCanvas.AddButton(page, text, inside, k_Paper, onClick);
            WorldCanvas.AddText(button.transform, $"<b>{text}</b>", new Rect(0f, 0f, inside.width, inside.height),
                48f, k_Ink, TextAlignmentOptions.Center);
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
