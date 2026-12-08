using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class ParkMeadow : MonoBehaviour
    {
        struct BloomItem
        {
            public Transform root;
            public float threshold;
            public float targetScale;
            public float grown;
            public float swayPhase;
            public bool active;
        }

        [Header("Lawn")]
        [SerializeField] Vector3 m_Center = new Vector3(9.2f, 0.168f, 14.4f);
        [SerializeField] Vector2 m_Size = new Vector2(13.6f, 7.6f);
        [SerializeField] float m_CornerRadius = 1.8f;

        [Header("Counts")]
        [SerializeField, Range(0, 120)] int m_FlowerCount = 60;
        [SerializeField, Range(0, 80)] int m_TuftCount = 35;

        static readonly Color k_DirtyGrass = new Color(0.38f, 0.40f, 0.35f);
        static readonly Color k_LushGrass = new Color(0.24f, 0.63f, 0.23f);

        static Material s_StemMat;
        static Material s_CenterMat;
        static Material[] s_PetalMats;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_StemMat = null;
            s_CenterMat = null;
            s_PetalMats = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureInScene()
        {
            if (FindAnyObjectByType<CleanableZone>() == null)
                return;
            if (FindAnyObjectByType<ParkMeadow>(FindObjectsInactive.Include) != null)
                return;

            var go = new GameObject("Park Meadow");
            go.AddComponent<ParkMeadow>();
        }

        CleanableZone m_ParkZone;
        Material m_LawnMat;
        Mesh m_LawnMesh;
        readonly List<BloomItem> m_Blooms = new List<BloomItem>();
        float m_ShownProgress = -1f;
        bool m_BuiltFlowers;

        void Awake()
        {
            transform.position = m_Center;
            FindParkZone();
            BuildLawn();
        }

        void OnEnable() => GameFlow.GameStarted += OnGameStarted;

        void OnDisable() => GameFlow.GameStarted -= OnGameStarted;

        void OnDestroy()
        {
            if (m_LawnMat != null)
                Destroy(m_LawnMat);
            if (m_LawnMesh != null)
                Destroy(m_LawnMesh);
        }

        void Start()
        {
            if (GameFlow.state == GameState.Playing)
                OnGameStarted();
        }

        void FindParkZone()
        {
            CleanableZone[] zones = FindObjectsByType<CleanableZone>(FindObjectsInactive.Include);
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i].regionName == "BusStopPlay")
                {
                    m_ParkZone = zones[i];
                    return;
                }
            }
            if (zones.Length > 0)
                m_ParkZone = zones[0];
        }

        void OnGameStarted()
        {
            if (!m_BuiltFlowers)
                BuildBlooms();
        }

        void Update()
        {
            float target = EffectiveProgress();

            if (!Mathf.Approximately(m_ShownProgress, target))
            {
                m_ShownProgress = m_ShownProgress < 0f
                    ? target
                    : Mathf.MoveTowards(m_ShownProgress, target, 0.5f * Time.deltaTime);

                if (m_LawnMat != null)
                {
                    Color c = Color.Lerp(k_DirtyGrass, k_LushGrass, m_ShownProgress);
                    m_LawnMat.color = c;
                    if (m_LawnMat.HasProperty("_BaseColor"))
                        m_LawnMat.SetColor("_BaseColor", c);
                }
            }

            UpdateBlooms(target);
        }

        float EffectiveProgress()
        {
            float zoneProgress = m_ParkZone != null ? m_ParkZone.progress : 0f;
            return Mathf.Max(zoneProgress, CityCleanlinessManager.progress);
        }

        void UpdateBlooms(float progress)
        {
            if (m_Blooms.Count == 0)
                return;

            float dt = Time.deltaTime;
            float time = Time.time;

            for (int i = 0; i < m_Blooms.Count; i++)
            {
                BloomItem b = m_Blooms[i];
                bool shouldExist = progress >= b.threshold;

                if (!b.active && shouldExist)
                {
                    b.active = true;
                    b.root.gameObject.SetActive(true);
                }
                else if (b.active && !shouldExist && b.grown <= 0f)
                {
                    b.active = false;
                    b.root.gameObject.SetActive(false);
                }

                if (b.active)
                {
                    float goal = shouldExist ? 1f : 0f;
                    if (!Mathf.Approximately(b.grown, goal))
                    {
                        b.grown = Mathf.MoveTowards(b.grown, goal, 1.6f * dt);
                        float eased = Mathf.SmoothStep(0f, 1f, b.grown);
                        b.root.localScale = Vector3.one * (b.targetScale * eased);
                    }

                    float sway = Mathf.Sin(time * 1.8f + b.swayPhase) * 4f;
                    b.root.localRotation = Quaternion.Euler(sway, b.swayPhase * 57.3f, sway * 0.5f);
                }

                m_Blooms[i] = b;
            }
        }

        void BuildLawn()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m_LawnMat = new Material(shader);
            m_LawnMat.color = k_DirtyGrass;
            if (m_LawnMat.HasProperty("_BaseColor"))
                m_LawnMat.SetColor("_BaseColor", k_DirtyGrass);
            if (m_LawnMat.HasProperty("_Smoothness"))
                m_LawnMat.SetFloat("_Smoothness", 0.08f);

            m_LawnMesh = CreateRoundedRectMesh(m_Size.x, m_Size.y, m_CornerRadius, 6);

            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = m_LawnMesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m_LawnMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        void BuildBlooms()
        {
            m_BuiltFlowers = true;
            EnsureBloomMaterials();

            int total = m_FlowerCount + m_TuftCount;
            int created = 0;
            int attempts = 0;
            int maxAttempts = total * 12;

            while (created < total && attempts < maxAttempts)
            {
                attempts++;
                if (!TryPickGrassSpot(out Vector3 worldPos))
                    continue;

                bool isFlower = created < m_FlowerCount;
                float t = total <= 1 ? 0.5f : (float)created / (total - 1);
                float threshold = Mathf.Lerp(0.08f, 0.95f, t);

                Transform root = isFlower
                    ? CreateFlower(worldPos, created)
                    : CreateGrassTuft(worldPos, created);

                root.localScale = Vector3.zero;
                root.gameObject.SetActive(false);

                m_Blooms.Add(new BloomItem
                {
                    root = root,
                    threshold = threshold,
                    targetScale = isFlower ? Random.Range(0.85f, 1.35f) : Random.Range(0.8f, 1.25f),
                    grown = 0f,
                    swayPhase = Random.Range(0f, Mathf.PI * 2f),
                    active = false
                });
                created++;
            }
        }

        bool TryPickGrassSpot(out Vector3 worldPos)
        {
            float halfX = m_Size.x * 0.5f - 0.35f;
            float halfZ = m_Size.y * 0.5f - 0.35f;
            float lx = Random.Range(-halfX, halfX);
            float lz = Random.Range(-halfZ, halfZ);

            float innerX = Mathf.Max(0f, halfX - m_CornerRadius);
            float innerZ = Mathf.Max(0f, halfZ - m_CornerRadius);
            float dx = Mathf.Max(0f, Mathf.Abs(lx) - innerX);
            float dz = Mathf.Max(0f, Mathf.Abs(lz) - innerZ);
            if (dx * dx + dz * dz > m_CornerRadius * m_CornerRadius)
            {
                worldPos = Vector3.zero;
                return false;
            }

            worldPos = new Vector3(m_Center.x + lx, m_Center.y, m_Center.z + lz);

            if (DistSq2D(worldPos, 6.5f, 14.5f) < 1.35f * 1.35f)
                return false;
            if (DistSq2D(worldPos, 11.3f, 16.0f) < 1.1f * 1.1f)
                return false;
            if (DistSq2D(worldPos, 12.7f, 16.0f) < 1.1f * 1.1f)
                return false;

            return true;
        }

        static float DistSq2D(Vector3 p, float x, float z)
        {
            float dx = p.x - x;
            float dz = p.z - z;
            return dx * dx + dz * dz;
        }

        Transform CreateFlower(Vector3 worldPos, int index)
        {
            var go = new GameObject("Flower_" + index);
            go.transform.SetParent(transform, true);
            go.transform.position = worldPos;

            float stemHeight = Random.Range(0.14f, 0.24f);
            CreatePart(PrimitiveType.Cylinder, "Stem", go.transform,
                new Vector3(0f, stemHeight * 0.5f, 0f), Quaternion.identity,
                new Vector3(0.016f, stemHeight * 0.5f, 0.016f), s_StemMat);

            CreatePart(PrimitiveType.Cube, "Leaf", go.transform,
                new Vector3(0.025f, stemHeight * 0.45f, 0f), Quaternion.Euler(0f, 0f, -35f),
                new Vector3(0.055f, 0.008f, 0.026f), s_StemMat);

            Material petalMat = s_PetalMats[Random.Range(0, s_PetalMats.Length)];
            var head = new GameObject("Head");
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0f, stemHeight, 0f);
            head.transform.localRotation = Quaternion.Euler(Random.Range(-10f, 10f), 0f, Random.Range(-10f, 10f));

            CreatePart(PrimitiveType.Sphere, "Center", head.transform,
                Vector3.zero, Quaternion.identity, new Vector3(0.045f, 0.028f, 0.045f), s_CenterMat);

            for (int p = 0; p < 5; p++)
            {
                float angle = p * 72f * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0.004f, Mathf.Sin(angle)) * 0.042f;
                Quaternion rot = Quaternion.Euler(12f, -p * 72f, 0f);
                CreatePart(PrimitiveType.Sphere, "Petal_" + p, head.transform,
                    offset, rot, new Vector3(0.042f, 0.016f, 0.036f), petalMat);
            }

            return go.transform;
        }

        Transform CreateGrassTuft(Vector3 worldPos, int index)
        {
            var go = new GameObject("Tuft_" + index);
            go.transform.SetParent(transform, true);
            go.transform.position = worldPos;

            for (int b = 0; b < 3; b++)
            {
                float yaw = b * 120f + Random.Range(-15f, 15f);
                Quaternion rot = Quaternion.Euler(Random.Range(12f, 24f), yaw, 0f);
                float h = Random.Range(0.09f, 0.14f);
                CreatePart(PrimitiveType.Cube, "Blade_" + b, go.transform,
                    rot * new Vector3(0f, h * 0.5f, 0f), rot,
                    new Vector3(0.018f, h, 0.008f), s_StemMat);
            }

            return go.transform;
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
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static Mesh CreateRoundedRectMesh(float width, float depth, float radius, int cornerSegments)
        {
            float halfW = width * 0.5f;
            float halfD = depth * 0.5f;
            float r = Mathf.Min(radius, halfW * 0.9f, halfD * 0.9f);

            var perimeter = new List<Vector3>();
            Vector2[] cornerCenters =
            {
                new Vector2( halfW - r,  halfD - r),
                new Vector2(-halfW + r,  halfD - r),
                new Vector2(-halfW + r, -halfD + r),
                new Vector2( halfW - r, -halfD + r)
            };

            for (int c = 0; c < 4; c++)
            {
                float startDeg = c * 90f;
                for (int s = 0; s <= cornerSegments; s++)
                {
                    float rad = (startDeg + 90f * ((float)s / cornerSegments)) * Mathf.Deg2Rad;
                    perimeter.Add(new Vector3(
                        cornerCenters[c].x + Mathf.Cos(rad) * r,
                        0f,
                        cornerCenters[c].y + Mathf.Sin(rad) * r));
                }
            }

            int n = perimeter.Count;
            var verts = new Vector3[n + 1];
            var normals = new Vector3[n + 1];
            var tris = new int[n * 3];

            verts[0] = Vector3.zero;
            normals[0] = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                verts[i + 1] = perimeter[i];
                normals[i + 1] = Vector3.up;

                int next = (i + 1) % n;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = "ParkMeadowLawn" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        static void EnsureBloomMaterials()
        {
            if (s_StemMat != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            s_StemMat = CreateMat(shader, new Color(0.20f, 0.58f, 0.20f));
            s_CenterMat = CreateMat(shader, new Color(0.95f, 0.72f, 0.14f));
            s_PetalMats = new[]
            {
                CreateMat(shader, new Color(0.98f, 0.84f, 0.18f)),
                CreateMat(shader, new Color(0.92f, 0.24f, 0.26f)),
                CreateMat(shader, new Color(0.68f, 0.42f, 0.92f)),
                CreateMat(shader, new Color(0.96f, 0.46f, 0.68f)),
                CreateMat(shader, new Color(0.32f, 0.68f, 0.96f)),
                CreateMat(shader, new Color(0.98f, 0.52f, 0.16f)),
                CreateMat(shader, new Color(0.96f, 0.96f, 0.94f)),
            };
        }

        static Material CreateMat(Shader shader, Color colour)
        {
            var mat = new Material(shader) { enableInstancing = true };
            mat.color = colour;
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", colour);
            return mat;
        }
    }
}
