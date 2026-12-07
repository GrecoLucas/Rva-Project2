using System;
using System.Collections;
using System.Collections.Generic;
using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace ArcaneRestoration.People
{
    /// <summary>What a resident is doing. The order matters: a resident only moves forward through it.</summary>
    public enum ResidentState { Hidden, Watching, Waving, Helping, Celebrating, Gathering }

    /// <summary>
    /// One person living around the plaza. Its <see cref="ResidentState"/> follows its zone's progress:
    /// hidden at first, watching the player at 25%, waving at 50%, helping (helpers only) at 75%,
    /// celebrating at 100%, and gathering in the central plaza at the finale.
    /// Created and set up by <see cref="ResidentManager"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class Resident : MonoBehaviour
    {
        /// <summary>Raised when a resident starts helping to sort the trash.</summary>
        public static event Action<Resident> StartedHelping;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int PickUpId = Animator.StringToHash("PickUp");
        static readonly int CheerId = Animator.StringToHash("Cheer");

        const float k_WaveDistance = 8f;
        const float k_LookDistance = 25f;
        const float k_ItemReach = 0.9f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => StartedHelping = null;

        ResidentSpot m_Spot;
        CleanableZone m_Zone;
        Transform m_Model;
        Transform m_Head;
        Transform m_ArmRight;
        Transform m_ArmLeft;
        Animator m_Animator;
        NavMeshAgent m_Agent;
        Vector3 m_GatherPoint;
        Transform m_Camera;
        Vector3 m_ModelScale;
        float m_Height;
        bool m_Helper;
        bool m_Animated;

        Coroutine m_Routine;
        bool m_Busy;
        bool m_LastWalkOk;
        WasteItem m_Target;
        WasteItem m_Carried;
        RecyclingBin[] m_Bins;
        readonly HashSet<WasteItem> m_Unreachable = new HashSet<WasteItem>();
        NavMeshPath m_Path;

        float m_LookWeight;
        float m_LookYaw;
        float m_LookPitch;
        float m_WaveWeight;
        float m_CarryWeight;
        bool m_Turning;

        public ResidentState state { get; private set; } = ResidentState.Hidden;
        public bool isHelper => m_Helper;
        public CleanableZone zone => m_Zone;

        /// <summary>Sets the resident up at its spot, hidden. Called once by the <see cref="ResidentManager"/>.</summary>
        public void Init(ResidentSpot spot, Transform model, Animator animator, bool helper, Vector3 gatherPoint, float height)
        {
            m_Spot = spot;
            m_Zone = spot.zone;
            m_Model = model;
            m_Animator = animator;
            m_Animated = animator != null && animator.runtimeAnimatorController != null;
            m_Helper = helper;
            m_GatherPoint = gatherPoint;
            m_Height = height;
            m_ModelScale = model.localScale;
            m_Head = FindBone(model, "head");
            m_ArmRight = FindBone(model, "arm-right");
            m_ArmLeft = FindBone(model, "arm-left");
            m_Agent = GetComponent<NavMeshAgent>();
            m_Path = new NavMeshPath();
            if (m_Zone != null)
            {
                m_Bins = m_Zone.GetComponentsInChildren<RecyclingBin>(true);
                m_Zone.ProgressChanged += OnZoneProgress;
            }
            m_Model.gameObject.SetActive(false);
            Evaluate();
        }

        void OnEnable() => GameFlow.StateChanged += OnGameState;

        void OnDisable() => GameFlow.StateChanged -= OnGameState;

        void OnDestroy()
        {
            if (m_Zone != null)
                m_Zone.ProgressChanged -= OnZoneProgress;
            LetGoOfItems();
        }

        void OnZoneProgress(CleanableZone zone) => Evaluate();

        void OnGameState(GameState gameState) => Evaluate();

        void Evaluate()
        {
            if (m_Zone == null)
                return;
            var target = TargetState();
            if (target > state)
                Enter(target);
        }

        ResidentState TargetState()
        {
            if (GameFlow.state == GameState.Finale || GameFlow.state == GameState.Summary)
                return ResidentState.Gathering;
            float p = m_Zone.progress;
            if (m_Zone.total > 0 && p >= 1f)
                return ResidentState.Celebrating;
            if (p >= 0.75f && m_Helper)
                return ResidentState.Helping;
            if (p >= 0.5f)
                return ResidentState.Waving;
            if (p >= 0.25f)
                return ResidentState.Watching;
            return ResidentState.Hidden;
        }

        void Enter(ResidentState next)
        {
            var previous = state;
            state = next;
            if (m_Routine != null)
                StopCoroutine(m_Routine);
            m_Routine = null;
            m_Busy = false;
            LetGoOfItems();
            StopWalking();

            if (previous == ResidentState.Hidden)
                StartCoroutine(Appear());

            switch (next)
            {
                case ResidentState.Helping:
                    m_Routine = StartCoroutine(HelpRoutine());
                    StartedHelping?.Invoke(this);
                    break;
                case ResidentState.Celebrating:
                    m_Routine = StartCoroutine(CelebrateRoutine());
                    break;
                case ResidentState.Gathering:
                    m_Routine = StartCoroutine(GatherRoutine());
                    break;
            }
        }

        IEnumerator Appear()
        {
            m_Model.gameObject.SetActive(true);
            Feedback.Sparkle(transform.position + Vector3.up * m_Height * 0.5f, Color.white);
            const float duration = 0.4f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                // Ease out with a small overshoot.
                float k = t / duration - 1f;
                float s = 1f + 2.2f * k * k * k + 1.2f * k * k;
                m_Model.localScale = m_ModelScale * s;
                yield return null;
            }
            m_Model.localScale = m_ModelScale;
        }

        // ---------- Every frame ----------

        void Update()
        {
            if (state == ResidentState.Hidden)
                return;
            if (m_Camera == null && Camera.main != null)
                m_Camera = Camera.main.transform;

            float speed = AgentActive() ? m_Agent.velocity.magnitude : 0f;
            if (m_Animated)
                m_Animator.SetFloat(SpeedId, speed, 0.1f, Time.deltaTime);
            bool walking = speed > 0.15f;

            Vector3 toPlayer = Vector3.zero;
            float distance = float.MaxValue;
            if (m_Camera != null)
            {
                toPlayer = Vector3.ProjectOnPlane(m_Camera.position - transform.position, Vector3.up);
                distance = toPlayer.magnitude;
            }

            bool waving = state == ResidentState.Waving && !walking && !m_Busy && distance < k_WaveDistance;
            bool looking = !walking && distance < k_LookDistance;
            float dt = Time.deltaTime;
            m_LookWeight = Mathf.MoveTowards(m_LookWeight, looking ? 1f : 0f, dt * 2f);
            m_WaveWeight = Mathf.MoveTowards(m_WaveWeight, waving ? 1f : 0f, dt * 3f);
            m_CarryWeight = Mathf.MoveTowards(m_CarryWeight, m_Carried != null ? 1f : 0f, dt * 4f);

            // Standing still: turn the body toward the player when the head alone can't follow.
            if (!walking && !m_Busy && distance > 0.5f && distance < k_LookDistance)
            {
                float angle = Vector3.SignedAngle(transform.forward, toPlayer, Vector3.up);
                if (Mathf.Abs(angle) > 60f)
                    m_Turning = true;
                else if (Mathf.Abs(angle) < 10f)
                    m_Turning = false;
                if (m_Turning)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toPlayer), 150f * dt);
            }
        }

        /// <summary>Procedural head look, wave and carry pose, on top of the Animator's pose.</summary>
        void LateUpdate()
        {
            if (state == ResidentState.Hidden)
                return;
            float dt = Time.deltaTime;

            if (m_Head != null && m_Camera != null && m_LookWeight > 0.001f)
            {
                Vector3 local = transform.InverseTransformDirection(m_Camera.position - m_Head.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -70f, 70f);
                float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -35f, 25f);
                m_LookYaw = Mathf.LerpAngle(m_LookYaw, yaw, 8f * dt);
                m_LookPitch = Mathf.LerpAngle(m_LookPitch, pitch, 8f * dt);
                m_Head.rotation = Quaternion.AngleAxis(m_LookYaw * m_LookWeight, transform.up)
                                  * Quaternion.AngleAxis(m_LookPitch * m_LookWeight, transform.right)
                                  * m_Head.rotation;
            }

            if (m_CarryWeight > 0.001f)
            {
                // Both arms forward, holding the item in front of the chest.
                var forward = Quaternion.AngleAxis(-75f * m_CarryWeight, transform.right);
                if (m_ArmRight != null)
                    m_ArmRight.rotation = forward * m_ArmRight.rotation;
                if (m_ArmLeft != null)
                    m_ArmLeft.rotation = forward * m_ArmLeft.rotation;
            }

            if (m_WaveWeight > 0.001f && m_ArmRight != null)
            {
                // Raise the arm to the side and swing it. The sign keeps it outward whichever side the bone is on.
                float side = Vector3.Dot(m_ArmRight.position - transform.position, transform.right) >= 0f ? 1f : -1f;
                float angle = (145f + 22f * Mathf.Sin(Time.time * 9f)) * m_WaveWeight * side;
                m_ArmRight.rotation = Quaternion.AngleAxis(angle, transform.forward) * m_ArmRight.rotation;
            }

            if (m_Carried != null)
                m_Carried.transform.position = Vector3.Lerp(m_Carried.transform.position, CarryPoint(), 1f - Mathf.Exp(-20f * dt));
        }

        Vector3 CarryPoint() => transform.position + Vector3.up * (m_Height * 0.5f) + transform.forward * 0.35f;

        // ---------- Helping ----------

        IEnumerator HelpRoutine()
        {
            yield return new WaitForSeconds(Random.Range(0.5f, 2f));
            if (!EnableAgent())
                yield break;
            yield return WalkTo(m_Spot.exitPosition, 8f);

            while (true)
            {
                var item = FindItem();
                if (item == null)
                {
                    m_Unreachable.Clear();
                    yield return new WaitForSeconds(2f);
                    continue;
                }

                m_Target = item;
                item.reservedBy = this;
                yield return WalkTo(item.transform.position, 25f, () => !IsFree(item), k_ItemReach);
                if (!IsFree(item) || !m_LastWalkOk)
                {
                    if (IsFree(item))
                        m_Unreachable.Add(item);
                    ReleaseTarget();
                    continue;
                }

                // Pick it up.
                m_Busy = true;
                FaceTowards(item.transform.position);
                if (m_Animated)
                    m_Animator.SetTrigger(PickUpId);
                yield return new WaitForSeconds(0.55f);
                if (!IsFree(item))
                {
                    m_Busy = false;
                    ReleaseTarget();
                    continue;
                }
                m_Target = null;
                m_Carried = item;
                item.BeginCarry();
                yield return new WaitForSeconds(0.45f);
                m_Busy = false;

                // Take it to the right bin.
                var bin = FindBin(item.category);
                if (bin == null)
                {
                    DropCarried();
                    yield return new WaitForSeconds(1f);
                    continue;
                }
                Vector3 front = bin.mouth.position - bin.mouth.forward * 0.6f;
                yield return WalkTo(front, 30f, null, 1.1f);
                FaceTowards(bin.mouth.position);
                yield return new WaitForSeconds(0.25f);
                if (m_Carried != null)
                {
                    var carried = m_Carried;
                    m_Carried = null;
                    bin.ReceiveFromResident(carried);
                }
                yield return new WaitForSeconds(Random.Range(0.4f, 1f));
            }
        }

        bool IsFree(WasteItem item) =>
            item != null && item.isActiveAndEnabled && !item.isConsumed && !item.isHeld && !item.isFloating && !item.isCarried
            && (item.reservedBy == null || ReferenceEquals(item.reservedBy, this));

        WasteItem FindItem()
        {
            WasteItem best = null;
            float bestDistance = float.MaxValue;
            foreach (var item in WasteItem.all)
            {
                if (item.zone != m_Zone || item.reservedBy != null || !IsFree(item) || m_Unreachable.Contains(item))
                    continue;
                float d = (item.transform.position - transform.position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = item;
                }
            }
            if (best == null)
                return null;

            // Only go for items that can be reached on foot (not on a roof or in the water).
            if (!NavMesh.SamplePosition(best.transform.position, out var hit, 1.2f, NavMesh.AllAreas)
                || !m_Agent.CalculatePath(hit.position, m_Path) || m_Path.status != NavMeshPathStatus.PathComplete)
            {
                m_Unreachable.Add(best);
                return null;
            }
            return best;
        }

        RecyclingBin FindBin(WasteCategory category)
        {
            RecyclingBin best = null;
            float bestDistance = float.MaxValue;
            var bins = m_Bins != null && m_Bins.Length > 0 ? m_Bins : FindObjectsByType<RecyclingBin>(FindObjectsInactive.Exclude);
            foreach (var bin in bins)
            {
                if (bin == null || bin.accepts != category || bin.mouth == null)
                    continue;
                float d = (bin.transform.position - transform.position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = bin;
                }
            }
            return best;
        }

        void ReleaseTarget()
        {
            if (m_Target != null && ReferenceEquals(m_Target.reservedBy, this))
                m_Target.reservedBy = null;
            m_Target = null;
        }

        void DropCarried()
        {
            if (m_Carried == null)
                return;
            var item = m_Carried;
            m_Carried = null;
            item.transform.position = transform.position + transform.forward * 0.4f + Vector3.up * 0.3f;
            item.EndCarry();
        }

        void LetGoOfItems()
        {
            ReleaseTarget();
            DropCarried();
        }

        // ---------- Celebrating and gathering ----------

        IEnumerator CelebrateRoutine()
        {
            yield return new WaitForSeconds(Random.Range(0f, 0.8f));
            Cheer();
            yield return new WaitForSeconds(3f);

            if (!m_Helper || !EnableAgent())
            {
                // The crowd stays at its door and cheers now and then.
                while (true)
                {
                    yield return new WaitForSeconds(Random.Range(6f, 12f));
                    Cheer();
                }
            }

            // Helpers stroll around their zone.
            Vector3 centre = m_Zone.transform.position;
            while (true)
            {
                Vector2 r = Random.insideUnitCircle * 6f;
                if (NavMesh.SamplePosition(centre + new Vector3(r.x, 0f, r.y), out var hit, 2f, NavMesh.AllAreas))
                    yield return WalkTo(hit.position, 15f);
                yield return new WaitForSeconds(Random.Range(2f, 5f));
                if (Random.value < 0.35f)
                    Cheer();
            }
        }

        IEnumerator GatherRoutine()
        {
            yield return new WaitForSeconds(Random.Range(0f, 1.5f));
            if (EnableAgent())
            {
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    Vector3 p = m_GatherPoint + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(4.5f, 7.5f);
                    if (!NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas))
                        continue;
                    yield return WalkTo(hit.position, 45f);
                    break;
                }
            }
            FaceTowards(m_GatherPoint);
            while (true)
            {
                Cheer();
                yield return new WaitForSeconds(Random.Range(3f, 6f));
            }
        }

        void Cheer()
        {
            if (m_Animated)
                m_Animator.SetTrigger(CheerId);
        }

        // ---------- Walking ----------

        bool AgentActive() => m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh;

        /// <summary>Turns the NavMeshAgent on (it is off while the resident just stands at its spot).</summary>
        bool EnableAgent()
        {
            if (m_Agent == null)
                return false;
            if (!m_Agent.enabled)
            {
                if (!NavMesh.SamplePosition(transform.position, out var hit, 2f, NavMesh.AllAreas))
                    return false;
                transform.position = hit.position;
                m_Agent.enabled = true;
            }
            return m_Agent.isOnNavMesh;
        }

        IEnumerator WalkTo(Vector3 target, float timeout, Func<bool> abort = null, float reach = 0.6f)
        {
            m_LastWalkOk = false;
            if (!AgentActive() || !m_Agent.SetDestination(target))
                yield break;
            m_Agent.isStopped = false;
            float end = Time.time + timeout;
            while (Time.time < end)
            {
                if (abort != null && abort())
                    break;
                if (FlatDistance(transform.position, target) <= reach)
                {
                    m_LastWalkOk = true;
                    break;
                }
                if (!m_Agent.pathPending && (m_Agent.pathStatus == NavMeshPathStatus.PathInvalid
                    || (m_Agent.remainingDistance <= m_Agent.stoppingDistance && m_Agent.velocity.sqrMagnitude < 0.01f)))
                {
                    m_LastWalkOk = FlatDistance(transform.position, target) <= reach + 0.5f;
                    break;
                }
                yield return null;
            }
            StopWalking();
        }

        void StopWalking()
        {
            if (AgentActive())
                m_Agent.ResetPath();
        }

        void FaceTowards(Vector3 point)
        {
            Vector3 d = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            if (d.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(d);
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        static Transform FindBone(Transform root, string name)
        {
            if (root.name == name)
                return root;
            foreach (Transform child in root)
            {
                var found = FindBone(child, name);
                if (found != null)
                    return found;
            }
            return null;
        }
    }
}
