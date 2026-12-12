using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArcaneRestoration.World
{
    public class GraffitiSurface : MonoBehaviour
    {
        // Washing: reach of the jet (graffiti units, with a minimum in metres), speed, and how much has to be washed
        // by hand before the last specks come off by themselves.
        const float k_WashRadius = .45f;
        const float k_MinWashRadiusMetres = .3f;
        const float k_WashSpeed = 2.5f;
        const float k_CleanEnough = .85f;

        readonly List<Vector2> m_Starts = new List<Vector2>();
        readonly List<Vector2> m_Ends = new List<Vector2>();
        readonly List<float> m_Widths = new List<float>();
        readonly List<int> m_Layers = new List<int>();
        readonly List<float> m_Depths = new List<float>();
        Mesh m_Mesh;
        Vector3[] m_Vertices;
        MeshRenderer m_Renderer;
        readonly List<float> m_Dirt = new List<float>();
        CleanableZone m_Zone;
        Material[] m_Paints;
        Transform m_Surface;

        public bool IsOnSurface(Collider collider) => m_Surface != null && collider.transform == m_Surface;
        public float progress { get; private set; }

        public bool Build(CleanableZone zone, Vector3 position, Vector3 normal, int variant, Transform surface, float scale, Collider paintGeometry)
        {
            m_Zone = zone;
            m_Surface = surface;
            transform.SetPositionAndRotation(position + normal * 0.018f,
                Quaternion.LookRotation(normal, Vector3.up));
            transform.localScale = Vector3.one * scale;
            DrawDesign(variant);
            int originalStrokes = m_Starts.Count;
            if (paintGeometry != null)
                FitStrokes(paintGeometry, normal);
            else
                for (int i = 0; i < m_Starts.Count; i++)
                    m_Depths.Add(0f);
            if (m_Starts.Count < 12 || m_Starts.Count < originalStrokes * .95f)
                return false;
            BuildPaintMesh();
            var collider = gameObject.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.center = new Vector3(0f, -0.17f, 0f);
            collider.size = new Vector3(2.3f, 1.25f, .34f);
            zone.RegisterGraffiti(this);
            return true;
        }

        void DrawDesign(int variant)
        {
            Color32[] palette = {
                new Color32(131, 98, 102, 255), new Color32(85, 111, 130, 255),
                new Color32(148, 120, 87, 255), new Color32(86, 126, 111, 255),
                new Color32(116, 100, 133, 255)
            };
            Color fill = palette[variant % palette.Length];
            Color highlight = Color.Lerp(fill, Color.white, .4f);
            var random = new System.Random(179 + variant);

            switch (variant % 5)
            {
                case 0:
                    PaintPath(.07f, -.55f,-.2f, -.65f,.06f, -.60f,.37f, -.29f,.22f, .29f,.22f, .60f,.37f, .65f,.06f, .55f,-.2f, .3f,-.37f, -.3f,-.37f, -.55f,-.2f);
                    PaintPath(.045f, -.39f,.04f, -.24f,.09f, -.12f,.01f);
                    PaintPath(.045f, .12f,.01f, .24f,.09f, .39f,.04f);
                    PaintPath(.05f, -.08f,-.09f, 0f,-.15f, .08f,-.09f);
                    PaintPath(.035f, 0f,-.15f, 0f,-.24f, -.15f,-.28f);
                    PaintPath(.035f, 0f,-.24f, .15f,-.28f);
                    PaintPath(.035f, -.28f,-.16f, -.9f,-.1f);
                    PaintPath(.035f, -.3f,-.24f, -.85f,-.33f);
                    PaintPath(.035f, .28f,-.16f, .9f,-.1f);
                    PaintPath(.035f, .3f,-.24f, .85f,-.33f);
                    break;
                case 1:
                    PaintPath(.08f, -.7f,-.32f, -.6f,-.02f, -.38f,.12f, -.1f,.12f, .15f,.29f, .39f,.26f, .48f,.13f, .72f,.06f, .48f,-.03f, .33f,-.26f, .05f,-.37f, -.36f,-.34f, -.7f,-.32f);
                    PaintPath(.055f, -.52f,-.13f, -.21f,-.04f, .06f,-.12f, -.13f,-.26f, -.36f,-.25f);
                    PaintPath(.035f, .25f,.14f, .29f,.14f);
                    PaintPath(.04f, -.7f,-.32f, -.93f,-.21f, -.79f,-.42f, -.48f,-.35f);
                    PaintPath(.035f, -.06f,-.37f, -.12f,-.53f, .08f,-.53f);
                    break;
                case 2:
                    PaintPath(.065f, 0f,-.09f, -.26f,.02f, -.36f,.25f, -.22f,.33f, -.05f,.24f, 0f,-.09f);
                    PaintPath(.065f, 0f,-.09f, .05f,.24f, .22f,.33f, .36f,.25f, .26f,.02f, 0f,-.09f);
                    PaintPath(.065f, 0f,-.09f, .3f,-.02f, .46f,-.14f, .38f,-.32f, .16f,-.29f, 0f,-.09f);
                    PaintPath(.065f, 0f,-.09f, -.3f,-.02f, -.46f,-.14f, -.38f,-.32f, -.16f,-.29f, 0f,-.09f);
                    PaintPath(.065f, 0f,-.09f, .16f,-.29f, .13f,-.46f, -.08f,-.47f, -.16f,-.29f, 0f,-.09f);
                    PaintPath(.045f, .06f,-.32f, .22f,-.57f, .51f,-.51f, .65f,-.36f, .38f,-.37f, .22f,-.57f);
                    break;
                case 3:
                    PaintPath(.075f, -.7f,-.02f, -.37f,.2f, .03f,.25f, .39f,.08f, .62f,-.04f, .93f,.21f, .9f,-.36f, .62f,-.13f, .33f,-.34f, -.06f,-.39f, -.46f,-.23f, -.7f,-.02f);
                    PaintPath(.04f, -.43f,-.01f, -.39f,-.01f);
                    PaintPath(.045f, -.1f,.23f, .08f,.39f, .3f,.14f);
                    PaintPath(.04f, .16f,.12f, .05f,-.04f, .13f,-.23f);
                    PaintPath(.035f, -.82f,.24f, -.78f,.29f, -.72f,.25f, -.77f,.20f, -.82f,.24f);
                    break;
                default:
                    PaintPath(.055f, 0f,.2f, -.34f,.35f, -.66f,.27f, -.76f,.06f, -.57f,-.09f, -.12f,-.16f, -.48f,-.2f, -.57f,-.41f, -.39f,-.51f, -.08f,-.32f, 0f,.2f);
                    PaintPath(.055f, 0f,.2f, .34f,.35f, .66f,.27f, .76f,.06f, .57f,-.09f, .12f,-.16f, .48f,-.2f, .57f,-.41f, .39f,-.51f, .08f,-.32f, 0f,.2f);
                    PaintPath(.07f, 0f,.24f, 0f,-.39f);
                    PaintPath(.03f, -.04f,.2f, -.15f,.37f, -.25f,.36f);
                    PaintPath(.03f, .04f,.2f, .15f,.37f, .25f,.36f);
                    PaintPath(.03f, -.18f,.12f, -.45f,.13f, -.57f,.05f);
                    PaintPath(.03f, .18f,.12f, .45f,.13f, .57f,.05f);
                    break;
            }

            int mainCount = m_Starts.Count;
            for (int i = 0; i < 90; i++)
            {
                int stroke = random.Next(mainCount);
                Vector2 dot = m_Starts[stroke] + new Vector2(
                    (float)(random.NextDouble() - .5) * .19f,
                    (float)(random.NextDouble() - .5) * .23f);
                AddStroke(dot, dot + new Vector2(.012f, -.008f),
                    .009f + (float)random.NextDouble() * .02f, 1);
            }
            for (int i = 0; i < 5; i++)
            {
                Vector2 top = m_Ends[random.Next(mainCount)];
                if (top.y > .10f)
                    continue;
                AddStroke(top, top + new Vector2(.008f, -.07f - (float)random.NextDouble() * .13f), .023f, 1);
            }

            var shader = Shader.Find("Arcane Restoration/City Lit");
            m_Paints = new Material[3];
            Color neutral = new Color(.50f, .50f, .50f);
            Color[] colours = {
                Color.Lerp(new Color(.17f, .17f, .17f), fill, .15f),
                Color.Lerp(neutral, fill, .40f),
                Color.Lerp(new Color(.70f, .70f, .70f), highlight, .25f)
            };
            for (int i = 0; i < colours.Length; i++)
            {
                m_Paints[i] = new Material(shader) { color = colours[i] };

            }
        }

        void PaintPath(float width, params float[] coordinates)
        {
            if (coordinates.Length > 6)
            {
                var curve = new List<float>();
                int count = coordinates.Length / 2;
                for (int point = 0; point < count - 1; point++)
                {
                    Vector2 a = ReadPoint(coordinates, Mathf.Max(0, point - 1));
                    Vector2 b = ReadPoint(coordinates, point);
                    Vector2 c = ReadPoint(coordinates, point + 1);
                    Vector2 d = ReadPoint(coordinates, Mathf.Min(count - 1, point + 2));
                    for (int sample = 0; sample < 5; sample++)
                    {
                        float t = sample / 5f;
                        Vector2 position = .5f * ((2f * b) + (-a + c) * t
                            + (2f * a - 5f * b + 4f * c - d) * t * t
                            + (-a + 3f * b - 3f * c + d) * t * t * t);
                        curve.Add(position.x);
                        curve.Add(position.y);
                    }
                }
                curve.Add(coordinates[coordinates.Length - 2]);
                curve.Add(coordinates[coordinates.Length - 1]);
                coordinates = curve.ToArray();
            }
            for (int i = 2; i < coordinates.Length; i += 2)
            {
                var a = new Vector2(-coordinates[i - 2], coordinates[i - 1]);
                var b = new Vector2(-coordinates[i], coordinates[i + 1]);
                int pieces = Mathf.CeilToInt(Vector2.Distance(a, b) / .12f);
                for (int piece = 0; piece < pieces; piece++)
                {
                    Vector2 start = Vector2.Lerp(a, b, (float)piece / pieces);
                    Vector2 end = Vector2.Lerp(a, b, (float)(piece + 1) / pieces);
                    AddStroke(start, end, width + .045f, 0);
                    AddStroke(start, end, width, 1);
                    if (width >= .12f && i % 4 == 2)
                    {
                        Vector2 glint = Vector2.up * (width * .20f);
                        AddStroke(start + glint, end + glint, .022f, 2);
                    }
                }
            }
        }

        static Vector2 ReadPoint(float[] coordinates, int point)
        {
            return new Vector2(coordinates[point * 2], coordinates[point * 2 + 1]);
        }

        void AddStroke(Vector2 a, Vector2 b, float width, int layer)
        {
            m_Starts.Add(a);
            m_Ends.Add(b);
            m_Widths.Add(width * 1.15f);
            m_Layers.Add(layer);
            m_Dirt.Add(1f);
        }

        void FitStrokes(Collider surface, Vector3 normal)
        {
            for (int i = m_Starts.Count - 1; i >= 0; i--)
            {
                Vector3 a = transform.TransformPoint(m_Starts[i]);
                Vector3 b = transform.TransformPoint(m_Ends[i]);
                var firstRay = new Ray(a + normal * .1f, -normal);
                var secondRay = new Ray(b + normal * .1f, -normal);
                if (!surface.Raycast(firstRay, out var first, .22f)
                    || !surface.Raycast(secondRay, out var second, .22f)
                    || Vector3.Dot(first.normal, normal) < .85f
                    || Vector3.Dot(second.normal, normal) < .85f
                    || Mathf.Abs(first.distance - second.distance) > .008f)
                {
                    m_Starts.RemoveAt(i);
                    m_Ends.RemoveAt(i);
                    m_Widths.RemoveAt(i);
                    m_Layers.RemoveAt(i);
                    m_Dirt.RemoveAt(i);
                    continue;
                }

                float depth = (.108f - Mathf.Min(first.distance, second.distance)) / transform.lossyScale.z;
                m_Depths.Add(depth);
            }
            m_Depths.Reverse();
        }

        void BuildPaintMesh()
        {
            int count = m_Starts.Count;
            m_Vertices = new Vector3[count * 4];
            var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };
            for (int i = 0; i < count; i++)
            {
                UpdateStroke(i);
                int v = i * 4;
                var layerTriangles = triangles[m_Layers[i]];
                layerTriangles.Add(v);
                layerTriangles.Add(v + 1);
                layerTriangles.Add(v + 2);
                layerTriangles.Add(v);
                layerTriangles.Add(v + 2);
                layerTriangles.Add(v + 3);
                layerTriangles.Add(v);
                layerTriangles.Add(v + 2);
                layerTriangles.Add(v + 1);
                layerTriangles.Add(v);
                layerTriangles.Add(v + 3);
                layerTriangles.Add(v + 2);
            }
            m_Mesh = new Mesh { name = "Washable spray paint" };
            m_Mesh.MarkDynamic();
            m_Mesh.vertices = m_Vertices;
            var normals = new Vector3[m_Vertices.Length];
            for (int i = 0; i < normals.Length; i++)
                normals[i] = Vector3.forward;
            m_Mesh.normals = normals;
            m_Mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++)
                m_Mesh.SetTriangles(triangles[i], i, false);
            m_Mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = gameObject.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterials = m_Paints;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
        }

        void UpdateStroke(int i)
        {
            Vector2 a = m_Starts[i], b = m_Ends[i];
            Vector2 axis = (b - a).normalized;
            Vector2 side = new Vector2(-axis.y, axis.x) * (0.5f * m_Widths[i] * m_Dirt[i]);
            float taper = 0.5f * m_Widths[i] * m_Dirt[i];
            a -= axis * taper;
            b += axis * taper;
            float depth = m_Depths[i] + m_Layers[i] * .001f;
            m_Vertices[i * 4] = (Vector3)(a - side) + Vector3.forward * depth;
            m_Vertices[i * 4 + 1] = (Vector3)(b - side) + Vector3.forward * depth;
            m_Vertices[i * 4 + 2] = (Vector3)(b + side) + Vector3.forward * depth;
            m_Vertices[i * 4 + 3] = (Vector3)(a + side) + Vector3.forward * depth;
        }

        public void Wash(Vector3 point, float seconds)
        {
            if (progress >= 1f || GameFlow.state != GameState.Playing)
                return;
            float before = m_Zone.progress;
            var local = transform.InverseTransformPoint(point);
            float radius = Mathf.Max(k_WashRadius, k_MinWashRadiusMetres / Mathf.Max(.01f, transform.lossyScale.x));
            float remaining = 0f;
            for (int i = 0; i < m_Starts.Count; i++)
            {
                Vector2 center = (m_Starts[i] + m_Ends[i]) * 0.5f;
                if (Vector2.Distance(new Vector2(local.x, local.y), new Vector2(center.x, center.y)) < radius)
                    m_Dirt[i] = Mathf.Max(0f, m_Dirt[i] - seconds * k_WashSpeed);
                UpdateStroke(i);
                remaining += m_Dirt[i];
            }
            float washed = 1f - remaining / m_Starts.Count;
            float next = washed >= k_CleanEnough ? 1f : washed;
            if (next == progress)
                return;
            m_Mesh.vertices = m_Vertices;
            progress = next;
            if (progress >= 1f)
            {
                GetComponent<Collider>().enabled = false;
                m_Renderer.enabled = false;
            }
            m_Zone.ReportGraffitiProgress(before);
        }

        void OnDestroy()
        {
            if (m_Paints != null)
                foreach (var paint in m_Paints)
                    Destroy(paint);
            if (m_Mesh != null) Destroy(m_Mesh);
        }
    }
}
