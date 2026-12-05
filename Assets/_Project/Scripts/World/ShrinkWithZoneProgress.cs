using UnityEngine;

namespace ArcaneRestoration.World
{
    /// <summary>
    /// Shrinks a piece of decorative dirt (such as a trash pile) as its zone gets cleaned,
    /// and makes it vanish with a sparkle once the zone is clean. The pivot should sit at the base.
    /// </summary>
    [DisallowMultipleComponent]
    public class ShrinkWithZoneProgress : MonoBehaviour
    {
        [Tooltip("Zone whose progress drives the size. Defaults to the zone this object is under.")]
        [SerializeField] CleanableZone m_Zone;
        [Tooltip("Size kept just before the zone is clean, as a share of the original size.")]
        [SerializeField, Range(0f, 1f)] float m_SizeBeforeClean = 0.35f;
        [Tooltip("Speed of the size change (share of the original size per second).")]
        [SerializeField] float m_Speed = 0.6f;
        [SerializeField] Color m_SparkleColour = new Color(1f, 0.92f, 0.55f);

        Vector3 m_BaseScale;
        float m_Shown = 1f;

        void Awake()
        {
            if (m_Zone == null)
                m_Zone = GetComponentInParent<CleanableZone>();
            m_BaseScale = transform.localScale;
        }

        void Update()
        {
            if (m_Zone == null)
                return;
            float progress = m_Zone.progress;
            float target = progress >= 1f ? 0f : Mathf.Lerp(1f, m_SizeBeforeClean, progress);
            if (Mathf.Approximately(m_Shown, target))
                return;
            m_Shown = Mathf.MoveTowards(m_Shown, target, m_Speed * Time.deltaTime);
            transform.localScale = m_BaseScale * m_Shown;
            if (m_Shown <= 0f)
            {
                Feedback.Sparkle(transform.position + Vector3.up * 0.3f, m_SparkleColour);
                gameObject.SetActive(false);
            }
        }
    }
}
