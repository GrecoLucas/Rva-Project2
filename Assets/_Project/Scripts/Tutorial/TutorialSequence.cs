using System;
using System.Collections;
using ArcaneRestoration.Magic;
using ArcaneRestoration.People;
using ArcaneRestoration.UI;
using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace ArcaneRestoration.Tutorial
{
    /// <summary>
    /// The tutorial in the plaza, before the game starts (<see cref="GameState.Tutorial"/>): walk, turn, lift the can,
    /// push and pull it, sort it in the yellow bin, and a child cheers. The can and the bin are children of this object,
    /// outside every zone, so they don't count for any zone. <see cref="TutorialPanel"/> shows the steps and can skip.
    /// </summary>
    [DisallowMultipleComponent]
    public class TutorialSequence : MonoBehaviour
    {
        public const int k_StepCount = 6;

        /// <summary>A step starts or its text changes: step index (from 0) and text.</summary>
        public static event Action<int, string> StepShown;
        /// <summary>The tutorial ended (finished or skipped); the game starts right after.</summary>
        public static event Action Finished;

        public static TutorialSequence instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            StepShown = null;
            Finished = null;
            instance = null;
        }

        static readonly int CheerId = Animator.StringToHash("Cheer");

        [Tooltip("How far the player has to walk in the first step, in metres.")]
        [SerializeField] float m_WalkDistance = 2f;
        [Tooltip("How far the player has to turn in the second step, in degrees.")]
        [SerializeField] float m_TurnAngle = 45f;
        [Tooltip("How much the can has to move away or closer while held, in metres.")]
        [SerializeField] float m_PushPullDistance = 0.6f;
        [Tooltip("Height of the child who cheers at the end, in metres.")]
        [SerializeField] float m_ChildHeight = 1.05f;
        [Tooltip("Seconds the child cheers before the game starts.")]
        [SerializeField] float m_ChildSeconds = 4f;

        WasteItem m_Can;
        RecyclingBin m_Bin;
        Transform m_Camera;
        Transform m_Tip;
        Coroutine m_Routine;
        bool m_Sorted;
        bool m_Done;
        int m_Step = -1;
        int m_DropCheck;

        /// <summary>The current step (from 0), or -1 before it starts.</summary>
        public int step => m_Step;

        void Awake()
        {
            instance = this;
            m_Can = GetComponentInChildren<WasteItem>(true);
            m_Bin = GetComponentInChildren<RecyclingBin>(true);
        }

        void OnEnable()
        {
            GameFlow.StateChanged += OnStateChanged;
            CityCleanlinessManager.SortAttempted += OnSortAttempted;
            WasteItem.AnyReleased += OnReleased;
        }

        void OnDisable()
        {
            GameFlow.StateChanged -= OnStateChanged;
            CityCleanlinessManager.SortAttempted -= OnSortAttempted;
            WasteItem.AnyReleased -= OnReleased;
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        void Start()
        {
            if (GameFlow.state == GameState.Tutorial)
                Begin();
            else if (GameFlow.state != GameState.Menu)
                HideProps(false);
        }

        void OnStateChanged(GameState state)
        {
            if (state == GameState.Tutorial)
                Begin();
            else if (state != GameState.Menu && !m_Done)
            {
                // Started without the tutorial: the props go away.
                m_Done = true;
                StopRoutine();
                HideProps(false);
            }
        }

        void Begin()
        {
            if (m_Routine == null && !m_Done)
                m_Routine = StartCoroutine(Run());
        }

        /// <summary>Ends the tutorial at once and starts the game (the panel's Skip button).</summary>
        public void Skip()
        {
            if (GameFlow.state == GameState.Tutorial)
                Finish();
        }

        IEnumerator Run()
        {
            yield return null;

            Show(0, "Walk forward with the left thumbstick.\n<size=80%>Simulator: W A S D</size>");
            Vector3 start = FlatCamera();
            yield return new WaitUntil(() => Vector3.Distance(FlatCamera(), start) >= m_WalkDistance);

            Show(1, "Now turn around with the right thumbstick.\n<size=80%>Simulator: hold the right mouse button and move the mouse</size>");
            float startYaw = CameraYaw();
            yield return new WaitUntil(() => Mathf.Abs(Mathf.DeltaAngle(startYaw, CameraYaw())) >= m_TurnAngle);

            while (!m_Sorted && m_Can != null)
            {
                Show(2, "Point the wand at the drink can and hold the trigger to lift it.\n<size=80%>Simulator: hold T</size>");
                yield return new WaitUntil(() => m_Sorted || m_Can == null || m_Can.isHeld);
                if (m_Sorted || m_Can == null)
                    break;

                Show(3, "Keep holding. Push it away and pull it back with the right thumbstick, up and down.\n<size=80%>Simulator: I / K</size>");
                float min = TipDistance(), max = min;
                while (!m_Sorted && m_Can.isHeld && max - min < m_PushPullDistance)
                {
                    float d = TipDistance();
                    min = Mathf.Min(min, d);
                    max = Mathf.Max(max, d);
                    yield return null;
                }
                if (m_Sorted || m_Can.isHeld)
                    break;
            }

            if (!m_Sorted)
            {
                Show(4, "Drink cans are packaging. Bring it to the opening of the yellow bin.");
                yield return new WaitUntil(() => m_Sorted || m_Can == null);
            }

            Show(5, "People are watching you. Clean up the city!");
            MessageFeed.Show("People are watching you. Clean up the city!", MessageFeed.Kind.Progress, 2, 4f);
            yield return ChildCheers();
            Finish();
        }

        void Show(int index, string text)
        {
            m_Step = index;
            StepShown?.Invoke(index, text);
        }

        void OnSortAttempted(WasteItem item, RecyclingBin bin, bool correct)
        {
            if (item != m_Can || m_Done)
                return;
            if (correct)
                m_Sorted = true;
            else if (m_Step >= 2)
                Show(Mathf.Max(m_Step, 4), $"That one is the {bin.accepts.BinName().ToLowerInvariant()}. Your tablet says where it goes: the yellow bin.");
        }

        void OnReleased(WasteItem item)
        {
            if (item == m_Can && m_Step == 4 && !m_Sorted && !m_Done)
                StartCoroutine(CheckDropped(++m_DropCheck));
        }

        // Letting go right at the bin opening still sorts it, so wait a moment before saying it was dropped.
        IEnumerator CheckDropped(int check)
        {
            yield return new WaitForSeconds(0.8f);
            if (check == m_DropCheck && m_Step == 4 && !m_Sorted && m_Can != null && !m_Can.isHeld && !m_Can.isConsumed)
                Show(4, "Oops, it fell. Lift it again and bring it to the opening of the yellow bin.");
        }

        IEnumerator ChildCheers()
        {
            var manager = FindAnyObjectByType<ResidentManager>();
            if (manager == null || m_Bin == null || !FindCamera())
            {
                yield return new WaitForSeconds(m_ChildSeconds * 0.5f);
                yield break;
            }

            Vector3 binPos = m_Bin.transform.position;
            Vector3 toPlayer = Vector3.ProjectOnPlane(m_Camera.position - binPos, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, toPlayer);
            Vector3 pos = binPos + side * 1.3f + toPlayer * 0.6f;
            if (NavMesh.SamplePosition(pos, out var hit, 1.5f, NavMesh.AllAreas))
                pos = hit.position;

            var root = new GameObject("Tutorial Child");
            root.transform.SetParent(transform, true);
            root.transform.position = pos;
            if (manager.CreateChildVisual(root.transform, Random.Range(0, 14), m_ChildHeight, out var animator) == null)
            {
                Destroy(root);
                yield return new WaitForSeconds(m_ChildSeconds * 0.5f);
                yield break;
            }
            Feedback.Sparkle(pos + Vector3.up * 0.6f, Color.white);

            float end = Time.time + m_ChildSeconds;
            float nextCheer = 0f;
            while (Time.time < end && root != null)
            {
                Vector3 look = Vector3.ProjectOnPlane(m_Camera.position - root.transform.position, Vector3.up);
                if (look.sqrMagnitude > 1e-4f)
                    root.transform.rotation = Quaternion.RotateTowards(root.transform.rotation,
                        Quaternion.LookRotation(look), 360f * Time.deltaTime);
                if (Time.time >= nextCheer && animator != null)
                {
                    animator.SetTrigger(CheerId);
                    nextCheer = Time.time + 1.4f;
                }
                yield return null;
            }
        }

        void Finish()
        {
            if (m_Done)
                return;
            m_Done = true;
            StopRoutine();
            HideProps(true);
            Finished?.Invoke();
            if (GameFlow.instance != null)
                GameFlow.instance.StartGame();
        }

        void StopRoutine()
        {
            if (m_Routine != null)
                StopCoroutine(m_Routine);
            m_Routine = null;
        }

        void HideProps(bool sparkle)
        {
            foreach (Transform child in transform)
            {
                if (!child.gameObject.activeSelf)
                    continue;
                if (sparkle)
                    Feedback.Sparkle(child.position + Vector3.up * 0.8f, Color.white);
                child.gameObject.SetActive(false);
            }
        }

        bool FindCamera()
        {
            if (m_Camera == null && Camera.main != null)
                m_Camera = Camera.main.transform;
            return m_Camera != null;
        }

        Vector3 FlatCamera()
        {
            if (!FindCamera())
                return Vector3.zero;
            var p = m_Camera.position;
            p.y = 0f;
            return p;
        }

        float CameraYaw()
        {
            if (!FindCamera())
                return 0f;
            var f = m_Camera.forward;
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        float TipDistance()
        {
            if (m_Tip == null)
            {
                var wand = FindAnyObjectByType<Wand>();
                if (wand != null)
                    m_Tip = wand.tip;
            }
            Transform from = m_Tip != null ? m_Tip : (FindCamera() ? m_Camera : null);
            return from != null && m_Can != null ? Vector3.Distance(from.position, m_Can.transform.position) : 0f;
        }
    }
}
