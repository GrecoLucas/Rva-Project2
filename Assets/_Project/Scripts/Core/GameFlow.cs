using System;
using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcaneRestoration
{
    public enum GameState { Menu, Tutorial, Playing, Finale, Summary }

    /// <summary>
    /// Runs the game from the start menu to the end: Menu → Tutorial → Playing → Finale → Summary.
    /// Restarting reloads the scene and goes straight back into the game.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameFlow : MonoBehaviour
    {
        /// <summary>Raised whenever the state changes.</summary>
        public static event Action<GameState> StateChanged;
        /// <summary>Raised once per run, right before play starts. Spawners create the trash here.</summary>
        public static event Action GameStarted;

        public static GameFlow instance { get; private set; }
        public static GameState state { get; private set; } = GameState.Menu;

        static bool s_StartImmediately;

        [Tooltip("Start playing as soon as the scene loads, without a menu.")]
        [SerializeField] bool m_AutoStart = true;

        bool m_Started;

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

        void OnEnable() => CityCleanlinessManager.CityCleaned += OnCityCleaned;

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

        /// <summary>Resets the counters, spawns the trash and starts playing. Only works once per scene load.</summary>
        public void StartGame()
        {
            if (m_Started)
                return;
            m_Started = true;
            CityCleanlinessManager.ResetRun();
            GameStarted?.Invoke();
            SetState(GameState.Playing);
        }

        /// <summary>Reloads the plaza and starts a new run straight away.</summary>
        [ContextMenu("Restart")]
        public void Restart()
        {
            s_StartImmediately = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Reloads the plaza and shows the start menu.</summary>
        public void BackToMenu()
        {
            s_StartImmediately = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Moves to another state (used by the tutorial, finale and summary).</summary>
        public void SetState(GameState next)
        {
            state = next;
            StateChanged?.Invoke(next);
        }

        void OnCityCleaned()
        {
            if (state == GameState.Playing)
                SetState(GameState.Finale);
        }
    }
}
