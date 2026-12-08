using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class RatManager : MonoBehaviour
    {
        [Tooltip("Number of rats spawned per zone.")]
        [SerializeField, Range(0, 8)] int m_RatsPerZone = 2;
        [Tooltip("Zone cleanliness (0-1) at which the zone's rats flee and disappear.")]
        [SerializeField, Range(0.1f, 1f)] float m_FleeThreshold = 0.5f;
        [Tooltip("Distance at which the player startles a rat.")]
        [SerializeField] float m_ScareDistance = 2.5f;

        readonly List<Rat> m_Rats = new List<Rat>();
        bool m_Spawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureInScene()
        {
            if (FindAnyObjectByType<CleanableZone>() == null)
                return;
            if (FindAnyObjectByType<RatManager>(FindObjectsInactive.Include) != null)
                return;

            var go = new GameObject("Rat Manager");
            go.AddComponent<RatManager>();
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
            if (m_Spawned || m_RatsPerZone <= 0)
                return;
            m_Spawned = true;
            StartCoroutine(SpawnAfterTrash());
        }

        System.Collections.IEnumerator SpawnAfterTrash()
        {
            yield return null;
            SewerDrain.EnsureInScene();
            CleanableZone[] zones = FindObjectsByType<CleanableZone>(FindObjectsInactive.Exclude);
            for (int z = 0; z < zones.Length; z++)
                SpawnForZone(zones[z]);
        }

        void SpawnForZone(CleanableZone zone)
        {
            WasteItem[] items = zone.GetComponentsInChildren<WasteItem>(false);
            if (items.Length == 0)
                return;

            for (int i = 0; i < m_RatsPerZone; i++)
            {
                WasteItem anchor = items[i % items.Length];
                Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(0.5f, 1.4f);
                Vector3 rawPos = anchor.transform.position + new Vector3(offset.x, 0f, offset.y);

                if (!NavMesh.SamplePosition(rawPos, out NavMeshHit hit, 4f, NavMesh.AllAreas) &&
                    !NavMesh.SamplePosition(rawPos, out hit, 8f, NavMesh.AllAreas))
                    continue;

                var go = new GameObject($"Rat_{zone.regionName}_{i + 1}");
                go.transform.SetParent(transform, false);
                go.transform.position = hit.position;
                go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                var rat = go.AddComponent<Rat>();
                if (!SewerDrain.TryFindReachable(go.GetComponent<NavMeshAgent>(), out var sewer))
                {
                    Destroy(go);
                    continue;
                }
                rat.Init(zone, items, m_FleeThreshold, m_ScareDistance, sewer);
                m_Rats.Add(rat);
            }
        }
    }
}
