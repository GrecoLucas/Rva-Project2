using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneRestoration.World
{
    public readonly struct SurfacePatch
    {
        public readonly Vector3 origin;
        public readonly Vector3 axisU;
        public readonly Vector3 axisV;
        public readonly Vector3 normal;
        public readonly float halfU;
        public readonly float halfV;

        public SurfacePatch(Vector3 origin, Vector3 axisU, float halfU, Vector3 axisV, float halfV, Vector3 normal)
        {
            this.origin = origin;
            this.axisU = axisU.normalized;
            this.halfU = halfU;
            this.axisV = axisV.normalized;
            this.halfV = halfV;
            this.normal = normal.normalized;
        }

        public void EvaluateWorld(Transform prop, float u, float v, out Vector3 worldPos, out Vector3 worldNormal)
        {
            Vector3 localPos = origin + axisU * u + axisV * v + normal * 0.005f;
            worldPos = prop.TransformPoint(localPos);
            worldNormal = prop.TransformDirection(normal).normalized;
        }
    }

    [DisallowMultipleComponent]
    public class CockroachManager : MonoBehaviour
    {
        enum PropKind { None, Bench, Slide, Swing, MarketStall, BusShelter, StreetLamp }

        struct PropEntry
        {
            public Transform transform;
            public PropKind kind;
            public bool isLamp;
        }

        static readonly SurfacePatch[] k_BenchPatches =
        {
            new SurfacePatch(new Vector3(0f, 0.472f, -0.03f), Vector3.right, 0.82f, Vector3.forward, 0.17f, Vector3.up),
        };

        static readonly SurfacePatch[] k_SlidePatches =
        {
            new SurfacePatch(new Vector3(0f, 0.805f, -0.595f), Vector3.right, 0.24f, new Vector3(0f, -0.6155f, -0.7882f), 1.02f, new Vector3(0f, 0.7882f, -0.6155f)),
            new SurfacePatch(new Vector3(0f, 1.542f, 0.65f), Vector3.right, 0.38f, Vector3.forward, 0.35f, Vector3.up),
        };

        static readonly SurfacePatch[] k_SwingPatches =
        {
            new SurfacePatch(new Vector3(-0.70f, 0.542f, 0f), Vector3.right, 0.21f, Vector3.forward, 0.08f, Vector3.up),
            new SurfacePatch(new Vector3(0.70f, 0.542f, 0f), Vector3.right, 0.21f, Vector3.forward, 0.08f, Vector3.up),
        };

        static readonly SurfacePatch[] k_MarketStallPatches =
        {
            new SurfacePatch(new Vector3(0f, 1.012f, -0.62f), Vector3.right, 1.42f, Vector3.forward, 0.18f, Vector3.up),
            new SurfacePatch(new Vector3(0f, 0.55f, -0.802f), Vector3.right, 1.38f, Vector3.up, 0.34f, Vector3.back),
        };

        static readonly SurfacePatch[] k_BusShelterPatches =
        {
            new SurfacePatch(new Vector3(-0.33f, 0.512f, 0.45f), Vector3.right, 1.12f, Vector3.forward, 0.17f, Vector3.up),
            new SurfacePatch(new Vector3(-0.32f, 1.22f, 0.720f), Vector3.right, 1.75f, Vector3.up, 0.55f, Vector3.back),
        };

        static readonly SurfacePatch[] k_StreetLampPatches =
        {
            new SurfacePatch(new Vector3(0.102f, 1.72f, 0f), Vector3.forward, 0.075f, Vector3.up, 0.50f, Vector3.right),
            new SurfacePatch(new Vector3(-0.102f, 1.72f, 0f), Vector3.back, 0.075f, Vector3.up, 0.50f, Vector3.left),
            new SurfacePatch(new Vector3(0f, 1.72f, 0.102f), Vector3.left, 0.075f, Vector3.up, 0.50f, Vector3.forward),
            new SurfacePatch(new Vector3(0f, 1.72f, -0.102f), Vector3.right, 0.075f, Vector3.up, 0.50f, Vector3.back),
        };

        [Tooltip("Cockroaches spawned per matching prop.")]
        [SerializeField, Range(1, 6)] int m_PerProp = 2;
        [Tooltip("Maximum cockroaches per zone so performance stays high on Quest.")]
        [SerializeField, Range(4, 30)] int m_MaxPerZone = 14;

        readonly List<Cockroach> m_Cockroaches = new List<Cockroach>();
        bool m_Spawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void EnsureInScene()
        {
            if (FindAnyObjectByType<CleanableZone>() == null)
                return;
            if (FindAnyObjectByType<CockroachManager>(FindObjectsInactive.Include) != null)
                return;

            var go = new GameObject("Cockroach Manager");
            go.AddComponent<CockroachManager>();
        }

        void OnEnable() => GameFlow.GameStarted += Spawn;

        void OnDisable() => GameFlow.GameStarted -= Spawn;

        void Start()
        {
            if (GameFlow.state == GameState.Playing)
                Spawn();
        }

        public void Spawn()
        {
            if (m_Spawned)
                return;
            m_Spawned = true;
            StartCoroutine(SpawnNextFrame());
        }

        IEnumerator SpawnNextFrame()
        {
            yield return null;

            CleanableZone[] zones = FindObjectsByType<CleanableZone>(FindObjectsInactive.Exclude);
            if (zones.Length == 0)
                yield break;

            var zoneCenters = new Vector3[zones.Length];
            var byZone = new Dictionary<CleanableZone, List<PropEntry>>();
            for (int i = 0; i < zones.Length; i++)
            {
                zoneCenters[i] = ComputeZoneCenter(zones[i]);
                byZone[zones[i]] = new List<PropEntry>();
            }

            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                PropKind kind = ClassifyProp(t.name);
                if (kind == PropKind.None)
                    continue;
                if (t.parent != null && ClassifyProp(t.parent.name) != PropKind.None)
                    continue;
                if (t.GetComponentInParent<WasteItem>() != null || t.GetComponentInParent<RecyclingBin>() != null)
                    continue;

                CleanableZone owner = t.GetComponentInParent<CleanableZone>();
                if (owner == null)
                    owner = NearestZone(t.position, zones, zoneCenters);

                if (owner != null && byZone.TryGetValue(owner, out var list))
                {
                    list.Add(new PropEntry
                    {
                        transform = t,
                        kind = kind,
                        isLamp = kind == PropKind.StreetLamp
                    });
                }
            }

            foreach (var pair in byZone)
                SpawnForZone(pair.Key, pair.Value);
        }

        void SpawnForZone(CleanableZone zone, List<PropEntry> props)
        {
            if (props.Count == 0)
                return;

            var priorityProps = new List<PropEntry>();
            var lampProps = new List<PropEntry>();
            for (int i = 0; i < props.Count; i++)
            {
                if (props[i].isLamp)
                    lampProps.Add(props[i]);
                else
                    priorityProps.Add(props[i]);
            }

            Shuffle(priorityProps);
            Shuffle(lampProps);
            priorityProps.AddRange(lampProps);

            int targetTotal = Mathf.Min(m_MaxPerZone, priorityProps.Count * m_PerProp);
            int spawned = 0;

            for (int p = 0; p < priorityProps.Count && spawned < targetTotal; p++)
            {
                PropEntry entry = priorityProps[p];
                SurfacePatch[] patches = GetPatches(entry.kind);
                if (patches == null || patches.Length == 0)
                    continue;

                var surfaces = FindWalkingSurfaces(entry.transform);
                if (surfaces.Length == 0)
                    continue;
                Physics.SyncTransforms();

                for (int k = 0; k < m_PerProp && spawned < targetTotal; k++)
                {
                    SurfacePatch patch = patches[k % patches.Length];
                    float t = targetTotal <= 1 ? 0.5f : (float)spawned / (targetTotal - 1);
                    float threshold = Mathf.Lerp(0.15f, 0.90f, t);

                    var go = new GameObject($"Cockroach_{zone.regionName}_{spawned + 1}");
                    go.transform.SetParent(transform, false);

                    var roach = go.AddComponent<Cockroach>();
                    roach.Init(zone, entry.transform, patch, threshold, surfaces);
                    m_Cockroaches.Add(roach);
                    spawned++;
                }
            }
        }

        static MeshCollider[] FindWalkingSurfaces(Transform prop)
        {
            var surfaces = new List<MeshCollider>(prop.GetComponentsInChildren<MeshCollider>());
            foreach (var mesh in prop.GetComponentsInChildren<MeshFilter>())
            {
                if (mesh.sharedMesh == null || mesh.TryGetComponent(out MeshCollider existing))
                    continue;
                var renderer = mesh.GetComponent<Renderer>();
                if (renderer == null || renderer.isPartOfStaticBatch)
                    continue;
                var collider = mesh.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh.sharedMesh;
                surfaces.Add(collider);
            }
            return surfaces.ToArray();
        }

        static SurfacePatch[] GetPatches(PropKind kind) => kind switch
        {
            PropKind.Bench => k_BenchPatches,
            PropKind.Slide => k_SlidePatches,
            PropKind.Swing => k_SwingPatches,
            PropKind.MarketStall => k_MarketStallPatches,
            PropKind.BusShelter => k_BusShelterPatches,
            PropKind.StreetLamp => k_StreetLampPatches,
            _ => null,
        };

        static PropKind ClassifyProp(string objName)
        {
            if (string.IsNullOrEmpty(objName))
                return PropKind.None;
            if (objName.IndexOf("Bench", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return PropKind.Bench;
            if (objName.IndexOf("Playground_Slide", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return PropKind.Slide;
            if (objName.IndexOf("Playground_Swing", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return PropKind.Swing;
            if (objName.IndexOf("Market_Stall", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return PropKind.MarketStall;
            if (objName.IndexOf("Bus_Shelter", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return PropKind.BusShelter;
            if (objName.IndexOf("light-curved", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                objName.IndexOf("light-square", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return PropKind.StreetLamp;
            return PropKind.None;
        }

        static void Shuffle(List<PropEntry> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static Vector3 ComputeZoneCenter(CleanableZone zone)
        {
            WasteItem[] items = zone.GetComponentsInChildren<WasteItem>(true);
            if (items.Length > 0)
            {
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < items.Length; i++)
                    sum += items[i].transform.position;
                return sum / items.Length;
            }
            return zone.transform.position;
        }

        static CleanableZone NearestZone(Vector3 pos, CleanableZone[] zones, Vector3[] centers)
        {
            CleanableZone best = zones[0];
            float bestDist = float.MaxValue;
            for (int i = 0; i < zones.Length; i++)
            {
                float d = (pos - centers[i]).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = zones[i];
                }
            }
            return best;
        }
    }
}
