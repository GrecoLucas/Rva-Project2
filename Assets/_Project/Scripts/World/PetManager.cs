using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class PetManager : MonoBehaviour
    {
        [Tooltip("Zone cleanliness (0-1) at which cats and dogs appear in that zone.")]
        [SerializeField, Range(0.25f, 1f)] float m_AppearThreshold = 0.75f;
        [Tooltip("Number of pets per zone (alternates between cats and dogs).")]
        [SerializeField, Range(0, 4)] int m_PetsPerZone = 2;

        readonly List<Pet> m_Pets = new List<Pet>();

        public IReadOnlyList<Pet> pets => m_Pets;
        bool m_Spawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void EnsureInScene()
        {
            if (FindAnyObjectByType<CleanableZone>() == null)
                return;
            if (FindAnyObjectByType<PetManager>(FindObjectsInactive.Include) != null)
                return;

            var go = new GameObject("Pet Manager");
            go.AddComponent<PetManager>();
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
            if (m_Spawned || m_PetsPerZone <= 0)
                return;
            m_Spawned = true;
            StartCoroutine(SpawnNextFrame());
        }

        IEnumerator SpawnNextFrame()
        {
            yield return null;

            CleanableZone[] zones = FindObjectsByType<CleanableZone>(FindObjectsInactive.Exclude);
            for (int z = 0; z < zones.Length; z++)
                SpawnForZone(zones[z], z);
        }

        void SpawnForZone(CleanableZone zone, int zoneIndex)
        {
            Vector3 zoneCenter = ComputeZoneCenter(zone);
            Vector3 gatherPoint = Vector3.zero;

            for (int i = 0; i < m_PetsPerZone; i++)
            {
                PetKind kind = (i + zoneIndex) % 2 == 0 ? PetKind.Cat : PetKind.Dog;
                Vector2 offset = Random.insideUnitCircle * 4f;
                Vector3 rawPos = zoneCenter + new Vector3(offset.x, 0f, offset.y);

                if (!NavMesh.SamplePosition(rawPos, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                    continue;

                var go = new GameObject($"{kind}_{zone.regionName}_{i + 1}");
                go.transform.SetParent(transform, false);
                go.transform.position = hit.position;
                go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                var pet = go.AddComponent<Pet>();
                pet.Init(kind, zone, zoneCenter, gatherPoint, m_AppearThreshold);
                m_Pets.Add(pet);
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
    }
}
