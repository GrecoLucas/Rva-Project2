using TMPro;
using UnityEngine;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// The switch panel on the back of the taxi's front seat (Tutorial, Turn, Comfort vignette, Quit). The run starts
    /// from the <see cref="NewspaperMenu"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MenuRows))]
    public class StartMenu : MonoBehaviour
    {
        [Tooltip("The panel shown in the Menu state and hidden afterwards.")]
        [SerializeField] Transform m_Panel;

        Transform m_Console;
        System.Action m_UpdateSwitches;
        static readonly string[] k_TurnOptions = { "Smooth", "Snap" };

        MenuRows m_Rows;

        void Awake()
        {
            if (m_Panel != null) m_Panel.gameObject.SetActive(false);
            m_Rows = GetComponent<MenuRows>();
            m_Rows.AddToggle("Tutorial", () => GameSettings.tutorial, v => GameSettings.tutorial = v);
            m_Rows.AddChoice("Turn", k_TurnOptions, () => GameSettings.smoothTurn ? 0 : 1, i => GameSettings.smoothTurn = i == 0);
            m_Rows.AddToggle("Comfort vignette", () => GameSettings.vignette, v => GameSettings.vignette = v);
            m_Rows.AddButton("Leave", "Quit", OnQuit);
        }

        void OnEnable()
        {
            GameFlow.StateChanged += OnStateChanged;
            GameSettings.Changed += Refresh;
        }

        void OnDisable()
        {
            GameFlow.StateChanged -= OnStateChanged;
            GameSettings.Changed -= Refresh;
        }

        void Start() => SetVisible(GameFlow.state == GameState.Menu);

        void OnStateChanged(GameState state) => SetVisible(state == GameState.Menu);

        void SetVisible(bool visible)
        {
            if (m_Console != null)
                m_Console.gameObject.SetActive(visible);
            else if (m_Panel != null)
                m_Panel.gameObject.SetActive(visible);
        }

        void Refresh()
        {
            if (m_Console != null)
                m_UpdateSwitches?.Invoke();
            else
                m_Rows.Refresh();
        }

        static readonly Color k_Recess = new Color(.045f, .04f, .035f);
        static readonly Color k_Cap = new Color(.24f, .235f, .21f);
        static readonly Color k_Ink = new Color(.98f, .92f, .76f);
        static readonly Color k_Amber = new Color(1f, .61f, .08f);

        // Model in millimetres, with negative Z towards the passenger.
        public void MountOn(Transform parent, Vector3 localPosition, float width)
        {
            if (m_Panel != null) m_Panel.gameObject.SetActive(false);
            if (m_Console != null) Destroy(m_Console.gameObject);
            m_UpdateSwitches = null;
            m_Console = new GameObject("Taxi controls").transform;
            m_Console.SetParent(parent, false);
            m_Console.localPosition = localPosition;
            m_Console.localScale = Vector3.one * (width / 460f);

            Block(m_Console, "Trim", Vector3.zero, new Vector3(460, 316, 24), new Color(.48f, .41f, .29f));
            Block(m_Console, "Housing", new Vector3(0, 0, -14), new Vector3(450, 306, 12), new Color(.15f, .145f, .13f));
            var plate = WorldCanvas.Create("Engraving", m_Console, new Vector2(460, 316), 1, false);
            plate.localPosition = new Vector3(0, 0, -21);
            AddSwitch(plate, 98, "TUTORIAL", "OFF", "ON", () => GameSettings.tutorial, v => GameSettings.tutorial = v);
            AddSwitch(plate, 26, "TURN", "SNAP", "SMOOTH", () => GameSettings.smoothTurn, v => GameSettings.smoothTurn = v);
            AddSwitch(plate, -46, "COMFORT VIGNETTE", "OFF", "ON", () => GameSettings.vignette, v => GameSettings.vignette = v);

            Block(m_Console, "Quit socket", new Vector3(-130, -110, -24), new Vector3(134, 54, 10), k_Recess);
            var quit = WorldCanvas.Create("Quit", m_Console, new Vector2(124, 44), 1, true);
            quit.localPosition = new Vector3(-130, -110, -40);
            var area = new Rect(0, 0, 124, 44);
            var red = new Color(.55f, .12f, .07f);
            Block(quit, "Key", new Vector3(0, 0, 7), new Vector3(124, 44, 12), red);
            WorldCanvas.AddButton(quit, "Quit", area, red, OnQuit);
            WorldCanvas.AddText(quit, "<b>QUIT</b>", area, 22, k_Ink, TextAlignmentOptions.Center);
            Refresh();
            SetVisible(GameFlow.state == GameState.Menu);
        }

        void AddSwitch(Transform plate, float y, string title, string left, string right,
            System.Func<bool> read, System.Action<bool> write)
        {
            WorldCanvas.AddText(plate, "<b>" + title + "</b>", new Rect(28, 130-y, 164, 56),
                22, k_Ink, TextAlignmentOptions.MidlineLeft);
            Block(m_Console, title + " socket", new Vector3(97, y, -23), new Vector3(224, 64, 8), k_Recess);
            var rocker = WorldCanvas.Create(title, m_Console, new Vector2(212, 54), 1, true);
            rocker.localPosition = new Vector3(97, y, -43);
            Block(rocker, "Rocker", new Vector3(0, 0, 12), new Vector3(212, 54, 22), k_Cap);

            for (int i = 0; i < 2; i++)
            {
                bool side = i == 1;
                string label = side ? right : left;
                float x = i * 106;
                WorldCanvas.AddButton(rocker, label, new Rect(x, 0, 106, 54), k_Cap, () => write(side));
                WorldCanvas.AddText(rocker, "<b>" + label + "</b>", new Rect(x, 0, 106, 42),
                    20, k_Ink, TextAlignmentOptions.Center);
                var light = WorldCanvas.AddBox(rocker, "Indicator", new Rect(x + 33, 41, 40, 6), k_Recess);
                m_UpdateSwitches += () => light.color = read() == side ? k_Amber : k_Recess;
            }
            WorldCanvas.AddBox(rocker, "Seam", new Rect(105, 0, 2, 54), k_Recess);
            m_UpdateSwitches += () => rocker.localRotation = Quaternion.Euler(0, read() ? -6 : 6, 0);
        }

        static Material s_BlockMaterial;

        static void Block(Transform parent, string name, Vector3 position, Vector3 size, Color colour)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            block.transform.localScale = size;
            var collider = block.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            // A primitive's default material uses the built-in Standard shader, which URP draws pink on the Quest.
            if (s_BlockMaterial == null)
                s_BlockMaterial = new Material(Shader.Find("Arcane Restoration/City Lit"));
            var renderer = block.GetComponent<Renderer>();
            renderer.sharedMaterial = s_BlockMaterial;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", colour);
            renderer.SetPropertyBlock(properties);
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
