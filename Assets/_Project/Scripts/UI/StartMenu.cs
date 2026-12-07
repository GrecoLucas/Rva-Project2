using UnityEngine;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// The start menu over the grey plaza: Start, Tutorial, Trash amount, Residents, Turn, Vignette and Quit.
    /// Visible only in the <see cref="GameState.Menu"/> state. The rows are built by <see cref="MenuRows"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MenuRows))]
    public class StartMenu : MonoBehaviour
    {
        [Tooltip("The panel shown in the Menu state and hidden afterwards.")]
        [SerializeField] Transform m_Panel;

        static readonly string[] k_TrashOptions =
        {
            $"Few ({GameSettings.TrashCountFor(GameSettings.TrashAmount.Few)})",
            $"Normal ({GameSettings.TrashCountFor(GameSettings.TrashAmount.Normal)})",
            $"Lots ({GameSettings.TrashCountFor(GameSettings.TrashAmount.Lots)})",
        };
        static readonly int[] k_ResidentCounts = { 0, 10, 20 };
        static readonly string[] k_ResidentOptions = { "None", "10", "20" };
        static readonly string[] k_TurnOptions = { "Smooth", "Snap" };

        MenuRows m_Rows;

        void Awake()
        {
            m_Rows = GetComponent<MenuRows>();
            m_Rows.AddButton("Clean the city", "Start", OnStart);
            m_Rows.AddToggle("Tutorial", () => GameSettings.tutorial, v => GameSettings.tutorial = v);
            m_Rows.AddChoice("Trash amount", k_TrashOptions,
                () => (int)GameSettings.trashAmount, i => GameSettings.trashAmount = (GameSettings.TrashAmount)i);
            m_Rows.AddChoice("Residents", k_ResidentOptions, ResidentIndex, i => GameSettings.residents = k_ResidentCounts[i]);
            m_Rows.AddChoice("Turn", k_TurnOptions, () => GameSettings.smoothTurn ? 0 : 1, i => GameSettings.smoothTurn = i == 0);
            m_Rows.AddToggle("Comfort vignette", () => GameSettings.vignette, v => GameSettings.vignette = v);
            m_Rows.AddButton("Leave", "Quit", OnQuit);
        }

        void OnEnable()
        {
            GameFlow.StateChanged += OnStateChanged;
            GameSettings.Changed += m_Rows.Refresh;
        }

        void OnDisable()
        {
            GameFlow.StateChanged -= OnStateChanged;
            GameSettings.Changed -= m_Rows.Refresh;
        }

        void Start() => SetVisible(GameFlow.state == GameState.Menu);

        void OnStateChanged(GameState state) => SetVisible(state == GameState.Menu);

        void SetVisible(bool visible)
        {
            if (m_Panel != null)
                m_Panel.gameObject.SetActive(visible);
        }

        static int ResidentIndex()
        {
            int residents = GameSettings.residents;
            int best = 0;
            for (int i = 1; i < k_ResidentCounts.Length; i++)
                if (Mathf.Abs(k_ResidentCounts[i] - residents) < Mathf.Abs(k_ResidentCounts[best] - residents))
                    best = i;
            return best;
        }

        void OnStart()
        {
            if (GameFlow.instance != null)
                GameFlow.instance.StartGame();
            else
                Debug.LogWarning($"{nameof(StartMenu)}: no {nameof(GameFlow)} in the scene.", this);
        }

        static void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
