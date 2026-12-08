using System.Collections.Generic;
using UnityEngine;

namespace ArcaneRestoration.World
{
    /// <summary>
    /// Stains, dead leaves, dust and grime on the ground of a zone, around its trash spawn points. They fade as the
    /// zone gets cleaner and are gone at 100%. All patches of a zone are one mesh (one draw call), with an atlas
    /// texture made in code, so there are no art files to keep.
    /// </summary>
    [DisallowMultipleComponent]
    public class ZoneDirt : MonoBehaviour
    {
        [Tooltip("Transparent unlit material (URP Unlit, Transparent). Its texture is made in code.")]
        [SerializeField] Material m_Material;
        [Tooltip("Number of dirt patches in the zone.")]
        [SerializeField, Range(1, 40)] int m_Patches = 14;
        [Tooltip("How far from a trash spawn point a patch can be, in metres.")]
        [SerializeField] float m_Scatter = 1.5f;
        [Tooltip("Smallest and largest patch size, in metres.")]
        [SerializeField] Vector2 m_Size = new Vector2(0.6f, 1.6f);
        [Tooltip("Opacity of the dirt in a fully dirty zone.")]
        [SerializeField, Range(0f, 1f)] float m_Opacity = 0.85f;
        [Tooltip("How fast the dirt fades toward the zone's progress (opacity per second).")]
        [SerializeField] float m_FadeSpeed = 0.5f;

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static Texture2D s_Atlas;

        CleanableZone m_Zone;
        MeshRenderer m_Renderer;
        Material m_Instance;
        Mesh m_Mesh;
        float m_Alpha = -1f;

        void Start()
        {
            m_Zone = GetComponentInParent<CleanableZone>();
            if (m_Zone == null || m_Material == null)
            {
                enabled = false;
                return;
            }
            Build();
        }

        void Update()
        {
            if (m_Renderer == null)
                return;
            float target = m_Opacity * (1f - m_Zone.progress);
            m_Alpha = m_Alpha < 0f ? target : Mathf.MoveTowards(m_Alpha, target, m_FadeSpeed * Time.deltaTime);
            m_Instance.SetColor(BaseColorId, new Color(1f, 1f, 1f, m_Alpha));
            m_Renderer.enabled = m_Alpha > 0.005f;
        }

        void Build()
        {
            var points = new List<Vector3>();
            var spawner = m_Zone.GetComponentInChildren<TrashSpawner>(true);
            if (spawner != null && spawner.spawnPoints != null)
                foreach (Transform p in spawner.spawnPoints)
                    points.Add(p.position);
            if (points.Count == 0)
                points.Add(m_Zone.transform.position);

            // Same layout every run for a zone.
            var random = new System.Random(m_Zone.regionName.GetHashCode());
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0, tries = 0; i < m_Patches && tries < m_Patches * 4; tries++)
            {
                Vector3 p = points[random.Next(points.Count)];
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                float r = (float)random.NextDouble() * m_Scatter;
                p += new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (!FindGround(p, out var ground, out var normal))
                    continue;
                float size = Mathf.Lerp(m_Size.x, m_Size.y, (float)random.NextDouble());
                float spin = (float)random.NextDouble() * 360f;
                AddQuad(vertices, uvs, triangles, ground + normal * 0.02f, normal, size, spin, random.Next(4));
                i++;
            }
            if (vertices.Count == 0)
            {
                enabled = false;
                return;
            }

            m_Mesh = new Mesh { name = $"Dirt {m_Zone.regionName}" };
            m_Mesh.SetVertices(vertices);
            m_Mesh.SetUVs(0, uvs);
            m_Mesh.SetTriangles(triangles, 0);
            m_Mesh.RecalculateNormals();
            m_Mesh.RecalculateBounds();

            m_Instance = new Material(m_Material);
            m_Instance.SetTexture(BaseMapId, Atlas());
            gameObject.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = gameObject.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = m_Instance;
            m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
        }

