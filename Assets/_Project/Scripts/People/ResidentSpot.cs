using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.People
{
    /// <summary>
    /// A place where a resident stands: a shop door or a building front around a <see cref="CleanableZone"/>.
    /// Put it under the zone it belongs to, with its forward axis pointing out of the building.
    /// The Kenney buildings have no interiors, so residents stand just outside, on the sidewalk.
    /// </summary>
    [DisallowMultipleComponent]
    public class ResidentSpot : MonoBehaviour
    {
        [Tooltip("A resident here can come out and help sort the trash (it needs to reach the zone on the NavMesh).")]
        [SerializeField] bool m_CanHelp;
        [Tooltip("Where the resident steps to when it comes out (local offset).")]
        [SerializeField] Vector3 m_ExitOffset = new Vector3(0f, 0f, 1.5f);
        [Tooltip("How far the spot may move to land on the NavMesh (so residents never stand inside a wall).")]
        [SerializeField] float m_SnapDistance = 3f;

        bool m_Snapped;
        Vector3 m_StandPosition;
        Vector3 m_ExitPosition;

        public bool canHelp => m_CanHelp;
        public CleanableZone zone { get; private set; }
        /// <summary>True when the stand position is on the NavMesh (the resident can walk from here).</summary>
        public bool onNavMesh { get; private set; }

        /// <summary>Where the resident stands, on the NavMesh when one is close enough.</summary>
        public Vector3 standPosition
        {
            get { Snap(); return m_StandPosition; }
        }

        /// <summary>The first point a helper walks to when it comes out.</summary>
        public Vector3 exitPosition
        {
            get { Snap(); return m_ExitPosition; }
        }

        /// <summary>The way the resident faces while it stands here.</summary>
        public Quaternion facing
        {
            get
            {
                Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                return f.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(f) : Quaternion.identity;
            }
        }

        void Awake() => zone = GetComponentInParent<CleanableZone>();

        void Snap()
        {
            if (m_Snapped)
                return;
            m_Snapped = true;
            m_StandPosition = transform.position;
            if (NavMesh.SamplePosition(transform.position, out var hit, m_SnapDistance, NavMesh.AllAreas))
            {
                m_StandPosition = hit.position;
                onNavMesh = true;
            }
            Vector3 exit = transform.TransformPoint(m_ExitOffset);
            m_ExitPosition = NavMesh.SamplePosition(exit, out hit, m_SnapDistance, NavMesh.AllAreas) ? hit.position : m_StandPosition;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = m_CanHelp ? new Color(0.3f, 1f, 0.4f) : new Color(0.3f, 0.8f, 1f);
            Vector3 p = transform.position;
            Gizmos.DrawWireSphere(p + Vector3.up * 0.25f, 0.25f);
            Gizmos.DrawWireSphere(p + Vector3.up * 1.45f, 0.25f);
            Gizmos.DrawLine(p + Vector3.up * 0.25f, p + Vector3.up * 1.45f);
            Gizmos.DrawLine(p + Vector3.up * 0.05f, transform.TransformPoint(m_ExitOffset) + Vector3.up * 0.05f);
        }
    }
}
