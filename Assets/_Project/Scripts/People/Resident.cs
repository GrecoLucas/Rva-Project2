using System;
using System.Collections;
using System.Collections.Generic;
using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace ArcaneRestoration.People
{
    public enum ResidentState { Hidden, Watching, Waving, Helping, Celebrating, Gathering }

    [DisallowMultipleComponent]
    public class Resident : MonoBehaviour
    {
        public static event Action<Resident> StartedHelping;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int PickUpId = Animator.StringToHash("PickUp");
        static readonly int CheerId = Animator.StringToHash("Cheer");

        const float k_WaveDistance = 8f;
        const float k_LookDistance = 25f;
        const float k_ItemReach = 0.9f;
        const float k_PersonalSpace = 0.7f;
        static readonly float[] k_CustomerSpots = { -.75f, .75f };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            StartedHelping = null;
            s_Seats.Clear();
            s_Vendors.Clear();
            s_Customers.Clear();
            s_All.Clear();
        }

        ResidentSpot m_Spot;
        CleanableZone m_Zone;
        Transform m_Model;
        Transform m_Head;
        Quaternion m_HeadRest;
        Transform m_ArmRight;
        Transform m_ArmLeft;
        Transform m_LegLeft;
        Transform m_LegRight;
        bool m_Sitting;
        bool m_HasSittingAnimation;
        float m_SeatPoseWeight;
        Vector3 m_SeatHipPosition;
        AnimatorCullingMode m_BeforeSeatCulling;
        Transform m_Seat;
        Transform m_Stall;
        Vector3 m_StandAfterSeat;
        static readonly Dictionary<Transform, Resident> s_Seats = new Dictionary<Transform, Resident>();
        static readonly Dictionary<Transform, Resident> s_Vendors = new Dictionary<Transform, Resident>();
        static readonly Dictionary<(Transform, int), Resident> s_Customers = new Dictionary<(Transform, int), Resident>();
        static readonly List<Resident> s_All = new List<Resident>();
        (Transform, int)? m_CustomerSpot;
        Animator m_Animator;
        NavMeshAgent m_Agent;
        Vector3 m_GatherPoint;
        Transform m_Camera;
        bool m_Arrived;
        bool m_EnteredStreet;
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
        Vector3? m_GatherSlot;
        bool m_InCircle;

        public ResidentState state { get; private set; } = ResidentState.Hidden;
        public bool isHelper => m_Helper;
        public CleanableZone zone => m_Zone;

        /// <summary>The resident's place in the finale circle (<see cref="FinaleCircle"/>).</summary>
        public void GatherAt(Vector3 slot) => m_GatherSlot = slot;

        public void Init(ResidentSpot spot, Transform model, Animator animator, bool helper, Vector3 gatherPoint, float height)
        {
            m_Spot = spot;
            m_Zone = spot.zone;
            m_Model = model;
            m_Animator = animator;
            m_Animated = animator != null && animator.runtimeAnimatorController != null;
            if (m_Animated)
                foreach (var parameter in animator.parameters)
                    if (parameter.name == "Sitting")
                        m_HasSittingAnimation = true;
            m_Helper = helper;
            m_GatherPoint = gatherPoint;
            m_Height = height;
            m_Head = FindBone(model, "head");
            if (m_Head != null)
                m_HeadRest = Quaternion.Inverse(transform.rotation) * m_Head.rotation;
            m_ArmRight = FindBone(model, "arm-right");
            m_ArmLeft = FindBone(model, "arm-left");
            m_LegLeft = FindBone(model, "leg-left");
            m_LegRight = FindBone(model, "leg-right");
            m_Agent = GetComponent<NavMeshAgent>();
            m_Path = new NavMeshPath();
            if (m_Zone != null)
            {
                m_Bins = m_Zone.GetComponentsInChildren<RecyclingBin>(true);
                m_Zone.ProgressChanged += OnZoneProgress;
            }
            if (m_Zone != null && m_Zone.regionName == "Market")
                foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                    if (t.name == "Market_Stall" && !s_Vendors.ContainsKey(t))
                    {
                        m_Stall = t;
                        s_Vendors[t] = this;
                        break;
                    }
            m_Model.gameObject.SetActive(false);
            Evaluate();
        }

        void OnEnable()
        {
            s_All.Add(this);
            GameFlow.StateChanged += OnGameState;
        }

        void OnDisable()
        {
            s_All.Remove(this);
            GameFlow.StateChanged -= OnGameState;
        }

        void OnDestroy()
        {
            if (m_Zone != null)
                m_Zone.ProgressChanged -= OnZoneProgress;
            LeaveSeat();
            LeaveCustomerSpot();
            if (m_Stall != null)
                s_Vendors.Remove(m_Stall);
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
            state = next;
            if (m_Routine != null)
                StopCoroutine(m_Routine);
            m_Routine = null;
            LeaveSeat();
            LeaveCustomerSpot();
            m_Busy = false;
            LetGoOfItems();
            StopWalking();

            m_Routine = StartCoroutine(LiveInCity());
        }

        IEnumerator LiveInCity()
        {
            if (!m_Arrived)
            {
                yield return ArriveOnFoot();
                if (!m_Arrived)
                    yield break;
            }
            if (m_Stall != null && state != ResidentState.Gathering)
            {
                yield return SellAtMarket();
                yield break;
            }
            switch (state)
            {
                case ResidentState.Helping:
                    StartedHelping?.Invoke(this);
                    yield return HelpRoutine();
                    break;
                case ResidentState.Celebrating:
                    yield return CelebrateRoutine();
                    break;
                case ResidentState.Gathering:
                    yield return GatherRoutine();
                    break;
                default:
                    yield return StrollRoutine();
                    break;
            }
        }

        IEnumerator ArriveOnFoot()
        {
            if (!m_EnteredStreet)
            {
                yield return new WaitForSeconds(Random.Range(0.5f, 3.5f));
                while (!TryEnterStreet())
                    yield return new WaitForSeconds(0.75f);
            }
            m_Busy = true;
            yield return WalkTo(m_Spot.exitPosition, 45f);
            m_Busy = false;
            m_Arrived = true;
        }

        bool TryEnterStreet()
        {
            var camera = Camera.main;
            Vector3 destination = m_Spot.exitPosition;
            Vector3 tangent = m_Spot.facing * Vector3.right;
            Vector3[] entrances = {
                m_Spot.standPosition + tangent * 10f,
                m_Spot.standPosition - tangent * 10f,
                new Vector3(-18f, destination.y, 0f), new Vector3(18f, destination.y, 0f),
                new Vector3(0f, destination.y, -18f), new Vector3(0f, destination.y, 18f)
            };
            foreach (var entrance in entrances)
            {
                Vector3 entry = new Vector3(Mathf.Clamp(entrance.x, -18f, 18f), entrance.y, Mathf.Clamp(entrance.z, -18f, 18f));
                if (!NavMesh.SamplePosition(entry, out var hit, 2f, NavMesh.AllAreas)
                    || FlatDistance(hit.position, destination) < 4f)
                    continue;
                if (camera != null)
                {
                    Vector3 head = hit.position + Vector3.up * (m_Height * 0.5f);
                    Vector3 view = camera.WorldToViewportPoint(head);
                    if (Vector3.Distance(camera.transform.position, head) < 6f
                        || (view.z > 0f && view.x > -0.3f && view.x < 1.3f && view.y > -0.3f && view.y < 1.3f))
                        continue;
                }
                if (!NavMesh.CalculatePath(hit.position, destination, NavMesh.AllAreas, m_Path)
                    || m_Path.status != NavMeshPathStatus.PathComplete)
                    continue;
                transform.position = hit.position;
                FaceTowards(destination);
                if (!EnableAgent())
                    continue;
                m_EnteredStreet = true;
                m_Model.gameObject.SetActive(true);
                return true;
            }
            return false;
        }

        IEnumerator StrollRoutine()
        {
            while (true)
            {
                if (m_Stall != null)
                    yield return SellAtMarket();
                else if (Random.value < .5f)
                    yield return RestOnBench();
                else
                    yield return VisitMarket();
                yield return new WaitForSeconds(Random.Range(1.5f, 4f));
            }
        }

        IEnumerator RestOnBench()
        {
            if (!m_HasSittingAnimation || m_LegLeft == null || m_LegRight == null)
            {
                yield return VisitMarket();
                yield break;
            }
            if (!EnableAgent())
                yield break;
            Transform nearest = null;
            float distance = float.MaxValue;
            foreach (var candidate in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (candidate.name == "Bench" && !s_Seats.ContainsKey(candidate)
                    && (candidate.position - transform.position).sqrMagnitude < distance)
                {
                    nearest = candidate;
                    distance = (candidate.position - transform.position).sqrMagnitude;
                }
            if (nearest == null)
            {
                yield return VisitMarket();
                yield break;
            }
            m_Seat = nearest;
            s_Seats[nearest] = this;
            Vector3 front = -nearest.forward;
            Vector3 approach = nearest.position + front * .9f;
            if (!NavMesh.SamplePosition(approach, out var hit, 1f, NavMesh.AllAreas))
            {
                LeaveSeat();
                yield break;
            }
            yield return WalkTo(hit.position, 35f);
            if (!m_LastWalkOk)
            {
                LeaveSeat();
                yield break;
            }
            m_StandAfterSeat = transform.position;
            m_Busy = true;
            m_Agent.enabled = false;
            m_BeforeSeatCulling = m_Animator.cullingMode;
            m_Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            m_Animator.SetFloat(SpeedId, 0f);
            m_SeatHipPosition = nearest.position + Vector3.up * .51f + front * .015f;
            Vector3 start = transform.position;
            Quaternion startRotation = transform.rotation;
            Quaternion seatRotation = Quaternion.LookRotation(front);
            Vector3 seatRoot = nearest.position + front * .03f;
            m_Animator.SetBool("Sitting", true);
            m_Sitting = true;
            for (float time = 0f; time < .7f; time += Time.deltaTime)
            {
                float blend = Mathf.SmoothStep(0f, 1f, time / .7f);
                transform.SetPositionAndRotation(Vector3.Lerp(start, seatRoot, blend),
                    Quaternion.Slerp(startRotation, seatRotation, blend));
                m_SeatPoseWeight = blend;
                yield return null;
            }
            transform.SetPositionAndRotation(seatRoot, seatRotation);
            m_SeatPoseWeight = 1f;
            yield return new WaitForSeconds(Random.Range(9f, 18f));
            for (float waited = 0f; waited < 8f && IsOccupied(m_StandAfterSeat); waited += .25f)
                yield return new WaitForSeconds(.25f);
            m_Animator.SetBool("Sitting", false);
            start = transform.position;
            Vector3 offset = m_Model.localPosition;
            for (float time = 0f; time < .7f; time += Time.deltaTime)
            {
                float blend = Mathf.SmoothStep(0f, 1f, time / .7f);
                m_SeatPoseWeight = 1f - blend;
                transform.position = Vector3.Lerp(start, m_StandAfterSeat, blend);
                m_Model.localPosition = Vector3.Lerp(offset, Vector3.zero, blend);
                yield return null;
            }
            LeaveSeat();
        }

        void LeaveSeat()
        {
            if (m_Sitting)
            {
                transform.position = m_StandAfterSeat;
                m_Model.localPosition = Vector3.zero;
                m_SeatPoseWeight = 0f;
                m_Animator.cullingMode = m_BeforeSeatCulling;
                if (m_HasSittingAnimation)
                    m_Animator.SetBool("Sitting", false);
                m_Sitting = false;
                EnableAgent();
            }
            if (m_Seat != null)
                s_Seats.Remove(m_Seat);
            m_Seat = null;
            m_Busy = false;
        }

        IEnumerator VisitMarket()
        {
            if (!EnableAgent())
                yield break;
            var stalls = new List<Transform>();
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (t.name == "Market_Stall")
                    stalls.Add(t);
            if (stalls.Count == 0)
            {
                yield return StrollOnce();
                yield break;
            }
            var free = new List<(Transform, int)>();
            foreach (var candidate in stalls)
                for (int i = 0; i < k_CustomerSpots.Length; i++)
                    if (!s_Customers.ContainsKey((candidate, i)))
                        free.Add((candidate, i));
            if (free.Count == 0)
            {
                yield return StrollOnce();
                yield break;
            }
            var spot = free[Random.Range(0, free.Count)];
            s_Customers[spot] = this;
            m_CustomerSpot = spot;
            var stall = spot.Item1;
            Vector3 front = stall.TransformPoint(new Vector3(k_CustomerSpots[spot.Item2], 0f, -1.6f));
            if (!NavMesh.SamplePosition(front, out var hit, 1.2f, NavMesh.AllAreas))
            {
                LeaveCustomerSpot();
                yield break;
            }
            yield return WalkTo(hit.position, 45f, null, .25f);
            if (!m_LastWalkOk)
            {
                LeaveCustomerSpot();
                yield break;
            }
            m_Busy = true;
            FaceTowards(stall.position);
            yield return new WaitForSeconds(Random.Range(5f, 10f));
            m_Busy = false;
            LeaveCustomerSpot();
        }

        void LeaveCustomerSpot()
        {
            if (m_CustomerSpot.HasValue)
                s_Customers.Remove(m_CustomerSpot.Value);
            m_CustomerSpot = null;
        }

        bool IsOccupied(Vector3 point)
        {
            foreach (var other in s_All)
                if (other != this && other.state != ResidentState.Hidden
                    && FlatDistance(other.transform.position, point) < k_PersonalSpace)
                    return true;
            return false;
        }

        IEnumerator SellAtMarket()
        {
            if (!EnableAgent() || m_Stall == null)
                yield break;
            Vector3 behind = m_Stall.TransformPoint(new Vector3(0f, 0f, .6f));
            if (!NavMesh.SamplePosition(behind, out var hit, 1f, NavMesh.AllAreas))
                yield break;
            yield return WalkTo(hit.position, 40f);
            if (!m_LastWalkOk)
                yield break;
            m_Busy = true;
            FaceTowards(m_Stall.TransformPoint(new Vector3(0f, 0f, -2f)));
            while (m_Stall != null)
            {
                if (m_Animated)
                    m_Animator.SetTrigger(PickUpId);
                yield return new WaitForSeconds(Random.Range(4f, 8f));
            }
            m_Busy = false;
        }

        IEnumerator StrollOnce()
        {
            if (!EnableAgent())
            {
                yield return new WaitForSeconds(2f);
                yield break;
            }
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 centre = Random.value < 0.4f ? m_Zone.transform.position : m_GatherPoint;
                Vector2 offset = Random.insideUnitCircle * 15f;
                Vector3 point = centre + new Vector3(offset.x, 0f, offset.y);
                point.x = Mathf.Clamp(point.x, -17f, 17f);
                point.z = Mathf.Clamp(point.z, -17f, 17f);
                if (!NavMesh.SamplePosition(point, out var hit, 2f, NavMesh.AllAreas)
                    || FlatDistance(transform.position, hit.position) < 4f
                    || !m_Agent.CalculatePath(hit.position, m_Path)
                    || m_Path.status != NavMeshPathStatus.PathComplete)
                    continue;
                yield return WalkTo(hit.position, 40f);
                yield break;
            }
            yield return new WaitForSeconds(1f);
        }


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
            bool looking = !walking && !m_Sitting && distance < k_LookDistance;
            float dt = Time.deltaTime;
            m_LookWeight = Mathf.MoveTowards(m_LookWeight, looking ? 1f : 0f, dt * 2f);
            m_WaveWeight = Mathf.MoveTowards(m_WaveWeight, waving ? 1f : 0f, dt * 3f);
            m_CarryWeight = Mathf.MoveTowards(m_CarryWeight, m_Carried != null ? 1f : 0f, dt * 4f);

            // In the finale circle the body always turns to the player; otherwise only when the head can't follow.
            if (!walking && !m_Busy && distance > 0.5f && (m_InCircle || distance < k_LookDistance))
            {
                float angle = Vector3.SignedAngle(transform.forward, toPlayer, Vector3.up);
                if (Mathf.Abs(angle) > (m_InCircle ? 8f : 60f))
                    m_Turning = true;
                else if (Mathf.Abs(angle) < (m_InCircle ? 2f : 10f))
                    m_Turning = false;
                if (m_Turning)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toPlayer), 150f * dt);
            }
        }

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

            // Seated, the head stays upright and faces forwards, whatever the sitting clip or the player do.
            if (m_Head != null && m_Sitting)
                m_Head.rotation = Quaternion.Slerp(m_Head.rotation, transform.rotation * m_HeadRest, m_SeatPoseWeight);

            if (m_CarryWeight > 0.001f)
            {
                var forward = Quaternion.AngleAxis(-75f * m_CarryWeight, transform.right);
                if (m_ArmRight != null)
                    m_ArmRight.rotation = forward * m_ArmRight.rotation;
                if (m_ArmLeft != null)
                    m_ArmLeft.rotation = forward * m_ArmLeft.rotation;
            }

            if (m_WaveWeight > 0.001f && m_ArmRight != null)
            {
                float side = Vector3.Dot(m_ArmRight.position - transform.position, transform.right) >= 0f ? 1f : -1f;
                float angle = (145f + 22f * Mathf.Sin(Time.time * 9f)) * m_WaveWeight * side;
                m_ArmRight.rotation = Quaternion.AngleAxis(angle, transform.forward) * m_ArmRight.rotation;
            }

            if (m_Sitting && m_SeatPoseWeight > 0f && m_LegLeft != null && m_LegRight != null)
            {
                Vector3 hips = (m_LegLeft.position + m_LegRight.position) * .5f;
                m_Model.position += (m_SeatHipPosition - hips) * m_SeatPoseWeight;
            }
            if (m_Carried != null)
                m_Carried.transform.position = Vector3.Lerp(m_Carried.transform.position, CarryPoint(), 1f - Mathf.Exp(-20f * dt));
        }

        Vector3 CarryPoint() => transform.position + Vector3.up * (m_Height * 0.5f) + transform.forward * 0.35f;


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
                    yield return StrollOnce();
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


        IEnumerator CelebrateRoutine()
        {
            yield return new WaitForSeconds(Random.Range(0f, 0.8f));
            Cheer();
            yield return new WaitForSeconds(3f);

            yield return StrollRoutine();
        }

        IEnumerator GatherRoutine()
        {
            yield return new WaitForSeconds(Random.Range(0.2f, 1.2f));
            if (EnableAgent())
            {
                if (m_GatherSlot.HasValue)
                    yield return WalkTo(m_GatherSlot.Value, 45f, null, 0.4f);
                else
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        Vector3 p = m_GatherPoint + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(4.5f, 7.5f);
                        if (!NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas))
                            continue;
                        yield return WalkTo(hit.position, 45f);
                        break;
                    }
            }
            // In the circle: face the player (Update keeps turning) and cheer with the others once it celebrates.
            m_InCircle = true;
            if (m_Camera != null)
                FaceTowards(m_Camera.position);
            float giveUp = Time.time + 20f;
            while (!FinaleCircle.celebrating && Time.time < giveUp)
                yield return new WaitForSeconds(0.2f);
            yield return new WaitForSeconds(Random.Range(0f, 0.4f));
            while (true)
            {
                Cheer();
                yield return new WaitForSeconds(Random.Range(2f, 4f));
            }
        }

        void Cheer()
        {
            if (m_Animated)
                m_Animator.SetTrigger(CheerId);
        }


        bool AgentActive() => m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh;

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
