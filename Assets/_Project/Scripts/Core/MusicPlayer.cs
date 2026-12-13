using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcaneRestoration
{
    /// <summary>
    /// The music of the game. The background music loops from the taxi on, also through Restart and Menu. The finale music
    /// fades in over it when the city is clean, and the background comes back when it ends or when the scene is reloaded.
    /// The songs are in Resources/Music and are not in the repository: without them there is no music.
    /// </summary>
    [DisallowMultipleComponent]
    public class MusicPlayer : MonoBehaviour
    {
        const float k_BackgroundVolume = .22f;
        const float k_FadeInSeconds = 3f;
        const float k_ToFinaleSeconds = 5f;
        const float k_FromFinaleSeconds = 4f;

        static MusicPlayer s_Instance;

        AudioSource m_Background;
        AudioSource m_Finale;
        float m_FinaleVolume;
        float m_BackgroundLevel;
        float m_FinaleLevel;
        bool m_InFinale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<GameFlow>() != null)
                Get();
        }

        static MusicPlayer Get()
        {
            if (s_Instance == null)
            {
                s_Instance = new GameObject("Music").AddComponent<MusicPlayer>();
                DontDestroyOnLoad(s_Instance.gameObject);
            }
            return s_Instance;
        }

        /// <summary>
        /// Starts the finale music from its beginning and fades the background out under it.
        /// Returns its source, or null when the song is missing (the background then keeps playing).
        /// </summary>
        public static AudioSource PlayFinale(float volume)
        {
            var music = Get();
            if (music.m_Finale.clip == null)
                return null;
            music.m_FinaleVolume = volume;
            music.m_FinaleLevel = 0f;
            music.m_InFinale = true;
            music.m_Finale.Stop();
            music.m_Finale.Play();
            return music.m_Finale;
        }

        void Awake()
        {
            m_Background = AddSource("Music/BackgroundMusic", true);
            m_Finale = AddSource("Music/FinaleMusic", false);
            if (m_Background.clip != null)
                m_Background.Play();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => m_InFinale = false;

        AudioSource AddSource(string song, bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = Resources.Load<AudioClip>(song);
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.volume = 0f;
            return source;
        }

        void Update()
        {
            if (m_InFinale && !m_Finale.isPlaying)
                m_InFinale = false;

            float step = Time.unscaledDeltaTime;
            float background = m_InFinale ? k_ToFinaleSeconds : m_FinaleLevel > 0f ? k_FromFinaleSeconds : k_FadeInSeconds;
            m_BackgroundLevel = Mathf.MoveTowards(m_BackgroundLevel, m_InFinale ? 0f : 1f, step / background);
            m_FinaleLevel = Mathf.MoveTowards(m_FinaleLevel, m_InFinale ? 1f : 0f,
                step / (m_InFinale ? k_ToFinaleSeconds : k_FromFinaleSeconds));

            // Square roots keep the loudness even while one song replaces the other.
            m_Background.volume = k_BackgroundVolume * Mathf.Sqrt(m_BackgroundLevel);
            m_Finale.volume = m_FinaleVolume * Mathf.Sqrt(m_FinaleLevel);

            // Out of hearing, the background waits where it is.
            if (m_BackgroundLevel <= 0f && m_Background.isPlaying)
                m_Background.Pause();
            else if (m_BackgroundLevel > 0f && !m_Background.isPlaying && m_Background.clip != null)
            {
                m_Background.UnPause();
                if (!m_Background.isPlaying)
                    m_Background.Play();
            }
            if (!m_InFinale && m_FinaleLevel <= 0f && m_Finale.isPlaying)
                m_Finale.Stop();
        }
    }
}
