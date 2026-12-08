using UnityEngine;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class Cockroach : MonoBehaviour
    {
        enum State { Crawling, Pausing, Fleeing, Gone }

        [SerializeField] float m_CrawlSpeed = 0.28f;
        [SerializeField] float m_FleeSpeed = 0.75f;
        [SerializeField] float m_ScareDistance = 1.8f;

        static Material s_ShellMat;
        static Material s_LegMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_ShellMat = null;
            s_LegMat = null;
        }

        CleanableZone m_Zone;
        Transform m_PropTransform;
        SurfacePatch m_Patch;
        MeshCollider[] m_Surfaces;
        bool m_HasSurface;
        float m_LastU;
        float m_LastV;
        float m_VanishThreshold = 0.5f;

        float m_U;
        float m_V;
        float m_HeadingRad;
        float m_TurnRateRad;

        State m_State = State.Crawling;
        float m_StateTimer;
        float m_StartleTimer;
        float m_AnimPhase;
        Vector3 m_BaseScale;

        Transform m_BodyPivot;
        Transform m_AntennaL;
        Transform m_AntennaR;
        readonly Transform[] m_Legs = new Transform[6];

        void Awake()
        {
            m_BaseScale = Vector3.one * 1.35f;
            transform.localScale = m_BaseScale;
            if (m_BodyPivot == null)
                BuildVisual();
        }

        void OnDestroy()
        {
            if (m_Zone != null)
                m_Zone.ProgressChanged -= OnZoneProgressChanged;
        }

        public void Init(CleanableZone zone, Transform propTransform, SurfacePatch patch, float vanishThreshold, MeshCollider[] surfaces)
        {
            if (m_Zone != null)
                m_Zone.ProgressChanged -= OnZoneProgressChanged;

            m_Zone = zone;
            m_PropTransform = propTransform;
            m_Patch = patch;
            m_Surfaces = surfaces;
            m_VanishThreshold = vanishThreshold;
            m_AnimPhase = Random.Range(0f, Mathf.PI * 2f);

            m_U = Random.Range(-patch.halfU * 0.85f, patch.halfU * 0.85f);
            m_V = Random.Range(-patch.halfV * 0.85f, patch.halfV * 0.85f);
            m_HeadingRad = Random.Range(0f, Mathf.PI * 2f);
            m_TurnRateRad = Random.Range(-0.8f, 0.8f);

            for (int attempt = 0; attempt < 20 && !m_HasSurface; attempt++)
            {
                m_U = Random.Range(-patch.halfU * .85f, patch.halfU * .85f);
                m_V = Random.Range(-patch.halfV * .85f, patch.halfV * .85f);
                ApplyPatchTransform();
            }
            if (!m_HasSurface)
            {
                m_State = State.Gone;
                gameObject.SetActive(false);
                return;
            }

            if (m_Zone != null)
                m_Zone.ProgressChanged += OnZoneProgressChanged;

            if (zone != null && (zone.remainingTrash == 0 || zone.progress >= m_VanishThreshold))
            {
                m_State = State.Gone;
                gameObject.SetActive(false);
                return;
            }

            m_State = State.Crawling;
            m_StateTimer = Random.Range(1.2f, 3.0f);
        }

        void OnZoneProgressChanged(CleanableZone zone)
        {
            if (m_State == State.Fleeing || m_State == State.Gone)
                return;
            if (zone.remainingTrash == 0 || zone.progress >= m_VanishThreshold)
            {
                m_State = State.Fleeing;
                m_StateTimer = 1.1f;
                m_TurnRateRad = Random.Range(-2.5f, 2.5f);
            }
        }

        void Update()
        {
            if (m_State == State.Gone)
                return;

            if (m_PropTransform == null || !m_PropTransform.gameObject.activeInHierarchy || m_PropTransform.lossyScale.sqrMagnitude < 0.0001f)
            {
                m_State = State.Gone;
                gameObject.SetActive(false);
                return;
            }

            m_StartleTimer = Mathf.Max(0f, m_StartleTimer - Time.deltaTime);

            switch (m_State)
            {
                case State.Crawling:
                    CheckPlayerProximity();
                    MoveOnSurface(m_StartleTimer > 0f ? m_FleeSpeed : m_CrawlSpeed);
                    m_StateTimer -= Time.deltaTime;
                    if (m_StateTimer <= 0f)
                    {
                        m_State = State.Pausing;
                        m_StateTimer = Random.Range(0.5f, 1.5f);
                    }
                    break;

                case State.Pausing:
                    CheckPlayerProximity();
                    m_StateTimer -= Time.deltaTime;
                    if (m_StartleTimer > 0f || m_StateTimer <= 0f)
                    {
                        m_State = State.Crawling;
                        m_StateTimer = Random.Range(1.2f, 3.0f);
                        m_TurnRateRad = Random.Range(-1.1f, 1.1f);
                    }
                    break;

                case State.Fleeing:
                    MoveOnSurface(m_FleeSpeed);
                    m_StateTimer -= Time.deltaTime;
                    if (m_StateTimer <= 0.6f)
                    {
                        float shrink = Mathf.Clamp01(m_StateTimer / 0.6f);
                        transform.localScale = m_BaseScale * shrink;
                    }
                    if (m_StateTimer <= 0f)
                    {
                        m_State = State.Gone;
                        gameObject.SetActive(false);
                        return;
                    }
                    break;
            }

            if (m_State == State.Pausing)
                ApplyPatchTransform();
            Animate();
        }

        void CheckPlayerProximity()
        {
            if (m_StartleTimer > 0f || Camera.main == null)
                return;

            float distSq = (transform.position - Camera.main.transform.position).sqrMagnitude;
            if (distSq < m_ScareDistance * m_ScareDistance)
            {
                m_StartleTimer = 2.0f;
                m_State = State.Crawling;
                m_StateTimer = 2.0f;
                m_TurnRateRad = Random.Range(-2.5f, 2.5f);
            }
        }

        void MoveOnSurface(float speed)
        {
            float dt = Time.deltaTime;
            m_HeadingRad += m_TurnRateRad * dt;

            float cos = Mathf.Cos(m_HeadingRad);
            float sin = Mathf.Sin(m_HeadingRad);
            m_U += cos * speed * dt;
            m_V += sin * speed * dt;

            bool bounced = false;
            if (m_U > m_Patch.halfU)
            {
                m_U = m_Patch.halfU;
                cos = -Mathf.Abs(cos);
                bounced = true;
            }
            else if (m_U < -m_Patch.halfU)
            {
                m_U = -m_Patch.halfU;
                cos = Mathf.Abs(cos);
                bounced = true;
            }

            if (m_V > m_Patch.halfV)
            {
                m_V = m_Patch.halfV;
                sin = -Mathf.Abs(sin);
                bounced = true;
            }
            else if (m_V < -m_Patch.halfV)
            {
                m_V = -m_Patch.halfV;
                sin = Mathf.Abs(sin);
                bounced = true;
            }

            if (bounced)
            {
                m_HeadingRad = Mathf.Atan2(sin, cos) + Random.Range(-0.45f, 0.45f);
                m_TurnRateRad = Random.Range(-1.0f, 1.0f);
            }

            ApplyPatchTransform();
        }

        void ApplyPatchTransform()
        {
            if (m_Surfaces == null)
            {
                m_State = State.Gone;
                gameObject.SetActive(false);
                return;
            }
            m_Patch.EvaluateWorld(m_PropTransform, m_U, m_V, out Vector3 worldPos, out Vector3 worldNormal);

            var ray = new Ray(worldPos + worldNormal * .15f, -worldNormal);
            bool supported = false;
            RaycastHit nearest = default;
            float distance = .3f;
            foreach (var surface in m_Surfaces)
            {
                if (surface != null && surface.enabled && surface.Raycast(ray, out var hit, distance)
                    && Vector3.Dot(hit.normal, worldNormal) > .65f)
                {
                    nearest = hit;
                    distance = hit.distance;
                    supported = true;
                }
            }
            if (!supported)
            {
                m_U = m_LastU;
                m_V = m_LastV;
                m_HeadingRad += Mathf.PI;
                return;
            }
            m_HasSurface = true;
            m_LastU = m_U;
            m_LastV = m_V;
            worldPos = nearest.point + nearest.normal * .002f;
            worldNormal = nearest.normal;

            Vector3 localDir = m_Patch.axisU * Mathf.Cos(m_HeadingRad) + m_Patch.axisV * Mathf.Sin(m_HeadingRad);
            Vector3 worldForward = Vector3.ProjectOnPlane(m_PropTransform.TransformDirection(localDir), worldNormal);
            if (worldNormal.sqrMagnitude < 1e-5f)
                worldNormal = Vector3.up;
            if (worldForward.sqrMagnitude < 1e-5f)
            {
                Vector3 referenceAxis = Mathf.Abs(worldNormal.y) < 0.9f ? Vector3.up : Vector3.right;
                worldForward = Vector3.Cross(worldNormal, referenceAxis);
            }

            transform.SetPositionAndRotation(worldPos, Quaternion.LookRotation(worldForward.normalized, worldNormal));
        }

        void Animate()
        {
            bool moving = m_State == State.Crawling || m_State == State.Fleeing;
            if (moving)
            {
                m_AnimPhase += Time.deltaTime * (m_State == State.Fleeing ? 42f : 26f);
                float swing = Mathf.Sin(m_AnimPhase) * 28f;
                for (int i = 0; i < 6; i++)
                {
                    if (m_Legs[i] == null) continue;
                    float sign = (i % 2 == 0) ? 1f : -1f;
                    m_Legs[i].localRotation = Quaternion.Euler(0f, swing * sign, 0f);
                }
            }
            else
            {
                m_AnimPhase += Time.deltaTime * 6f;
            }

            float twitch = Mathf.Sin(m_AnimPhase * 0.7f) * 12f;
            if (m_AntennaL != null)
                m_AntennaL.localRotation = Quaternion.Euler(-20f + twitch * 0.4f, -22f + twitch, 0f);
            if (m_AntennaR != null)
                m_AntennaR.localRotation = Quaternion.Euler(-20f - twitch * 0.4f, 22f - twitch, 0f);
        }

        void BuildVisual()
        {
            EnsureMaterials();

            var bodyPivot = new GameObject("Body");
            bodyPivot.transform.SetParent(transform, false);
            bodyPivot.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            m_BodyPivot = bodyPivot.transform;

            CreatePart(PrimitiveType.Sphere, "Carapace", m_BodyPivot, Vector3.zero, Quaternion.identity, new Vector3(0.042f, 0.020f, 0.088f), s_ShellMat);
            CreatePart(PrimitiveType.Sphere, "Head", m_BodyPivot, new Vector3(0f, -0.001f, 0.042f), Quaternion.identity, new Vector3(0.030f, 0.016f, 0.028f), s_LegMat);

            var antL = new GameObject("Antenna_L");
            antL.transform.SetParent(m_BodyPivot, false);
            antL.transform.localPosition = new Vector3(-0.008f, 0.003f, 0.052f);
            m_AntennaL = antL.transform;
            CreatePart(PrimitiveType.Cylinder, "Wire", m_AntennaL, new Vector3(0f, 0f, 0.026f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.003f, 0.026f, 0.003f), s_LegMat);

            var antR = new GameObject("Antenna_R");
            antR.transform.SetParent(m_BodyPivot, false);
            antR.transform.localPosition = new Vector3(0.008f, 0.003f, 0.052f);
            m_AntennaR = antR.transform;
            CreatePart(PrimitiveType.Cylinder, "Wire", m_AntennaR, new Vector3(0f, 0f, 0.026f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.003f, 0.026f, 0.003f), s_LegMat);

            float[] zOffsets = { 0.022f, 0f, -0.022f };
            for (int row = 0; row < 3; row++)
            {
                for (int side = 0; side < 2; side++)
                {
                    int idx = row * 2 + side;
                    float xSign = side == 0 ? -1f : 1f;
                    var legPivot = new GameObject("Leg_" + idx);
                    legPivot.transform.SetParent(m_BodyPivot, false);
                    legPivot.transform.localPosition = new Vector3(xSign * 0.016f, -0.004f, zOffsets[row]);
                    m_Legs[idx] = legPivot.transform;
                    CreatePart(PrimitiveType.Cylinder, "Limb", legPivot.transform, new Vector3(xSign * 0.016f, -0.003f, 0f), Quaternion.Euler(0f, 0f, xSign * 70f), new Vector3(0.004f, 0.018f, 0.004f), s_LegMat);
                }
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
            if (s_ShellMat != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            s_ShellMat = CreateMat(shader, new Color(0.30f, 0.13f, 0.05f), 0.7f);
            s_LegMat = CreateMat(shader, new Color(0.11f, 0.06f, 0.03f), 0.35f);
        }

        static Material CreateMat(Shader shader, Color colour, float smoothness)
        {
            var mat = new Material(shader) { enableInstancing = true };
            mat.color = colour;
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", colour);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }
    }
}