        // The ground under a point, but not water, roofs or props: only near-flat ground close to the spawn height.
        static bool FindGround(Vector3 point, out Vector3 ground, out Vector3 normal)
        {
            ground = point;
            normal = Vector3.up;
            var hits = Physics.RaycastAll(point + Vector3.up * 1.5f, Vector3.down, 3.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            bool found = false;
            foreach (var hit in hits)
            {
                if (hit.collider.GetComponentInParent<WaterVolume>() != null)
                    return false;
                if (hit.collider.isTrigger || hit.collider.attachedRigidbody != null || hit.distance >= best)
                    continue;
                best = hit.distance;
                ground = hit.point;
                normal = hit.normal;
                found = true;
            }
            return found && normal.y > 0.9f && ground.y < point.y + 0.4f;
        }

        void AddQuad(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, Vector3 centre, Vector3 normal, float size, float spin, int cell)
        {
            Vector3 right = Vector3.Cross(normal, Vector3.forward).normalized;
            if (right.sqrMagnitude < 1e-4f)
                right = Vector3.right;
            right = Quaternion.AngleAxis(spin, normal) * right;
            Vector3 forward = Vector3.Cross(right, normal);
            float h = size * 0.5f;
            int start = vertices.Count;
            vertices.Add(transform.InverseTransformPoint(centre + (-right - forward) * h));
            vertices.Add(transform.InverseTransformPoint(centre + (-right + forward) * h));
            vertices.Add(transform.InverseTransformPoint(centre + (right + forward) * h));
            vertices.Add(transform.InverseTransformPoint(centre + (right - forward) * h));
            Vector2 o = new Vector2(cell % 2, cell / 2) * 0.5f;
            uvs.Add(o + new Vector2(0.01f, 0.01f));
            uvs.Add(o + new Vector2(0.01f, 0.49f));
            uvs.Add(o + new Vector2(0.49f, 0.49f));
            uvs.Add(o + new Vector2(0.49f, 0.01f));
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        void OnDestroy()
        {
            if (m_Mesh != null)
                Destroy(m_Mesh);
            if (m_Instance != null)
                Destroy(m_Instance);
        }

        /// <summary>A 2×2 atlas made once: stain, dead leaves, dust and grime, with soft edges.</summary>
        static Texture2D Atlas()
        {
            if (s_Atlas != null)
                return s_Atlas;
            const int size = 256, cell = size / 2;
            var pixels = new Color32[size * size];
            var random = new System.Random(11);
            for (int c = 0; c < 4; c++)
            {
                int ox = (c % 2) * cell, oy = (c / 2) * cell;
                float seed = c * 17.3f;
                var leaves = new List<Vector4>();
                if (c == 1)
                    for (int k = 0; k < 9; k++)
                        leaves.Add(new Vector4((float)random.NextDouble() * 0.6f + 0.2f, (float)random.NextDouble() * 0.6f + 0.2f,
                            (float)random.NextDouble() * Mathf.PI, (float)random.NextDouble() * 0.5f + 0.75f));
                for (int y = 0; y < cell; y++)
                    for (int x = 0; x < cell; x++)
                    {
                        float u = (x + 0.5f) / cell, v = (y + 0.5f) / cell;
                        float du = u - 0.5f, dv = v - 0.5f;
                        float dist = Mathf.Sqrt(du * du + dv * dv) * 2f;
                        float noise = Mathf.PerlinNoise(u * 4f + seed, v * 4f + seed);
                        float fine = Mathf.PerlinNoise(u * 14f + seed, v * 14f - seed);
                        Color col;
                        float alpha;
                        switch (c)
                        {
                            case 0: // dark stain with a ragged edge
                                alpha = Mathf.Clamp01((0.85f - dist + (noise - 0.5f) * 0.6f) * 4f) * (0.75f + fine * 0.25f);
                                col = Color.Lerp(new Color(0.16f, 0.12f, 0.08f), new Color(0.25f, 0.2f, 0.14f), fine);
                                break;
                            case 1: // dead leaves
                                alpha = 0f;
                                col = new Color(0.45f, 0.3f, 0.12f);
                                foreach (var leaf in leaves)
                                {
                                    float lx = u - leaf.x, ly = v - leaf.y;
                                    float cs = Mathf.Cos(leaf.z), sn = Mathf.Sin(leaf.z);
                                    float ax = (lx * cs - ly * sn) / (0.09f * leaf.w), ay = (lx * sn + ly * cs) / (0.045f * leaf.w);
                                    float shape = 1f - (ax * ax + ay * ay);
                                    if (shape > 0f && shape * 6f > alpha)
                                    {
                                        alpha = Mathf.Clamp01(shape * 6f);
                                        col = Color.Lerp(new Color(0.42f, 0.24f, 0.08f), new Color(0.6f, 0.42f, 0.16f), leaf.w - 0.75f + fine * 0.5f);
                                    }
                                }
                                break;
                            case 2: // soft dust
                                alpha = Mathf.Clamp01(1f - dist) * (0.35f + noise * 0.45f);
                                col = new Color(0.55f, 0.5f, 0.42f);
                                break;
                            default: // grime with specks
                                alpha = Mathf.Clamp01((0.8f - dist + (noise - 0.5f) * 0.5f) * 3f) * (fine > 0.62f ? 0.95f : 0.5f);
                                col = Color.Lerp(new Color(0.12f, 0.12f, 0.12f), new Color(0.22f, 0.2f, 0.18f), noise);
                                break;
                        }
                        col.a = alpha;
                        pixels[(oy + y) * size + ox + x] = col;
                    }
            }
            s_Atlas = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Zone Dirt Atlas",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            s_Atlas.SetPixels32(pixels);
            s_Atlas.Apply(true, true);
            return s_Atlas;
        }
    }
}
