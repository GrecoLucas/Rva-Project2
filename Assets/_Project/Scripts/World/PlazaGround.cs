using System.Collections.Generic;
using UnityEngine;

namespace ArcaneRestoration.World
{
    public class PlazaGround : MonoBehaviour
    {
        const float k_GrassHeight = .171f;

        readonly List<Vector3> m_Vertices = new List<Vector3>();
        readonly List<int>[] m_Triangles = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        readonly List<Material> m_Materials = new List<Material>();
        readonly List<Mesh> m_Meshes = new List<Mesh>();
        readonly List<Bounds> m_Clearances = new List<Bounds>();
        LawnBlooms m_Blooms;
        struct PathSegment
        {
            public Vector2 start;
            public Vector2 end;
            public float radius;
        }

        readonly List<PathSegment> m_Paths = new List<PathSegment>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            if (FindAnyObjectByType<CleanableZone>() != null && FindAnyObjectByType<PlazaGround>() == null)
                new GameObject("Plaza Paths and Lawns").AddComponent<PlazaGround>();
        }

        void Start()
        {
            m_Materials.Add(Material(new Color(.56f, .55f, .51f)));
            m_Materials.Add(Material(new Color(.58f, .57f, .53f)));
            m_Materials.Add(Material(new Color(.42f, .42f, .39f)));
            var grass = Material(new Color(.27f, .46f, .26f));
            m_Materials.Add(grass);
            grass.SetFloat("_GrassSurface", 1f);
            CollectClearances();

            Path(new Vector2(-10.2f, -6f), new Vector2(10.2f, -6f), 2.1f);
            Bend(new Vector2(10.2f, -6f), new Vector2(12f, -6f), new Vector2(12f, -4.2f), 2.1f);
            Path(new Vector2(12f, -4.2f), new Vector2(12f, 7.2f), 2.1f);
            Bend(new Vector2(12f, 7.2f), new Vector2(12f, 9f), new Vector2(10.2f, 9f), 2.1f);
            Path(new Vector2(10.2f, 9f), new Vector2(-10.2f, 9f), 2.1f);
            Bend(new Vector2(-10.2f, 9f), new Vector2(-12f, 9f), new Vector2(-12f, 7.2f), 2.1f);
            Path(new Vector2(-12f, 7.2f), new Vector2(-12f, -4.2f), 2.1f);
            Bend(new Vector2(-12f, -4.2f), new Vector2(-12f, -6f), new Vector2(-10.2f, -6f), 2.1f);

            Path(new Vector2(-3.8f, 0f), new Vector2(-20f, 0f), 2.4f);
            Path(new Vector2(3.8f, 0f), new Vector2(20f, 0f), 2.4f);
            Path(new Vector2(0f, 3.8f), new Vector2(0f, 20f), 2.4f);
            Path(new Vector2(0f, -3.8f), new Vector2(0f, -20f), 2.4f);
            Path(new Vector2(12f, 9f), new Vector2(17f, 9f), 2.1f);
            BuildPaving();
            BuildGrass();

            var mesh = new Mesh { name = "Plaza paths and grass", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(m_Vertices);
            mesh.subMeshCount = m_Triangles.Length;
            for (int i = 0; i < m_Triangles.Length; i++)
                mesh.SetTriangles(m_Triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            m_Meshes.Add(mesh);
            var paving = new GameObject("Paths and Lawns");
            paving.transform.SetParent(transform, false);
            paving.AddComponent<MeshFilter>().sharedMesh = mesh;
            paving.AddComponent<MeshRenderer>().sharedMaterials = m_Materials.ToArray();
        }

        void Path(Vector2 start, Vector2 end, float width)
        {
            m_Paths.Add(new PathSegment { start = start, end = end, radius = width * .5f });
        }

        void Bend(Vector2 start, Vector2 corner, Vector2 end, float width)
        {
            Vector2 previous = start;
            for (int step = 1; step <= 10; step++)
            {
                float t = step / 10f;
                Vector2 next = (1f - t) * (1f - t) * start
                    + 2f * (1f - t) * t * corner + t * t * end;
                Path(previous, next, width);
                previous = next;
            }
        }

        float DistanceInsidePaving(Vector2 point)
        {
            float distance = 4.7f - point.magnitude;
            foreach (var path in m_Paths)
            {
                Vector2 segment = path.end - path.start;
                float t = Mathf.Clamp01(Vector2.Dot(point - path.start, segment) / segment.sqrMagnitude);
                float inside = path.radius - Vector2.Distance(point, path.start + segment * t);
                distance = Mathf.Max(distance, inside);
            }
            float plazaEdge = Mathf.Min(20f - Mathf.Abs(point.x), 20f - Mathf.Abs(point.y));
            return Mathf.Min(distance, plazaEdge);
        }

        void BuildPaving()
        {
            const float length = .72f;
            const float width = .42f;
            for (int row = -49; row <= 49; row++)
            for (int column = -29; column <= 29; column++)
            {
                Vector2 center = new Vector2((column + (row % 2 == 0 ? 0f : .5f)) * length, row * width);
                if (DistanceInsidePaving(center) < -.45f)
                    continue;
                Tile(center, length * .5f, width * .5f, 2, .174f, 0f, DistanceInsidePaving);
                int material = Mathf.Abs(row * 31 + column * 17) % 5 == 0 ? 1 : 0;
                Tile(center, length * .5f - .012f, width * .5f - .012f, material, .179f, .12f, DistanceInsidePaving);
            }
        }

        void Tile(Vector2 center, float halfX, float halfZ, int material, float y, float inset, System.Func<Vector2, float> field)
        {
            Vector2[] corners = {
                center + new Vector2(-halfX, -halfZ), center + new Vector2(-halfX, halfZ),
                center + new Vector2(halfX, halfZ), center + new Vector2(halfX, -halfZ)
            };
            for (int i = 0; i < 4; i++)
            {
                var triangle = new[] { center, corners[i], corners[(i + 1) % 4] };
                var clipped = new List<Vector2>(4);
                for (int edge = 0; edge < 3; edge++)
                {
                    Vector2 a = triangle[edge];
                    Vector2 b = triangle[(edge + 1) % 3];
                    bool aInside = field(a) >= inset;
                    bool bInside = field(b) >= inset;
                    if (aInside)
                        clipped.Add(a);
                    if (aInside == bInside)
                        continue;
                    Vector2 inside = aInside ? a : b;
                    Vector2 outside = aInside ? b : a;
                    for (int iteration = 0; iteration < 9; iteration++)
                    {
                        Vector2 middle = (inside + outside) * .5f;
                        if (field(middle) >= inset)
                            inside = middle;
                        else
                            outside = middle;
                    }
                    clipped.Add((inside + outside) * .5f);
                }
                if (clipped.Count < 3)
                    continue;
                int index = m_Vertices.Count;
                foreach (var point in clipped)
                    m_Vertices.Add(new Vector3(point.x, y, point.y));
                for (int vertex = 1; vertex < clipped.Count - 1; vertex++)
                    m_Triangles[material].AddRange(new[] { index, index + vertex, index + vertex + 1 });
            }
        }

        void CollectClearances()
        {
            foreach (var water in FindObjectsByType<WaterVolume>(FindObjectsInactive.Exclude))
            {
                var bounds = water.GetComponent<BoxCollider>().bounds;
                bounds.Expand(new Vector3(1.2f, 0f, 1.2f));
                m_Clearances.Add(bounds);
            }
            foreach (var root in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (root.name != "Bench" && root.name != "Market_Stall" && root.name != "Fountain"
                    && root.name != "Bus_Shelter" && root.name != "Ecoponto_Set" && root.name != "CompactBinStation")
                    continue;
                var renderers = root.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0)
                    continue;
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                    bounds.Encapsulate(renderer.bounds);
                bounds.Expand(new Vector3(.65f, 0f, .65f));
                m_Clearances.Add(bounds);
            }
        }

        float DistanceInsideGrass(Vector2 point)
        {
            float distance = Mathf.Min(-DistanceInsidePaving(point) - .055f,
                Mathf.Min(20f - Mathf.Abs(point.x), 20f - Mathf.Abs(point.y)));
            foreach (var bounds in m_Clearances)
            {
                Vector2 q = new Vector2(Mathf.Abs(point.x - bounds.center.x) - bounds.extents.x,
                    Mathf.Abs(point.y - bounds.center.z) - bounds.extents.z);
                float outside = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
                distance = Mathf.Min(distance, outside);
            }
            return distance;
        }

        void BuildGrass()
        {
            const float size = .8f;
            for (int row = -25; row <= 25; row++)
            for (int column = -25; column <= 25; column++)
            {
                var center = new Vector2(column * size, row * size);
                if (DistanceInsideGrass(center) < -.58f)
                    continue;
                Tile(center, size * .5f, size * .5f, 3, k_GrassHeight, 0f, DistanceInsideGrass);
            }
        }

        void Update()
        {
            float progress = CityCleanlinessManager.trashProgress;
            if (m_Blooms == null && progress > 0f)
                PlantLawnFlowers();
            m_Blooms?.Update(progress);
        }

        void PlantLawnFlowers()
        {
            m_Blooms = new LawnBlooms(transform);
            var meadow = FindAnyObjectByType<ParkMeadow>();
            const float spacing = 2.5f;
            for (int row = -8; row <= 8; row++)
            for (int column = -8; column <= 8; column++)
            {
                var center = new Vector2(column * spacing, row * spacing);
                var spot = center + Random.insideUnitCircle * (spacing * .4f);
                if (!CanPlant(spot, meadow))
                {
                    spot = center;
                    if (!CanPlant(spot, meadow))
                        continue;
                }

                // Stagger the first blooms across the plaza so they appear in several lawns at once.
                const int bloomStages = 8;
                int stage = ((row + 8) * 3 + column + 8) % bloomStages;
                float threshold = stage == 0 ? .001f : (stage + Random.Range(-.5f, .5f)) / bloomStages;
                m_Blooms.Add(new Vector3(spot.x, k_GrassHeight, spot.y), threshold, isFlower: true);
            }
        }

        bool CanPlant(Vector2 spot, ParkMeadow meadow) =>
            DistanceInsideGrass(spot) > .15f && (meadow == null || !meadow.ContainsLawn(spot));

        static Material Material(Color color) => new Material(Shader.Find("Arcane Restoration/City Lit")) { color = color };

        void OnDestroy()
        {
            foreach (var mesh in m_Meshes)
                Destroy(mesh);
            foreach (var material in m_Materials)
                Destroy(material);
        }
    }
}
