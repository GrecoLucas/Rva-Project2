using UnityEngine;

namespace ArcaneRestoration.World
{
    /// <summary>
    /// Turns the water of a zone from murky to clean as the zone gets cleaned.
    /// </summary>
    [DisallowMultipleComponent]
    public class ZoneWater : MonoBehaviour
    {
        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        [Tooltip("Zone whose progress drives the water. Defaults to the zone this object is under.")]
        [SerializeField] CleanableZone m_Zone;
        [Tooltip("Water surfaces to tint. When empty, every renderer under the zone whose name ends in \"_Water\" is used.")]
        [SerializeField] Renderer[] m_Renderers;
        [SerializeField] Color m_Murky = new Color(0.33f, 0.36f, 0.24f);
        [SerializeField] Color m_Clean = new Color(0.24f, 0.60f, 0.78f);
        [Tooltip("Speed of the colour change (share of the full change per second).")]
        [SerializeField] float m_Speed = 0.35f;

        MaterialPropertyBlock m_Block;
        float m_Shown;

        void Awake()
        {
            if (m_Zone == null)
                m_Zone = GetComponentInParent<CleanableZone>();
            if ((m_Renderers == null || m_Renderers.Length == 0) && m_Zone != null)
            {
                var found = new System.Collections.Generic.List<Renderer>();
                foreach (var r in m_Zone.GetComponentsInChildren<Renderer>(true))
                    if (r.name.EndsWith("_Water"))
                        found.Add(r);
                m_Renderers = found.ToArray();
            }
            m_Block = new MaterialPropertyBlock();
        }

        void Start()
        {
            m_Shown = m_Zone != null && m_Zone.progress >= 1f ? 1f : 0f;
            Apply(m_Shown);
        }

        void Update()
        {
            if (m_Zone == null)
                return;
            float target = m_Zone.progress;
            if (Mathf.Approximately(m_Shown, target))
                return;
            m_Shown = Mathf.MoveTowards(m_Shown, target, m_Speed * Time.deltaTime);
            Apply(m_Shown);
        }

        void Apply(float amount)
        {
            Color colour = Color.Lerp(m_Murky, m_Clean, Mathf.SmoothStep(0f, 1f, amount));
            foreach (var r in m_Renderers)
            {
                if (r == null)
                    continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(k_BaseColor, colour);
                r.SetPropertyBlock(m_Block);
            }
        }
    }
}
