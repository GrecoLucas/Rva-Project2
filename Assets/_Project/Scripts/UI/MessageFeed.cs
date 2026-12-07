using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// Short messages in a panel that lazily follows the player's view (XRI LazyFollow on the same GameObject).
    /// Messages wait in a priority queue, are shown one at a time with a fade and a cooldown,
    /// and duplicates are ignored. Call <see cref="Show"/> from anywhere.
    /// </summary>
    [DisallowMultipleComponent]
    public class MessageFeed : MonoBehaviour
    {
        public enum Kind { Info, Progress, Hint }

        struct Message
        {
            public string text;
            public Kind kind;
            public int priority;
            public float duration;
            public int order;
        }

        enum Phase { Idle, FadingIn, Holding, FadingOut }

        [Header("Look")]
        [SerializeField] TMP_FontAsset m_Font;
        [Tooltip("Panel size in canvas units (1 unit = 1 mm).")]
        [SerializeField] Vector2 m_Size = new Vector2(820f, 150f);
        [SerializeField] float m_FontSize = 34f;
        [SerializeField] Color m_Background = new Color(0.06f, 0.07f, 0.09f, 0.82f);
        [SerializeField] Color m_InfoColour = new Color(0.55f, 0.78f, 1f);
        [SerializeField] Color m_ProgressColour = new Color(0.45f, 0.9f, 0.45f);
        [SerializeField] Color m_HintColour = new Color(1f, 0.8f, 0.25f);

        [Header("Timing")]
        [SerializeField, Range(0.05f, 1f)] float m_FadeTime = 0.3f;
        [SerializeField, Range(0f, 3f)] float m_Cooldown = 0.6f;
        [SerializeField, Range(1, 10)] int m_MaxQueued = 4;

        [Header("Sound")]
        [SerializeField, Range(0f, 1f)] float m_Volume = 0.6f;

        static MessageFeed s_Instance;

        readonly List<Message> m_Queue = new List<Message>();
        CanvasGroup m_Group;
        TMP_Text m_Text;
        Image m_Accent;
        Message m_Current;
        Phase m_Phase = Phase.Idle;
        float m_PhaseTime;
        float m_CooldownUntil;
        int m_Order;

        /// <summary>The message on screen, or null.</summary>
        public static string current => s_Instance != null && s_Instance.m_Phase != Phase.Idle ? s_Instance.m_Current.text : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;

        /// <summary>
        /// Queues a message. Higher <paramref name="priority"/> goes first and cuts a lower one short;
        /// <paramref name="duration"/> is how long it stays fully visible (3–5 s reads well).
        /// </summary>
        public static void Show(string text, Kind kind = Kind.Info, int priority = 0, float duration = 4f)
        {
            if (s_Instance == null || string.IsNullOrEmpty(text))
                return;
            s_Instance.Enqueue(text, kind, priority, duration);
        }

        void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Debug.LogWarning($"{nameof(MessageFeed)}: more than one in the scene, this one is ignored.", this);
                enabled = false;
                return;
            }
            s_Instance = this;
            BuildPanel();
            m_Group.alpha = 0f;
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        void Enqueue(string text, Kind kind, int priority, float duration)
        {
            if (m_Phase != Phase.Idle && m_Current.text == text)
                return;
            foreach (var queued in m_Queue)
                if (queued.text == text)
                    return;

            m_Queue.Add(new Message { text = text, kind = kind, priority = priority, duration = Mathf.Max(1f, duration), order = m_Order++ });
            if (m_Queue.Count > m_MaxQueued)
                m_Queue.RemoveAt(LowestIndex());

            // A more important message cuts the current one short.
            if (m_Phase == Phase.Holding && priority > m_Current.priority)
                m_PhaseTime = Mathf.Max(m_PhaseTime, m_Current.duration - 0.5f);
        }

        void Update()
        {
            m_PhaseTime += Time.deltaTime;
            switch (m_Phase)
            {
                case Phase.Idle:
                    if (m_Queue.Count > 0 && Time.time >= m_CooldownUntil)
                        Begin();
                    break;
                case Phase.FadingIn:
                    m_Group.alpha = Mathf.Clamp01(m_PhaseTime / m_FadeTime);
                    if (m_PhaseTime >= m_FadeTime)
                        SetPhase(Phase.Holding);
                    break;
                case Phase.Holding:
                    if (m_PhaseTime >= m_Current.duration)
                        SetPhase(Phase.FadingOut);
                    break;
                case Phase.FadingOut:
                    m_Group.alpha = 1f - Mathf.Clamp01(m_PhaseTime / m_FadeTime);
                    if (m_PhaseTime >= m_FadeTime)
                    {
                        m_Group.alpha = 0f;
                        m_CooldownUntil = Time.time + m_Cooldown;
                        SetPhase(Phase.Idle);
                    }
                    break;
            }
        }

        void Begin()
        {
            int best = 0;
            for (int i = 1; i < m_Queue.Count; i++)
                if (m_Queue[i].priority > m_Queue[best].priority ||
                    (m_Queue[i].priority == m_Queue[best].priority && m_Queue[i].order < m_Queue[best].order))
                    best = i;
            m_Current = m_Queue[best];
            m_Queue.RemoveAt(best);

            m_Text.text = m_Current.text;
            m_Accent.color = ColourOf(m_Current.kind);
            Feedback.Play(m_Current.kind == Kind.Progress ? Feedback.Sound.MessageProgress : Feedback.Sound.MessageInfo,
                transform.position, m_Volume);
            SetPhase(Phase.FadingIn);
        }

        void SetPhase(Phase phase)
        {
            m_Phase = phase;
            m_PhaseTime = 0f;
        }

        int LowestIndex()
        {
            int lowest = 0;
            for (int i = 1; i < m_Queue.Count; i++)
                if (m_Queue[i].priority < m_Queue[lowest].priority ||
                    (m_Queue[i].priority == m_Queue[lowest].priority && m_Queue[i].order > m_Queue[lowest].order))
                    lowest = i;
            return lowest;
        }

        Color ColourOf(Kind kind) => kind switch
        {
            Kind.Progress => m_ProgressColour,
            Kind.Hint => m_HintColour,
            _ => m_InfoColour,
        };

        void BuildPanel()
        {
            // World-space canvas, 1 canvas unit = 1 mm.
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            canvasGo.layer = LayerMask.NameToLayer("UI");
            var canvasRect = (RectTransform)canvasGo.transform;
            canvasRect.SetParent(transform, false);
            canvasRect.sizeDelta = m_Size;
            canvasRect.localScale = Vector3.one * 0.001f;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
            m_Group = canvasGo.GetComponent<CanvasGroup>();
            m_Group.interactable = false;
            m_Group.blocksRaycasts = false;

            var background = CreateChild<Image>("Background", canvasRect);
            Stretch(background.rectTransform, Vector2.zero, Vector2.zero);
            background.color = m_Background;
            background.raycastTarget = false;

            m_Accent = CreateChild<Image>("Accent", canvasRect);
            var accentRect = m_Accent.rectTransform;
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(0f, 1f);
            accentRect.pivot = new Vector2(0f, 0.5f);
            accentRect.sizeDelta = new Vector2(14f, 0f);
            accentRect.anchoredPosition = Vector2.zero;
            m_Accent.raycastTarget = false;

            var text = CreateChild<TextMeshProUGUI>("Text", canvasRect);
            Stretch(text.rectTransform, new Vector2(40f, 14f), new Vector2(-28f, -14f));
            if (m_Font != null)
                text.font = m_Font;
            text.fontSize = m_FontSize;
            text.enableAutoSizing = true;
            text.fontSizeMin = m_FontSize * 0.6f;
            text.fontSizeMax = m_FontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.color = Color.white;
            text.raycastTarget = false;
            m_Text = text;
        }

        static T CreateChild<T>(string name, Transform parent) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
