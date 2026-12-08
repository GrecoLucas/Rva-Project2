using System;
using ArcaneRestoration.World;
using ArcaneRestoration.Magic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcaneRestoration
{
    public enum GameState { Menu, Tutorial, Playing, Finale, Summary }

    [DisallowMultipleComponent]
    public class GameFlow : MonoBehaviour
    {
        public static event Action<GameState> StateChanged;
        public static event Action GameStarted;

        public static GameFlow instance { get; private set; }
        public static GameState state { get; private set; } = GameState.Menu;

        static bool s_StartImmediately;

        [Tooltip("Start playing as soon as the scene loads, without a menu.")]
        [SerializeField] bool m_AutoStart = true;

        [SerializeField, HideInInspector] bool m_Started;
        [SerializeField, HideInInspector] GameState m_CurrentState = GameState.Playing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            StateChanged = null;
            GameStarted = null;
            instance = null;
            state = GameState.Menu;
            s_StartImmediately = false;
        }

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Debug.LogWarning($"{nameof(GameFlow)}: more than one in the scene, this one is ignored.", this);
                enabled = false;
                return;
            }
            instance = this;
            state = GameState.Menu;
        }

        void OnEnable()
        {
            if (instance == null)
                instance = this;
            if (instance == this && m_Started)
                state = m_CurrentState;
            CityCleanlinessManager.CityCleaned += OnCityCleaned;
        }

        void OnDisable() => CityCleanlinessManager.CityCleaned -= OnCityCleaned;

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        void Start()
        {
            if (m_AutoStart || s_StartImmediately)
            {
                s_StartImmediately = false;
                StartGame();
            }
            else
            {
                SetState(GameState.Menu);
            }
        }

        void Update()
        {
            if (state == GameState.Playing)
            {
                WaterJet.EnsureAvailable();
                Core.PlayerWaterSafety.EnsureAvailable();
            }
        }

        /// <summary>The Start button: plays the tutorial first when it is on in the settings, otherwise starts the game.</summary>
        public void StartRun()
        {
            if (m_Started || state == GameState.Tutorial)
                return;
            if (GameSettings.tutorial)
                SetState(GameState.Tutorial);
            else
                StartGame();
        }

        public void StartGame()
        {
            if (m_Started)
                return;
            m_Started = true;
            CityCleanlinessManager.ResetRun();
            WaterJet.EnsureAvailable();
            GameStarted?.Invoke();
            SetState(GameState.Playing);
        }

        [ContextMenu("Restart")]
        public void Restart()
        {
            s_StartImmediately = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void BackToMenu()
        {
            s_StartImmediately = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void SetState(GameState next)
        {
            state = next;
            m_CurrentState = next;
            StateChanged?.Invoke(next);
        }

        void OnCityCleaned()
        {
            if (state == GameState.Playing)
                SetState(GameState.Finale);
        }
    }
}
