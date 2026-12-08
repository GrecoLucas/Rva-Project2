using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArcaneRestoration.World
{
    sealed class LawnBlooms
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

        readonly Transform m_Parent;
        readonly List<BloomItem> m_Blooms = new List<BloomItem>();

        public LawnBlooms(Transform parent) => m_Parent = parent;

        public void Add(Vector3 position, float threshold, bool isFlower)
        {
            EnsureBloomMaterials();
            int index = m_Blooms.Count;
            Transform root = isFlower ? CreateFlower(position, index) : CreateGrassTuft(position, index);
            root.localScale = Vector3.zero;
            root.gameObject.SetActive(false);

            m_Blooms.Add(new BloomItem
            {
                root = root,
                threshold = threshold,
                targetScale = isFlower ? Random.Range(0.85f, 1.35f) : Random.Range(0.8f, 1.25f),
                swayPhase = Random.Range(0f, Mathf.PI * 2f)
            });
        }

        public void Update(float progress)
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

        Transform CreateFlower(Vector3 worldPos, int index)
        {
            var go = new GameObject("Flower_" + index);
            go.transform.SetParent(m_Parent, true);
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
            go.transform.SetParent(m_Parent, true);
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
            {
                col.enabled = false;
                Object.Destroy(col);
            }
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
