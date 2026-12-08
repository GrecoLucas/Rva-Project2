using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.World
{
    public enum PetKind { Cat, Dog }

    [DisallowMultipleComponent]
    public class Pet : MonoBehaviour
    {
        enum State { Hidden, Appearing, Roaming, Resting, Gathering }

        [SerializeField] float m_AppearThreshold = 0.75f;
        [SerializeField] float m_WalkSpeed = 1.7f;

        static Material[] s_CatMats;
        static Material[] s_DogMats;
        static Material s_NoseMat;
        static Material s_PinkMat;
        static Material s_EyeMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_CatMats = null;
            s_DogMats = null;
            s_NoseMat = null;
            s_PinkMat = null;
            s_EyeMat = null;
        }

        PetKind m_Kind;
        CleanableZone m_Zone;
        Vector3 m_ZoneCenter;
        Vector3 m_GatherPoint;
        NavMeshAgent m_Agent;

        State m_State = State.Hidden;
        float m_StateTimer;
        float m_AnimPhase;
        Vector3 m_BaseScale;

        Transform m_BodyPivot;
        Transform m_HeadPivot;
        Transform m_TailPivot;
        readonly Transform[] m_Legs = new Transform[4];

        Vector3? m_GatherSlot;
        float m_NextHop;
        float m_HopTime = -1f;

        void OnDestroy()
        {
            if (m_Zone != null)
                m_Zone.ProgressChanged -= OnZoneProgressChanged;
            GameFlow.StateChanged -= OnGameStateChanged;
        }

        public void Init(PetKind kind, CleanableZone zone, Vector3 zoneCenter, Vector3 gatherPoint, float appearThreshold)
        {
            if (m_Zone != null)
                m_Zone.ProgressChanged -= OnZoneProgressChanged;
            GameFlow.StateChanged -= OnGameStateChanged;

            m_Kind = kind;
            m_Zone = zone;
            m_ZoneCenter = zoneCenter;
            m_GatherPoint = gatherPoint;
            m_AppearThreshold = appearThreshold;
            m_WalkSpeed = kind == PetKind.Dog ? 2.0f : 1.55f;
            m_AnimPhase = Random.Range(0f, Mathf.PI * 2f);

            m_BaseScale = Vector3.one * (kind == PetKind.Dog ? Random.Range(0.95f, 1.15f) : Random.Range(0.85f, 1.05f));

            if (m_BodyPivot == null)
                BuildVisual(kind);

            m_Agent = GetComponent<NavMeshAgent>();
            if (m_Agent == null)
                m_Agent = gameObject.AddComponent<NavMeshAgent>();
            m_Agent.radius = 0.22f;
            m_Agent.height = 0.45f;
            m_Agent.speed = m_WalkSpeed;
            m_Agent.angularSpeed = 360f;
            m_Agent.acceleration = 8f;
            m_Agent.stoppingDistance = 0.4f;
            m_Agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

            if (m_Zone != null)
                m_Zone.ProgressChanged += OnZoneProgressChanged;
            GameFlow.StateChanged += OnGameStateChanged;

            if (m_Zone != null && m_Zone.progress >= m_AppearThreshold)
                Appear();
            else
                SetHidden(true);
        }

        /// <summary>The pet's place in the finale circle (<see cref="FinaleCircle"/>).</summary>
        public void GatherAt(Vector3 slot)
        {
            m_GatherSlot = slot;
            if (m_State == State.Gathering && m_Agent != null && m_Agent.isOnNavMesh)
                m_Agent.SetDestination(slot);
        }

        void SetHidden(bool hidden)
        {
            m_State = hidden ? State.Hidden : State.Roaming;
            gameObject.SetActive(!hidden);
        }

        void OnZoneProgressChanged(CleanableZone zone)
        {
            if (m_State == State.Hidden && zone.progress >= m_AppearThreshold)
                Appear();
        }

        void OnGameStateChanged(GameState next)
        {
            if (next != GameState.Finale && next != GameState.Summary)
                return;
            if (m_State == State.Hidden)
                Appear();
            transform.localScale = m_BaseScale;

            m_State = State.Gathering;
            if (m_Agent != null && m_Agent.isOnNavMesh)
            {
                if (m_GatherSlot.HasValue)
                    m_Agent.SetDestination(m_GatherSlot.Value);
                else
                {
                    Vector2 offset = Random.insideUnitCircle * 3.5f;
                    Vector3 raw = m_GatherPoint + new Vector3(offset.x, 0f, offset.y);
                    if (NavMesh.SamplePosition(raw, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                        m_Agent.SetDestination(hit.position);
                }
            }
        }

        void Appear()
        {
            gameObject.SetActive(true);
            transform.localScale = Vector3.zero;
            m_State = State.Appearing;
            m_StateTimer = 0.45f;
            PickNextRoamTarget();
        }

        void Update()
        {
            if (m_State == State.Hidden)
                return;

            switch (m_State)
            {
                case State.Appearing:
                    m_StateTimer -= Time.deltaTime;
                    float t = 1f - Mathf.Clamp01(m_StateTimer / 0.45f);
                    transform.localScale = m_BaseScale * Mathf.SmoothStep(0f, 1f, t);
                    if (m_StateTimer <= 0f)
                    {
                        transform.localScale = m_BaseScale;
                        m_State = State.Roaming;
                    }
                    break;

                case State.Roaming:
                    if (m_Agent.isOnNavMesh && !m_Agent.pathPending && m_Agent.remainingDistance <= m_Agent.stoppingDistance + 0.15f)
                    {
                        m_State = State.Resting;
                        m_StateTimer = Random.Range(1.5f, 3.5f);
                    }
                    break;

                case State.Resting:
                    m_StateTimer -= Time.deltaTime;
                    FacePlayerIfNear();
                    if (m_StateTimer <= 0f)
                    {
                        m_State = State.Roaming;
                        PickNextRoamTarget();
                    }
                    break;

                case State.Gathering:
                    if (m_Agent.isOnNavMesh && !m_Agent.pathPending && m_Agent.remainingDistance <= m_Agent.stoppingDistance + 0.2f)
                    {
                        FacePlayer();
                        if (FinaleCircle.celebrating && Time.time >= m_NextHop)
                        {
                            m_HopTime = 0f;
                            m_NextHop = Time.time + Random.Range(1.5f, 3f);
                        }
                    }
                    break;
            }

            Animate();
        }

        void FacePlayerIfNear()
        {
            if (Camera.main == null)
                return;
            Vector3 toPlayer = Camera.main.transform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 25f && toPlayer.sqrMagnitude > 0.1f)
            {
                Quaternion targetRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 180f * Time.deltaTime);
            }
        }

        void FacePlayer()
        {
            if (Camera.main == null)
                return;
            Vector3 toPlayer = Camera.main.transform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(toPlayer.normalized, Vector3.up), 180f * Time.deltaTime);
        }

        void PickNextRoamTarget()
        {
            if (m_Agent == null || !m_Agent.isOnNavMesh)
                return;

            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * 6.5f;
                Vector3 raw = m_ZoneCenter + new Vector3(offset.x, 0f, offset.y);
                if (NavMesh.SamplePosition(raw, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    m_Agent.SetDestination(hit.position);
                    return;
                }
            }
        }

        void Animate()
        {
            float speed = m_Agent != null ? m_Agent.velocity.magnitude : 0f;
            bool moving = speed > 0.1f;

            bool playerNear = Camera.main != null && (Camera.main.transform.position - transform.position).sqrMagnitude < 16f;
            float baseBodyY = m_Kind == PetKind.Dog ? 0.24f : 0.19f;

            if (moving)
            {
                m_AnimPhase += Time.deltaTime * (7f + speed * 4f);
                float bob = Mathf.Abs(Mathf.Sin(m_AnimPhase)) * 0.025f;
                m_BodyPivot.localPosition = new Vector3(0f, baseBodyY + bob, 0f);
                m_BodyPivot.localRotation = Quaternion.Euler(Mathf.Sin(m_AnimPhase * 2f) * 2.5f, 0f, 0f);

                float legSwing = Mathf.Sin(m_AnimPhase) * 32f;
                if (m_Legs[0] != null) m_Legs[0].localRotation = Quaternion.Euler(legSwing, 0f, 0f);
                if (m_Legs[1] != null) m_Legs[1].localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
                if (m_Legs[2] != null) m_Legs[2].localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
                if (m_Legs[3] != null) m_Legs[3].localRotation = Quaternion.Euler(legSwing, 0f, 0f);
            }
            else
            {
                m_AnimPhase += Time.deltaTime * (playerNear ? 10f : 3.5f);
                m_BodyPivot.localPosition = new Vector3(0f, baseBodyY, 0f);
                m_BodyPivot.localRotation = Quaternion.identity;

                for (int i = 0; i < 4; i++)
                    if (m_Legs[i] != null)
                        m_Legs[i].localRotation = Quaternion.identity;
            }

            if (m_HopTime >= 0f)
            {
                // A happy hop in the finale circle.
                m_HopTime += Time.deltaTime;
                float k = m_HopTime / 0.45f;
                if (k >= 1f)
                    m_HopTime = -1f;
                else
                    m_BodyPivot.localPosition = new Vector3(0f, baseBodyY + Mathf.Sin(k * Mathf.PI) * 0.14f, 0f);
            }

            if (m_HeadPivot != null)
            {
                float nod = moving ? 0f : Mathf.Sin(m_AnimPhase * 0.6f) * 6f;
                float tilt = playerNear && !moving ? Mathf.Sin(m_AnimPhase * 0.4f) * 10f : 0f;
                m_HeadPivot.localRotation = Quaternion.Euler(nod, 0f, tilt);
            }

            if (m_TailPivot != null)
            {
                float wagSpeed = m_Kind == PetKind.Dog ? (playerNear ? 18f : 11f) : 4.5f;
                float wagAngle = m_Kind == PetKind.Dog ? (playerNear ? 34f : 22f) : 14f;
                float basePitch = m_Kind == PetKind.Dog ? 38f : 55f;
                m_TailPivot.localRotation = Quaternion.Euler(basePitch, Mathf.Sin(Time.time * wagSpeed + m_AnimPhase) * wagAngle, 0f);
            }
        }

        void BuildVisual(PetKind kind)
        {
            EnsureMaterials();
            Material coat = kind == PetKind.Cat
                ? s_CatMats[Random.Range(0, s_CatMats.Length)]
                : s_DogMats[Random.Range(0, s_DogMats.Length)];

            if (kind == PetKind.Cat)
                BuildCat(coat);
            else
                BuildDog(coat);
        }

        void BuildCat(Material coat)
        {
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, 0.19f, 0f);
            m_BodyPivot = bodyGo.transform;

            CreatePart(PrimitiveType.Capsule, "Torso", m_BodyPivot, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.16f, 0.19f, 0.16f), coat);

            var headGo = new GameObject("Head");
            headGo.transform.SetParent(m_BodyPivot, false);
            headGo.transform.localPosition = new Vector3(0f, 0.09f, 0.17f);
            m_HeadPivot = headGo.transform;

            CreatePart(PrimitiveType.Sphere, "Skull", m_HeadPivot, new Vector3(0f, 0.02f, 0.02f), Quaternion.identity, new Vector3(0.15f, 0.135f, 0.15f), coat);
            CreatePart(PrimitiveType.Sphere, "Muzzle", m_HeadPivot, new Vector3(0f, -0.005f, 0.085f), Quaternion.identity, new Vector3(0.065f, 0.048f, 0.055f), coat);
            CreatePart(PrimitiveType.Sphere, "Nose", m_HeadPivot, new Vector3(0f, 0.004f, 0.11f), Quaternion.identity, Vector3.one * 0.022f, s_PinkMat);
            CreatePart(PrimitiveType.Cube, "Ear_L", m_HeadPivot, new Vector3(-0.048f, 0.085f, 0.01f), Quaternion.Euler(10f, 0f, 22f), new Vector3(0.036f, 0.052f, 0.025f), coat);
            CreatePart(PrimitiveType.Cube, "Ear_R", m_HeadPivot, new Vector3(0.048f, 0.085f, 0.01f), Quaternion.Euler(10f, 0f, -22f), new Vector3(0.036f, 0.052f, 0.025f), coat);
            CreatePart(PrimitiveType.Sphere, "Eye_L", m_HeadPivot, new Vector3(-0.034f, 0.035f, 0.08f), Quaternion.identity, Vector3.one * 0.024f, s_EyeMat);
            CreatePart(PrimitiveType.Sphere, "Eye_R", m_HeadPivot, new Vector3(0.034f, 0.035f, 0.08f), Quaternion.identity, Vector3.one * 0.024f, s_EyeMat);

            var tailGo = new GameObject("Tail");
            tailGo.transform.SetParent(m_BodyPivot, false);
            tailGo.transform.localPosition = new Vector3(0f, 0.04f, -0.17f);
            m_TailPivot = tailGo.transform;
            CreatePart(PrimitiveType.Capsule, "TailMesh", m_TailPivot, new Vector3(0f, 0.11f, -0.02f), Quaternion.Euler(-15f, 0f, 0f), new Vector3(0.035f, 0.13f, 0.035f), coat);

            BuildLegs(new Vector3(0.055f, -0.04f, 0.11f), new Vector3(0.055f, -0.04f, -0.11f), 0.11f, 0.045f, coat);
        }

        void BuildDog(Material coat)
        {
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            m_BodyPivot = bodyGo.transform;

            CreatePart(PrimitiveType.Capsule, "Torso", m_BodyPivot, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.22f, 0.24f, 0.22f), coat);

            var headGo = new GameObject("Head");
            headGo.transform.SetParent(m_BodyPivot, false);
            headGo.transform.localPosition = new Vector3(0f, 0.12f, 0.22f);
            m_HeadPivot = headGo.transform;

            CreatePart(PrimitiveType.Sphere, "Skull", m_HeadPivot, new Vector3(0f, 0.02f, 0.02f), Quaternion.identity, new Vector3(0.18f, 0.165f, 0.18f), coat);
            CreatePart(PrimitiveType.Capsule, "Snout", m_HeadPivot, new Vector3(0f, -0.01f, 0.105f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.095f, 0.075f, 0.08f), coat);
            CreatePart(PrimitiveType.Sphere, "Nose", m_HeadPivot, new Vector3(0f, 0.005f, 0.165f), Quaternion.identity, Vector3.one * 0.036f, s_NoseMat);
            CreatePart(PrimitiveType.Capsule, "Ear_L", m_HeadPivot, new Vector3(-0.088f, 0.01f, 0.01f), Quaternion.Euler(5f, 0f, 18f), new Vector3(0.045f, 0.075f, 0.065f), s_NoseMat);
            CreatePart(PrimitiveType.Capsule, "Ear_R", m_HeadPivot, new Vector3(0.088f, 0.01f, 0.01f), Quaternion.Euler(5f, 0f, -18f), new Vector3(0.045f, 0.075f, 0.065f), s_NoseMat);
            CreatePart(PrimitiveType.Sphere, "Eye_L", m_HeadPivot, new Vector3(-0.042f, 0.045f, 0.095f), Quaternion.identity, Vector3.one * 0.028f, s_EyeMat);
            CreatePart(PrimitiveType.Sphere, "Eye_R", m_HeadPivot, new Vector3(0.042f, 0.045f, 0.095f), Quaternion.identity, Vector3.one * 0.028f, s_EyeMat);

            var tailGo = new GameObject("Tail");
            tailGo.transform.SetParent(m_BodyPivot, false);
            tailGo.transform.localPosition = new Vector3(0f, 0.06f, -0.22f);
            m_TailPivot = tailGo.transform;
            CreatePart(PrimitiveType.Capsule, "TailMesh", m_TailPivot, new Vector3(0f, 0.08f, -0.02f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.048f, 0.10f, 0.048f), coat);

            BuildLegs(new Vector3(0.072f, -0.05f, 0.14f), new Vector3(0.072f, -0.05f, -0.14f), 0.14f, 0.06f, coat);
        }

        void BuildLegs(Vector3 front, Vector3 back, float legHeight, float legThickness, Material coat)
        {
            Vector3[] positions =
            {
                new Vector3(-front.x, front.y, front.z),
                new Vector3(front.x, front.y, front.z),
                new Vector3(-back.x, back.y, back.z),
                new Vector3(back.x, back.y, back.z),
            };
            for (int i = 0; i < 4; i++)
            {
                var pivot = new GameObject("Leg_" + i);
                pivot.transform.SetParent(m_BodyPivot, false);
                pivot.transform.localPosition = positions[i];
                m_Legs[i] = pivot.transform;
                CreatePart(PrimitiveType.Capsule, "Limb", pivot.transform, new Vector3(0f, -legHeight * 0.5f, 0f), Quaternion.identity, new Vector3(legThickness, legHeight * 0.6f, legThickness), coat);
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
            if (s_CatMats != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            s_CatMats = new[]
            {
                CreateMat(shader, new Color(0.85f, 0.52f, 0.24f)),
                CreateMat(shader, new Color(0.92f, 0.87f, 0.78f)),
                CreateMat(shader, new Color(0.45f, 0.47f, 0.52f)),
            };
            s_DogMats = new[]
            {
                CreateMat(shader, new Color(0.84f, 0.66f, 0.36f)),
                CreateMat(shader, new Color(0.54f, 0.36f, 0.22f)),
                CreateMat(shader, new Color(0.86f, 0.82f, 0.75f)),
            };
            s_NoseMat = CreateMat(shader, new Color(0.18f, 0.13f, 0.10f));
            s_PinkMat = CreateMat(shader, new Color(0.88f, 0.60f, 0.64f));
            s_EyeMat = CreateMat(shader, new Color(0.05f, 0.05f, 0.06f));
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
