using System.Collections.Generic;
using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.People
{
    [DisallowMultipleComponent]
    public class ResidentManager : MonoBehaviour
    {
        const string k_ControllerResource = "Residents/ResidentAnimator";

        [Tooltip("Character models to pick from (Kenney Mini Characters).")]
        [SerializeField] GameObject[] m_Characters;
        [Tooltip("Material for every resident (City Lit with the Kenney colour map), so they turn from grey to colour with the city.")]
        [SerializeField] Material m_Material;
        [Tooltip("Idle / walk / pick-up / cheer. Left empty, it is loaded from Resources/" + k_ControllerResource + ".")]
        [SerializeField] RuntimeAnimatorController m_Controller;
        [Tooltip("Where everyone gathers at the finale (the central plaza).")]
        [SerializeField] Transform m_GatherPoint;
        [Tooltip("Height range of the residents, in metres.")]
        [SerializeField] Vector2 m_Height = new Vector2(1.45f, 1.75f);
        [Tooltip("Turn applied to the models so that they face their forward axis (the Kenney models already face +Z, so 0). Use 180 for models that face -Z.")]
        [SerializeField] float m_ModelYawOffset;
        [SerializeField] float m_WalkSpeed = 1.3f;

        readonly List<Resident> m_Residents = new List<Resident>();
        bool m_Spawned;

        public IReadOnlyList<Resident> residents => m_Residents;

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

            int count = GameSettings.residents;
            if (count <= 0)
                return;
            if (m_Characters == null || m_Characters.Length == 0)
            {
                Debug.LogWarning($"{name}: no character models, no residents.", this);
                return;
            }
            if (m_Controller == null)
                m_Controller = Resources.Load<RuntimeAnimatorController>(k_ControllerResource);
            if (m_Controller == null)
                Debug.LogWarning($"{name}: no animator controller (Arcane Restoration > Build Resident Animator), residents won't animate.", this);

            var byZone = new Dictionary<CleanableZone, List<ResidentSpot>>();
            foreach (var spot in FindObjectsByType<ResidentSpot>(FindObjectsInactive.Exclude))
            {
                if (spot.zone == null)
                    continue;
                if (!byZone.TryGetValue(spot.zone, out var list))
                    byZone[spot.zone] = list = new List<ResidentSpot>();
                list.Add(spot);
            }
            if (byZone.Count == 0)
            {
                Debug.LogWarning($"{name}: no ResidentSpots under the zones, no residents.", this);
                return;
            }
            var zones = new List<CleanableZone>(byZone.Keys);
            zones.Sort((a, b) => string.CompareOrdinal(a.regionName, b.regionName));
            foreach (var list in byZone.Values)
            {
                Shuffle(list);
                list.Sort((a, b) => b.canHelp.CompareTo(a.canHelp));
            }

            int helpersPerZone = Mathf.Max(1, Mathf.RoundToInt(count / 10f));
            var helpers = new Dictionary<CleanableZone, int>();
            var characters = new List<GameObject>(m_Characters);
            Shuffle(characters);
            Vector3 gather = m_GatherPoint != null ? m_GatherPoint.position : Vector3.zero;

            for (int i = 0, z = 0; i < count; z++)
            {
                if (z >= zones.Count * 64)
                    break;
                var zone = zones[z % zones.Count];
                var spots = byZone[zone];
                if (spots.Count == 0)
                    continue;
                var spot = spots[0];
                spots.RemoveAt(0);
                helpers.TryGetValue(zone, out int h);
                bool helper = spot.canHelp && h < helpersPerZone;
                if (helper)
                    helpers[zone] = h + 1;
                var model = characters[i % characters.Count];
                if (model != null)
                    m_Residents.Add(Create(i, spot, model, helper, gather));
                i++;
            }
        }

        Resident Create(int index, ResidentSpot spot, GameObject prefab, bool helper, Vector3 gather)
        {
            var root = new GameObject($"Resident {index} ({spot.zone.displayName}{(helper ? ", helper" : "")})");
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(spot.standPosition, spot.facing);

            float height = Random.Range(m_Height.x, m_Height.y);
            Transform model = CreateVisual(root.transform, prefab, height, out var animator);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = 0.38f;
            agent.height = height;
            agent.speed = m_WalkSpeed * Random.Range(0.9f, 1.1f);
            agent.angularSpeed = 360f;
            agent.acceleration = 6f;
            agent.stoppingDistance = 0.3f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            agent.avoidancePriority = (helper ? 35 : 55) + index % 8;

            var resident = root.AddComponent<Resident>();
            resident.Init(spot, model, animator, helper, gather, height);
            return resident;
        }

        public Transform CreateChildVisual(Transform parent, int index, float height, out Animator animator)
        {
            animator = null;
            if (m_Characters == null || m_Characters.Length == 0)
                return null;
            if (m_Controller == null)
                m_Controller = Resources.Load<RuntimeAnimatorController>(k_ControllerResource);
            var prefab = m_Characters[index % m_Characters.Length];
            return prefab != null ? CreateVisual(parent, prefab, height, out animator) : null;
        }

        Transform CreateVisual(Transform parent, GameObject prefab, float height, out Animator animator)
        {
            var model = Instantiate(prefab, parent);
            model.name = prefab.name;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, m_ModelYawOffset, 0f);

            var renderers = model.GetComponentsInChildren<Renderer>();
            if (m_Material != null)
                foreach (var r in renderers)
                {
                    var materials = r.sharedMaterials;
                    for (int m = 0; m < materials.Length; m++)
                        materials[m] = m_Material;
                    r.sharedMaterials = materials;
                }

            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var r in renderers)
                    bounds.Encapsulate(r.bounds);
                if (bounds.size.y > 0.01f)
                    model.transform.localScale *= height / bounds.size.y;
            }

            animator = model.GetComponent<Animator>();
            if (animator == null)
                animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = m_Controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            return model.transform;
        }

        static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
