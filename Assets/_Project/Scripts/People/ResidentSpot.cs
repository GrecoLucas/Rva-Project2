using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.AI;

namespace ArcaneRestoration.People
{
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
        public bool onNavMesh { get; private set; }

        public Vector3 standPosition
        {
            get { Snap(); return m_StandPosition; }
        }

        public Vector3 exitPosition
        {
            get { Snap(); return m_ExitPosition; }
        }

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
