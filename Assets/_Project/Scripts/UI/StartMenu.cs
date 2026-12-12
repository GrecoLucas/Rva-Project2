using UnityEngine;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// The settings screen on the back of the taxi's front seat (Tutorial, Turn, Comfort vignette, Quit). The run starts
    /// from the <see cref="NewspaperMenu"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MenuRows))]
    public class StartMenu : MonoBehaviour
    {
        [Tooltip("The panel shown in the Menu state and hidden afterwards.")]
        [SerializeField] Transform m_Panel;

        const float k_PanelHeight = 430f;
        static readonly string[] k_TurnOptions = { "Smooth", "Snap" };

        MenuRows m_Rows;

        void Awake()
        {
            m_Rows = GetComponent<MenuRows>();
            m_Rows.AddToggle("Tutorial", () => GameSettings.tutorial, v => GameSettings.tutorial = v);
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

        /// <summary>Puts the panel on an object of the world, such as the back of a seat, with the given width in metres.</summary>
        public void MountOn(Transform parent, Vector3 localPosition, float width)
        {
            if (m_Panel == null)
                return;
            WorldCanvas.DisableDragging(m_Panel);
            var rect = (RectTransform)m_Panel;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, k_PanelHeight);
            rect.SetParent(parent, false);
            rect.localPosition = localPosition;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one * (width / rect.sizeDelta.x);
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
