using System.Collections;
using System.Collections.Generic;
using ArcaneRestoration.UI;
using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.People
{
    public class ParkChildren : MonoBehaviour
    {
        class Child
        {
            public NavMeshAgent agent;
            public Animator animator;
            public bool arrived;
            public Vector3? slot;
            public float nextCheer;
        }

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int CheerId = Animator.StringToHash("Cheer");
        readonly List<Child> m_Children = new List<Child>();
        CleanableZone m_Zone;
        ResidentManager m_Residents;
        Transform m_Ball;
        Material m_BallMaterial;
        bool m_Started;
        float m_NextKick;
        Vector3 m_BallStart;
        Vector3 m_BallEnd;
        float m_KickTime = 1f;
        bool m_Gathering;

        /// <summary>Number of children in the park (they join the finale circle).</summary>
        public int count => m_Children.Count;

        public Transform ChildTransform(int index) =>
            index >= 0 && index < m_Children.Count && m_Children[index].agent != null ? m_Children[index].agent.transform : null;

        /// <summary>Stops the ball game and walks the child to its place in the finale circle (<see cref="FinaleCircle"/>).</summary>
        public void GatherAt(int index, Vector3 slot)
        {
            if (index < 0 || index >= m_Children.Count)
                return;
            if (!m_Gathering)
            {
                m_Gathering = true;
                StopAllCoroutines();
                if (m_Ball != null)
                    m_Ball.gameObject.SetActive(false);
            }
            var child = m_Children[index];
            child.slot = slot;
            if (child.agent != null && child.agent.isOnNavMesh)
            {
                child.agent.speed = 1.6f;
                child.agent.SetDestination(slot);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Install()
        {
            if (FindAnyObjectByType<CleanableZone>() != null && FindAnyObjectByType<ParkChildren>() == null)
                new GameObject("Children in the Park").AddComponent<ParkChildren>();
        }

        void Start()
        {
            foreach (var zone in FindObjectsByType<CleanableZone>(FindObjectsInactive.Exclude))
                if (zone.regionName == "BusStopPlay")
                    m_Zone = zone;
            m_Residents = FindAnyObjectByType<ResidentManager>();
        }

        void Update()
        {
            if (m_Gathering)
            {
                UpdateGathering();
                return;
            }
            if (!m_Started && m_Zone != null && m_Zone.progress >= 1f && GameSettings.residents > 0
                && m_Residents != null && GameFlow.state != GameState.Menu)
            {
                m_Started = true;
                StartCoroutine(Arrive());
            }
            if (m_Ball == null)
                return;
            m_KickTime = Mathf.Min(1f, m_KickTime + Time.deltaTime * 1.8f);
            m_Ball.position = Vector3.Lerp(m_BallStart, m_BallEnd, m_KickTime)
                + Vector3.up * (Mathf.Sin(m_KickTime * Mathf.PI) * .12f);
            m_Ball.Rotate(Vector3.right, Time.deltaTime * 260f * (1f - m_KickTime), Space.World);

            for (int i = 0; i < m_Children.Count; i++)
            {
                var child = m_Children[i];
                if (!child.agent.isOnNavMesh)
                    continue;
                if (child.animator != null)
                    child.animator.SetFloat(SpeedId, child.agent.velocity.magnitude, .15f, Time.deltaTime);
                if (!child.arrived)
                    continue;
                if (Time.time >= m_NextKick && Vector3.Distance(child.agent.transform.position, m_Ball.position) < .85f)
                {
                    KickBall(child);
                    break;
                }
            }
        }

        void UpdateGathering()
        {
            var camera = Camera.main;
            foreach (var child in m_Children)
            {
                if (child.agent == null || !child.agent.isOnNavMesh)
                    continue;
                if (child.animator != null)
                    child.animator.SetFloat(SpeedId, child.agent.velocity.magnitude, .15f, Time.deltaTime);
                if (!child.slot.HasValue || child.agent.pathPending || child.agent.remainingDistance > child.agent.stoppingDistance + .2f)
                    continue;
                if (camera != null)
                {
                    Vector3 look = camera.transform.position - child.agent.transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 1e-4f)
                        child.agent.transform.rotation = Quaternion.RotateTowards(child.agent.transform.rotation,
                            Quaternion.LookRotation(look), 240f * Time.deltaTime);
                }
                if (FinaleCircle.celebrating && Time.time >= child.nextCheer && child.animator != null)
                {
                    child.animator.SetTrigger(CheerId);
                    child.nextCheer = Time.time + Random.Range(2f, 3.5f);
                }
            }
        }

        IEnumerator Arrive()
        {
            if (!TryPlayPoint(out var playPoint))
                yield break;
            for (int i = 0; i < 3; i++)
            {
                Vector3 entrance = default;
                bool found = false;
                while (!found)
                {
                    foreach (var point in new[] { new Vector3(3f, 0f, 9f), new Vector3(18f, 0f, 6f), new Vector3(1f, 0f, 16f) })
                    {
                        if (!NavMesh.SamplePosition(point, out var hit, 2f, NavMesh.AllAreas))
                            continue;
                        var path = new NavMeshPath();
                        if (!NavMesh.CalculatePath(hit.position, playPoint, NavMesh.AllAreas, path)
                            || path.status != NavMeshPathStatus.PathComplete)
                            continue;
                        var camera = Camera.main;
                        Vector3 view = camera != null ? camera.WorldToViewportPoint(hit.position + Vector3.up) : Vector3.zero;
                        if (camera != null && view.z > 0f && view.x > -.15f && view.x < 1.15f
                            && view.y > -.15f && view.y < 1.15f)
                            continue;
                        entrance = hit.position;
                        found = true;
                        break;
                    }
                    if (!found)
                        yield return new WaitForSeconds(.75f);
                }
                CreateChild(i, entrance, playPoint);
                yield return new WaitForSeconds(1.3f);
            }
        }

        void CreateChild(int index, Vector3 entrance, Vector3 playPoint)
        {
            var root = new GameObject("Park Child " + (index + 1));
            root.transform.SetParent(transform, false);
            root.transform.position = entrance;
            float height = 1.02f + index * .07f;
            if (m_Residents.CreateChildVisual(root.transform, index + 2, height, out var animator) == null)
            {
                Destroy(root);
                return;
            }
            var agent = root.AddComponent<NavMeshAgent>();
            agent.height = height;
            agent.radius = .28f;
            agent.avoidancePriority = 65 + index;
            agent.speed = 1.6f;
            agent.acceleration = 4f;
            agent.angularSpeed = 300f;
            agent.stoppingDistance = .45f;
            var child = new Child { agent = agent, animator = animator };
            m_Children.Add(child);
            StartCoroutine(WalkIntoPark(child, playPoint));
        }

        IEnumerator WalkIntoPark(Child child, Vector3 playPoint)
        {
            if (!child.agent.isOnNavMesh || !child.agent.SetDestination(playPoint))
                yield break;
            float deadline = Time.time + 45f;
            while (child.agent.isOnNavMesh && Time.time < deadline
                && (child.agent.pathPending || child.agent.remainingDistance > .8f))
                yield return null;
            if (!child.agent.isOnNavMesh)
                yield break;
            if (Vector3.Distance(child.agent.transform.position, playPoint) > 1.5f)
            {
                child.agent.ResetPath();
                yield break;
            }
            child.arrived = true;
            child.agent.speed = 2.2f;
            if (m_Ball == null)
            {
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = "Park play ball";
                Destroy(ball.GetComponent<Collider>());
                ball.transform.SetParent(transform, false);
                ball.transform.localScale = Vector3.one * .25f;
                ball.transform.position = playPoint + Vector3.up * .125f;
                m_Ball = ball.transform;
                m_BallStart = m_BallEnd = m_Ball.position;
                m_BallMaterial = new Material(Shader.Find("Arcane Restoration/City Lit"));
                m_BallMaterial.color = new Color(.8f, .43f, .22f);
                ball.GetComponent<Renderer>().sharedMaterial = m_BallMaterial;
                MessageFeed.Show("The park is clean. Children have come to play!", MessageFeed.Kind.Progress, 1, 5f);
            }
            child.agent.SetDestination(m_Ball.position);
        }

        void KickBall(Child kicker)
        {
            if (!TryPlayPoint(out var next))
            {
                m_NextKick = Time.time + 1f;
                return;
            }
            var path = new NavMeshPath();
            if (!kicker.agent.CalculatePath(next, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                m_NextKick = Time.time + 1f;
                return;
            }
            m_BallStart = m_Ball.position;
            m_BallEnd = next + Vector3.up * .125f;
            m_KickTime = 0f;
            m_NextKick = Time.time + Random.Range(2f, 3.5f);
            if (kicker.animator != null)
                kicker.animator.SetTrigger(CheerId);
            foreach (var child in m_Children)
                if (child.arrived && child.agent.isOnNavMesh)
                    child.agent.SetDestination(next);
        }

        static bool TryPlayPoint(out Vector3 position)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector3 point = new Vector3(Random.Range(7.7f, 11.4f), .17f, Random.Range(11f, 12.7f));
                if (!NavMesh.SamplePosition(point, out var hit, .45f, NavMesh.AllAreas)
                    || Vector3.Distance(hit.position, new Vector3(6.5f, hit.position.y, 14.5f)) < 1.7f)
                    continue;
                position = hit.position;
                return true;
            }
            position = default;
            return false;
        }

        void OnDestroy()
        {
            if (m_BallMaterial != null)
                Destroy(m_BallMaterial);
        }
    }
}
