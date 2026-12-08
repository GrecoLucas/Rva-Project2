using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneRestoration.World
{
    [DisallowMultipleComponent]
    public class TrashBirdManager : MonoBehaviour
    {
        [Tooltip("Number of birds spawned per zone.")]
        [SerializeField, Range(0, 8)] int m_BirdsPerZone = 3;

        readonly List<TrashBird> m_Birds = new List<TrashBird>();
        bool m_Spawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureInScene()
        {
            if (FindAnyObjectByType<CleanableZone>() == null)
                return;
            if (FindAnyObjectByType<TrashBirdManager>(FindObjectsInactive.Include) != null)
                return;

            var go = new GameObject("Trash Bird Manager");
            go.AddComponent<TrashBirdManager>();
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
            if (m_Spawned || m_BirdsPerZone <= 0)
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
            WasteItem[] items = zone.GetComponentsInChildren<WasteItem>(false);
            if (items.Length == 0)
                return;

            for (int i = 0; i < m_BirdsPerZone; i++)
            {
                WasteItem anchor = items[i % items.Length];
                BirdKind kind = (i + zoneIndex) % 3 == 0 ? BirdKind.Crow : BirdKind.Pigeon;
                float t = m_BirdsPerZone <= 1 ? 0.5f : (float)i / (m_BirdsPerZone - 1);
                float threshold = Mathf.Lerp(0.18f, 0.92f, t);

                Vector3 anchorPos = anchor.transform.position;
                Vector3 outward = new Vector3(anchorPos.x, 0f, anchorPos.z);
                if (outward.sqrMagnitude < 0.25f)
                    outward = Vector3.forward;
                outward.Normalize();

                Vector3 arrivalDir = Quaternion.Euler(0f, Random.Range(-55f, 55f), 0f) * outward;
                float horizDist = Random.Range(9f, 16f);
                float startHeight = Random.Range(5.5f, 9.5f);
                Vector3 startPos = anchorPos + arrivalDir * horizDist + Vector3.up * startHeight;

                var go = new GameObject($"{kind}_{zone.regionName}_{i + 1}");
                go.transform.SetParent(transform, false);
                go.transform.position = startPos;
                Vector3 toTarget = anchorPos - startPos;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f)
                    go.transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);

                float delay = i * Random.Range(0.25f, 0.55f) + zoneIndex * 0.15f;
                var bird = go.AddComponent<TrashBird>();
                bird.Init(kind, zone, items, threshold, delay);
                m_Birds.Add(bird);
            }
        }
    }
}
