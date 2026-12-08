using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class TrashSpawner : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public WasteItem prefab;
            [Min(0f)] public float weight = 1f;
            [Tooltip("Resting pose of this item (lying, standing...). A random turn around the vertical axis is added.")]
            public Vector3 restEuler;
        }

        static readonly List<TrashSpawner> s_Spawners = new List<TrashSpawner>();
        static readonly Dictionary<TrashSpawner, int> s_Shares = new Dictionary<TrashSpawner, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Spawners.Clear();
            s_Shares.Clear();
        }

        [SerializeField] List<Entry> m_Prefabs = new List<Entry>();
        [Tooltip("Parent of the spawn points. Each child is one possible place.")]
        [SerializeField] Transform m_SpawnPoints;

        /// <summary>Parent of the spawn points (each child is a place where trash can appear).</summary>
        public Transform spawnPoints => m_SpawnPoints;
        [Tooltip("Most items of the same prefab in this zone (ignored if there aren't enough kinds).")]
        [SerializeField, Min(1)] int m_MaxSameType = 3;

        CleanableZone m_Zone;
        bool m_Spawned;

        void Awake() => m_Zone = GetComponentInParent<CleanableZone>();

        void OnEnable()
        {
            s_Spawners.Add(this);
            GameFlow.GameStarted += Spawn;
        }

        void OnDisable()
        {
            s_Spawners.Remove(this);
            s_Shares.Remove(this);
            GameFlow.GameStarted -= Spawn;
        }

        public void Spawn()
        {
            if (m_Spawned)
                return;
            m_Spawned = true;

            if (s_Shares.Count == 0)
                AllocateShares();
            int share = s_Shares[this];
            int placed = GetComponentsInChildren<WasteItem>(true).Length;
            int toSpawn = Mathf.Max(0, share - placed);

            var points = new List<Transform>();
            if (m_SpawnPoints != null)
                foreach (Transform p in m_SpawnPoints)
                    points.Add(p);
            Shuffle(points);
            if (points.Count < toSpawn)
                Debug.LogWarning($"{name}: only {points.Count} spawn points for {toSpawn} items.", this);

            var perPrefab = new Dictionary<WasteItem, int>();
            int spawned = 0;
            foreach (var point in points)
            {
                if (spawned >= toSpawn)
                    break;
                var entry = Pick(perPrefab);
                if (entry == null)
                    break;
                Place(entry, point.position);
                perPrefab.TryGetValue(entry.prefab, out int n);
                perPrefab[entry.prefab] = n + 1;
                spawned++;
            }

            if (m_Zone != null)
                m_Zone.Recount();
        }

        static void AllocateShares()
        {
            int placed = 0;
            foreach (var spawner in s_Spawners)
            {
                int count = spawner.GetComponentsInChildren<WasteItem>(true).Length;
                s_Shares[spawner] = count;
                placed += count;
            }
            int remaining = Mathf.Max(0, GameSettings.trashCount - placed);
            for (int i = 0; i < remaining; i++)
            {
                TrashSpawner least = null;
                foreach (var spawner in s_Spawners)
                    if (least == null || s_Shares[spawner] < s_Shares[least])
                        least = spawner;
                if (least == null)
                    break;
                s_Shares[least]++;
            }
        }

        Entry Pick(Dictionary<WasteItem, int> perPrefab)
        {
            Entry chosen = PickWeighted(perPrefab, true);
            return chosen ?? PickWeighted(perPrefab, false);
        }

        Entry PickWeighted(Dictionary<WasteItem, int> perPrefab, bool respectCap)
        {
            float total = 0f;
            foreach (var e in m_Prefabs)
                if (Allowed(e, perPrefab, respectCap))
                    total += e.weight;
            if (total <= 0f)
                return null;
            float roll = Random.value * total;
            foreach (var e in m_Prefabs)
            {
                if (!Allowed(e, perPrefab, respectCap))
                    continue;
                roll -= e.weight;
                if (roll <= 0f)
                    return e;
            }
            return null;
        }

        bool Allowed(Entry e, Dictionary<WasteItem, int> perPrefab, bool respectCap)
        {
            if (e.prefab == null || e.weight <= 0f)
                return false;
            return !respectCap || !perPrefab.TryGetValue(e.prefab, out int n) || n < m_MaxSameType;
        }

        void Place(Entry entry, Vector3 point)
        {
            float groundY = point.y;
            var hits = Physics.RaycastAll(point + Vector3.up, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.attachedRigidbody != null || h.distance >= best)
                    continue;
                best = h.distance;
                groundY = h.point.y;
            }

            var rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Quaternion.Euler(entry.restEuler);
            var item = Instantiate(entry.prefab, new Vector3(point.x, groundY, point.z), rotation, transform);
            item.name = entry.prefab.name;

            Physics.SyncTransforms();
            float bottom = float.MaxValue;
            foreach (var c in item.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger)
                    bottom = Mathf.Min(bottom, c.bounds.min.y);
            if (bottom < float.MaxValue)
                item.transform.position += Vector3.up * (groundY - bottom + 0.005f);
            item.RecordHome();
        }

        static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        void OnDrawGizmos()
        {
            if (m_SpawnPoints == null)
                return;
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
            foreach (Transform p in m_SpawnPoints)
                Gizmos.DrawWireSphere(p.position + Vector3.up * 0.15f, 0.15f);
        }
    }
}
