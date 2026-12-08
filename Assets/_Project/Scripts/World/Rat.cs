using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class Rat : MonoBehaviour
    {
        enum State { Patrolling, Sniffing, Fleeing, EnteringSewer, WaitingInSewer, Gone }

        [Header("Behaviour")]
        [Tooltip("Patrol speed while scurrying between trash items (m/s).")]
        [SerializeField] float m_PatrolSpeed = 1.9f;
        [Tooltip("Flee speed when scared or when the zone gets clean (m/s).")]
        [SerializeField] float m_FleeSpeed = 3.6f;
        [Tooltip("Distance at which the player startles the rat into dashing away.")]
        [SerializeField] float m_ScareDistance = 2.5f;

        static Material s_FurMat;
        static Material s_PinkMat;
        static Material s_EyeMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_FurMat = null;
            s_PinkMat = null;
            s_EyeMat = null;
        }

        CleanableZone m_Zone;
        readonly List<WasteItem> m_ZoneItems = new List<WasteItem>();
        Vector3 m_FleeTarget;
        NavMeshAgent m_Agent;

        State m_State = State.Patrolling;
        float m_StateTimer;
        float m_StartleCooldown;
        float m_AnimPhase;
        Vector3 m_BaseScale;

        Transform m_BodyPivot;
        Transform m_HeadPivot;
        Transform m_TailPivot;
        readonly Transform[] m_Legs = new Transform[4];

        void Awake()
        {
            m_BaseScale = transform.localScale;
            if (m_BodyPivot == null)
                BuildVisual();

            m_Agent = GetComponent<NavMeshAgent>();
            if (m_Agent == null)
                m_Agent = gameObject.AddComponent<NavMeshAgent>();
            m_Agent.radius = 0.14f;
            m_Agent.height = 0.22f;
            m_Agent.speed = m_PatrolSpeed;
            m_Agent.angularSpeed = 540f;
            m_Agent.acceleration = 14f;
            m_Agent.stoppingDistance = 0.25f;
            m_Agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
        }

        void OnDestroy()
        {
            if (m_Zone != null)
                m_Zone.ProgressChanged -= OnZoneProgressChanged;
        }

        public void Init(CleanableZone zone, IEnumerable<WasteItem> items, float scareDistance)
        {
            if (m_Zone != null)
                m_Zone.ProgressChanged -= OnZoneProgressChanged;

            m_Zone = zone;
            m_ScareDistance = scareDistance;

            m_ZoneItems.Clear();
            if (items != null)
                m_ZoneItems.AddRange(items);

            m_AnimPhase = Random.Range(0f, Mathf.PI * 2f);

            if (m_Zone != null)
                m_Zone.ProgressChanged += OnZoneProgressChanged;

            if (zone.remainingTrash == 0)
            {
                Disappear();
                return;
            }

            m_State = State.Patrolling;
            PickNextTrashTarget(false);
        }

        void OnZoneProgressChanged(CleanableZone zone)
        {
            if (zone.remainingTrash > 0)
                return;
            if (m_State == State.WaitingInSewer)
                Disappear();
            else if (m_State == State.Patrolling || m_State == State.Sniffing)
                BeginFleeing();
        }

        void Update()
        {
            if (m_State == State.WaitingInSewer)
            {
                m_StateTimer -= Time.deltaTime;
                if (m_StateTimer <= 0f)
                    TryReturnFromSewer();
                return;
            }
            if (m_State == State.Gone)
                return;

            m_StartleCooldown = Mathf.Max(0f, m_StartleCooldown - Time.deltaTime);

            switch (m_State)
            {
                case State.Patrolling:
                    if (CheckPlayerProximity())
                        break;
                    if (m_Agent.isOnNavMesh && !m_Agent.pathPending && m_Agent.remainingDistance <= m_Agent.stoppingDistance + 0.1f)
                    {
                        m_State = State.Sniffing;
                        m_StateTimer = Random.Range(0.7f, 1.8f);
                        m_Agent.speed = m_PatrolSpeed;
                    }
                    break;

                case State.Sniffing:
                    if (CheckPlayerProximity())
                        break;
                    m_StateTimer -= Time.deltaTime;
                    if (m_StateTimer <= 0f)
                    {
                        m_State = State.Patrolling;
                        PickNextTrashTarget(false);
                    }
                    break;

                case State.Fleeing:
                    m_StateTimer -= Time.deltaTime;
                    Vector3 toDrain = transform.position - m_FleeTarget;
                    toDrain.y = 0f;
                    if (toDrain.sqrMagnitude < .32f * .32f)
                    {
                        m_Agent.enabled = false;
                        m_State = State.EnteringSewer;
                        m_StateTimer = .55f;
                    }
                    else if (m_StateTimer <= 0f)
                        BeginFleeing();
                    break;

                case State.EnteringSewer:
                    m_StateTimer -= Time.deltaTime;
                    float progress = 1f - Mathf.Clamp01(m_StateTimer / .55f);
                    transform.position = Vector3.Lerp(transform.position, m_FleeTarget - Vector3.up * .23f, progress);
                    transform.localScale = m_BaseScale * (1f - progress * .8f);
                    if (m_StateTimer <= 0f)
                    {
                        if (m_Zone.remainingTrash == 0)
                            Disappear();
                        else
                        {
                            m_State = State.WaitingInSewer;
                            m_StateTimer = Random.Range(8f, 12f);
                            m_BodyPivot.gameObject.SetActive(false);
                        }
                        return;
                    }
                    break;
            }

            Animate();
        }

        bool CheckPlayerProximity()
        {
            if (m_StartleCooldown > 0f || !PlayerIsNear(transform.position))
                return false;
            m_StartleCooldown = 1f;
            BeginFleeing();
            return m_State == State.Fleeing;
        }

        bool PlayerIsNear(Vector3 position)
        {
            Camera camera = Camera.main;
            if (camera == null)
                return false;
            Vector3 offset = position - camera.transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude < m_ScareDistance * m_ScareDistance;
        }

        void TryReturnFromSewer()
        {
            if (m_Zone.remainingTrash == 0)
            {
                Disappear();
                return;
            }

            m_StateTimer = 2f;
            if (!NavMesh.SamplePosition(m_FleeTarget, out var hit, 1f, NavMesh.AllAreas) || PlayerIsNear(hit.position))
                return;

            transform.position = hit.position;
            transform.localScale = m_BaseScale;
            m_Agent.enabled = true;
            if (!m_Agent.isOnNavMesh)
            {
                m_Agent.enabled = false;
                return;
            }

            m_Agent.stoppingDistance = 0.25f;
            m_State = State.Patrolling;
            PickNextTrashTarget(false);
            m_BodyPivot.gameObject.SetActive(true);
        }

        void Disappear()
        {
            m_State = State.Gone;
            gameObject.SetActive(false);
        }

        void PickNextTrashTarget(bool startled)
        {
            if (m_Agent == null || !m_Agent.isOnNavMesh)
                return;

            m_Agent.speed = startled ? m_FleeSpeed : m_PatrolSpeed;

            Vector3 target = transform.position;
            bool found = false;

            var candidates = new List<WasteItem>();
            for (int i = 0; i < m_ZoneItems.Count; i++)
            {
                var item = m_ZoneItems[i];
                if (item != null && item.gameObject.activeInHierarchy && !item.isHeld && !item.isCarried && !item.isConsumed)
                    candidates.Add(item);
            }

            if (candidates.Count > 0)
            {
                WasteItem chosen = candidates[Random.Range(0, candidates.Count)];
                Vector2 offset2D = Random.insideUnitCircle.normalized * Random.Range(0.45f, 1.35f);
                Vector3 raw = chosen.transform.position + new Vector3(offset2D.x, 0f, offset2D.y);
                if (NavMesh.SamplePosition(raw, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                {
                    target = hit.position;
                    found = true;
                }
            }

            if (!found)
            {
                Vector2 wander = Random.insideUnitCircle * 3.5f;
                Vector3 raw = transform.position + new Vector3(wander.x, 0f, wander.y);
                if (NavMesh.SamplePosition(raw, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                    target = hit.position;
            }

            m_Agent.SetDestination(target);
        }

        void BeginFleeing()
        {
            if (!SewerDrain.TryFindReachable(m_Agent, out var drain))
            {
                if (m_Zone.remainingTrash == 0)
                    Disappear();
                else
                {
                    m_State = State.Patrolling;
                    PickNextTrashTarget(true);
                }
                return;
            }
            m_FleeTarget = drain;
            m_State = State.Fleeing;
            m_StateTimer = 25f;
            m_Agent.speed = m_FleeSpeed;
            m_Agent.stoppingDistance = .12f;
            m_Agent.SetDestination(drain);
        }

        void Animate()
        {
            float speed = m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh ? m_Agent.velocity.magnitude : 0f;
            bool moving = speed > 0.1f;

            if (moving)
            {
                m_AnimPhase += Time.deltaTime * (8f + speed * 5f);
                float bob = Mathf.Abs(Mathf.Sin(m_AnimPhase)) * 0.018f;
                m_BodyPivot.localPosition = new Vector3(0f, 0.075f + bob, 0f);
                m_BodyPivot.localRotation = Quaternion.Euler(Mathf.Sin(m_AnimPhase * 2f) * 3f, 0f, Mathf.Sin(m_AnimPhase) * 4f);

                float legSwing = Mathf.Sin(m_AnimPhase) * 38f;
                if (m_Legs[0] != null) m_Legs[0].localRotation = Quaternion.Euler(legSwing, 0f, 0f);
                if (m_Legs[1] != null) m_Legs[1].localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
                if (m_Legs[2] != null) m_Legs[2].localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
                if (m_Legs[3] != null) m_Legs[3].localRotation = Quaternion.Euler(legSwing, 0f, 0f);

                if (m_TailPivot != null)
                    m_TailPivot.localRotation = Quaternion.Euler(-12f, Mathf.Sin(m_AnimPhase * 1.2f) * 24f, 0f);
                if (m_HeadPivot != null)
                    m_HeadPivot.localRotation = Quaternion.Euler(4f, 0f, 0f);
            }
            else
            {
                m_AnimPhase += Time.deltaTime * 4f;
                m_BodyPivot.localPosition = new Vector3(0f, 0.07f, 0f);
                m_BodyPivot.localRotation = Quaternion.identity;

                for (int i = 0; i < 4; i++)
                    if (m_Legs[i] != null)
                        m_Legs[i].localRotation = Quaternion.identity;

                if (m_HeadPivot != null)
                    m_HeadPivot.localRotation = Quaternion.Euler(Mathf.Sin(m_AnimPhase * 2.5f) * 8f, Mathf.Sin(m_AnimPhase) * 14f, 0f);
                if (m_TailPivot != null)
                    m_TailPivot.localRotation = Quaternion.Euler(-8f, Mathf.Sin(m_AnimPhase) * 10f, 0f);
            }
        }

        void BuildVisual()
        {
            EnsureMaterials();

            var bodyPivotGo = new GameObject("Body");
            bodyPivotGo.transform.SetParent(transform, false);
            bodyPivotGo.transform.localPosition = new Vector3(0f, 0.07f, 0f);
            m_BodyPivot = bodyPivotGo.transform;

            CreatePart(PrimitiveType.Capsule, "Torso", m_BodyPivot, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.13f, 0.11f, 0.11f), s_FurMat);

            var headPivotGo = new GameObject("Head");
            headPivotGo.transform.SetParent(m_BodyPivot, false);
            headPivotGo.transform.localPosition = new Vector3(0f, 0.02f, 0.11f);
            m_HeadPivot = headPivotGo.transform;

            CreatePart(PrimitiveType.Sphere, "Skull", m_HeadPivot, new Vector3(0f, 0f, 0.04f), Quaternion.identity, new Vector3(0.095f, 0.08f, 0.12f), s_FurMat);
            CreatePart(PrimitiveType.Sphere, "Nose", m_HeadPivot, new Vector3(0f, -0.005f, 0.10f), Quaternion.identity, new Vector3(0.028f, 0.025f, 0.028f), s_PinkMat);
            CreatePart(PrimitiveType.Sphere, "Ear_L", m_HeadPivot, new Vector3(-0.042f, 0.042f, 0.01f), Quaternion.Euler(15f, -20f, 20f), new Vector3(0.045f, 0.045f, 0.015f), s_PinkMat);
            CreatePart(PrimitiveType.Sphere, "Ear_R", m_HeadPivot, new Vector3(0.042f, 0.042f, 0.01f), Quaternion.Euler(15f, 20f, -20f), new Vector3(0.045f, 0.045f, 0.015f), s_PinkMat);
            CreatePart(PrimitiveType.Sphere, "Eye_L", m_HeadPivot, new Vector3(-0.032f, 0.018f, 0.068f), Quaternion.identity, Vector3.one * 0.018f, s_EyeMat);
            CreatePart(PrimitiveType.Sphere, "Eye_R", m_HeadPivot, new Vector3(0.032f, 0.018f, 0.068f), Quaternion.identity, Vector3.one * 0.018f, s_EyeMat);

            var tailPivotGo = new GameObject("Tail");
            tailPivotGo.transform.SetParent(m_BodyPivot, false);
            tailPivotGo.transform.localPosition = new Vector3(0f, -0.01f, -0.10f);
            m_TailPivot = tailPivotGo.transform;
            CreatePart(PrimitiveType.Cylinder, "TailMesh", m_TailPivot, new Vector3(0f, 0f, -0.10f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.018f, 0.10f, 0.018f), s_PinkMat);

            Vector3[] legPositions =
            {
                new Vector3(-0.045f, -0.035f, 0.055f),
                new Vector3(0.045f, -0.035f, 0.055f),
                new Vector3(-0.048f, -0.035f, -0.055f),
                new Vector3(0.048f, -0.035f, -0.055f),
            };
            for (int i = 0; i < 4; i++)
            {
                var legPivot = new GameObject("Leg_" + i);
                legPivot.transform.SetParent(m_BodyPivot, false);
                legPivot.transform.localPosition = legPositions[i];
                m_Legs[i] = legPivot.transform;
                CreatePart(PrimitiveType.Capsule, "Foot", legPivot.transform, new Vector3(0f, -0.02f, 0f), Quaternion.identity, new Vector3(0.028f, 0.025f, 0.035f), s_FurMat);
            }
        }

        static void CreatePart(PrimitiveType type, string partName, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            var col = go.GetComponent<Collider>();
            if (col != null)
                Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;
        }

        static void EnsureMaterials()
        {
            if (s_FurMat != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            s_FurMat = CreateMat(shader, new Color(0.32f, 0.29f, 0.27f));
            s_PinkMat = CreateMat(shader, new Color(0.76f, 0.56f, 0.58f));
            s_EyeMat = CreateMat(shader, new Color(0.06f, 0.06f, 0.07f));
        }

        static Material CreateMat(Shader shader, Color colour)
        {
            var mat = new Material(shader);
            mat.color = colour;
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", colour);
            return mat;
        }
    }
}
