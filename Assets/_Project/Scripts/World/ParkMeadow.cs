using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class ParkMeadow : MonoBehaviour
    {
        [Header("Lawn")]
        [SerializeField] Vector3 m_Center = new Vector3(9.2f, 0.168f, 14.4f);
        [SerializeField] Vector2 m_Size = new Vector2(13.6f, 7.6f);
        [SerializeField] float m_CornerRadius = 1.8f;

        [Header("Counts")]
        [SerializeField, Range(0, 120)] int m_FlowerCount = 60;
        [SerializeField, Range(0, 80)] int m_TuftCount = 35;

        static readonly Color k_DirtyGrass = new Color(0.38f, 0.40f, 0.35f);
        static readonly Color k_LushGrass = new Color(0.24f, 0.63f, 0.23f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void EnsureInScene()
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
        LawnBlooms m_Blooms;
        float m_ShownProgress = -1f;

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
            if (m_Blooms == null)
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

            float zoneTrashProgress = m_ParkZone != null ? m_ParkZone.trashProgress : 0f;
            m_Blooms?.Update(Mathf.Max(zoneTrashProgress, CityCleanlinessManager.trashProgress));
        }

        float EffectiveProgress()
        {
            float zoneProgress = m_ParkZone != null ? m_ParkZone.progress : 0f;
            return Mathf.Max(zoneProgress, CityCleanlinessManager.progress);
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
            m_Blooms = new LawnBlooms(transform);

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
                float threshold = Mathf.Lerp(0.01f, 0.95f, t);

                m_Blooms.Add(worldPos, threshold, isFlower);
                created++;
            }
        }

        bool TryPickGrassSpot(out Vector3 worldPos)
        {
            float halfX = m_Size.x * 0.5f - 0.35f;
            float halfZ = m_Size.y * 0.5f - 0.35f;
            float lx = Random.Range(-halfX, halfX);
            float lz = Random.Range(-halfZ, halfZ);

            worldPos = new Vector3(m_Center.x + lx, m_Center.y, m_Center.z + lz);
            if (!ContainsLawn(new Vector2(worldPos.x, worldPos.z), 0.35f) || HolidayDecorations.IsShrubFootprint(worldPos))
                return false;

            if (DistSq2D(worldPos, 6.5f, 14.5f) < 1.35f * 1.35f)
                return false;
            if (DistSq2D(worldPos, 11.3f, 16.0f) < 1.1f * 1.1f)
                return false;
            if (DistSq2D(worldPos, 12.7f, 16.0f) < 1.1f * 1.1f)
                return false;

            return true;
        }

        internal bool ContainsLawn(Vector2 point, float inset = 0f)
        {
            Vector2 local = point - new Vector2(m_Center.x, m_Center.z);
            Vector2 halfSize = m_Size * 0.5f;
            float radius = Mathf.Min(m_CornerRadius, halfSize.x * 0.9f, halfSize.y * 0.9f);
            Vector2 cornerOffset = new Vector2(Mathf.Abs(local.x), Mathf.Abs(local.y)) - halfSize + Vector2.one * radius;
            float distance = Vector2.Max(cornerOffset, Vector2.zero).magnitude
                + Mathf.Min(Mathf.Max(cornerOffset.x, cornerOffset.y), 0f) - radius;
            return distance <= -inset;
        }

        static float DistSq2D(Vector3 p, float x, float z)
        {
            float dx = p.x - x;
            float dz = p.z - z;
            return dx * dx + dz * dz;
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
    }
}
