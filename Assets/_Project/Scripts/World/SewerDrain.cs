using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.World
{
    public class SewerDrain : MonoBehaviour
    {
        static readonly List<SewerDrain> s_Drains = new List<SewerDrain>();
        Material m_Material;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Drains.Clear();

        public static void EnsureInScene()
        {
            if (s_Drains.Count > 0)
                return;
            foreach (var point in new[] {
                new Vector3(-12f, .18f, 6f), new Vector3(12f, .18f, 6f),
                new Vector3(-12f, .18f, -5f), new Vector3(12f, .18f, -5f)
            })
            {
                if (!NavMesh.SamplePosition(point, out var hit, 1f, NavMesh.AllAreas))
                    continue;
                var go = new GameObject("Sewer Drain");
                go.transform.position = hit.position + Vector3.up * .025f;
                go.AddComponent<SewerDrain>();
            }
        }

        void Awake()
        {
            s_Drains.Add(this);
            m_Material = new Material(Shader.Find("Arcane Restoration/City Lit"));
            m_Material.color = new Color(.15f, .17f, .17f);
            for (int i = 0; i < 6; i++)
            {
                var slat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(slat.GetComponent<Collider>());
                slat.name = "Drain Grate";
                slat.transform.SetParent(transform, false);
                slat.transform.localPosition = new Vector3((i - 2.5f) * .085f, 0f, 0f);
                slat.transform.localScale = new Vector3(.045f, .015f, .46f);
                slat.GetComponent<Renderer>().sharedMaterial = m_Material;
            }
        }

        public static bool TryFindReachable(NavMeshAgent agent, out Vector3 destination)
        {
            EnsureInScene();
            destination = default;
            if (agent == null || !agent.isOnNavMesh)
                return false;
            float best = float.MaxValue;
            var path = new NavMeshPath();
            bool found = false;
            foreach (var drain in s_Drains)
            {
                if (drain == null || !NavMesh.SamplePosition(drain.transform.position, out var hit, .3f, NavMesh.AllAreas)
                    || !agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
                    continue;
                float length = 0f;
                for (int i = 1; i < path.corners.Length; i++)
                    length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                if (length >= best)
                    continue;
                best = length;
                destination = hit.position;
                found = true;
            }
            return found;
        }

        void OnDestroy()
        {
            s_Drains.Remove(this);
            if (m_Material != null)
                Destroy(m_Material);
        }
    }
}
