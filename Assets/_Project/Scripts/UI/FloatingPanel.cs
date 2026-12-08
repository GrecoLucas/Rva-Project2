using UnityEngine;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// A world-space panel that appears in front of the player and follows the view lazily: it only moves back in
    /// front when the player looks or walks away from it, so it doesn't swim with every head movement.
    /// </summary>
    public abstract class FloatingPanel : MonoBehaviour
    {
        [Tooltip("The panel object that is shown and hidden.")]
        [SerializeField] protected Transform m_Panel;
        [Tooltip("Distance from the eyes, in metres.")]
        [SerializeField] float m_Distance = 1.6f;
        [Tooltip("Height of the panel centre relative to the eyes, in metres.")]
        [SerializeField] float m_HeightOffset = -0.1f;
        [Tooltip("The panel moves back in front when the view turns more than this away from it, in degrees.")]
        [SerializeField] float m_FollowAngle = 45f;
        [SerializeField] float m_FollowSharpness = 4f;

        Transform m_Camera;
        Vector3 m_Target;
        bool m_Visible;

        protected bool isVisible => m_Visible;

        protected void SetVisible(bool visible)
        {
            m_Visible = visible;
            if (m_Panel != null)
                m_Panel.gameObject.SetActive(visible);
            if (visible && FindCamera())
            {
                m_Target = TargetPosition();
                transform.position = m_Target;
                FaceCamera();
            }
        }

        protected virtual void LateUpdate()
        {
            if (!m_Visible || !FindCamera())
                return;
            Vector3 toPanel = Flat(transform.position - m_Camera.position);
            float distance = toPanel.magnitude;
            if (Vector3.Angle(Flat(m_Camera.forward), toPanel) > m_FollowAngle
                || distance > m_Distance * 1.8f || distance < m_Distance * 0.4f)
                m_Target = TargetPosition();
            transform.position = Vector3.Lerp(transform.position, m_Target, 1f - Mathf.Exp(-m_FollowSharpness * Time.deltaTime));
            FaceCamera();
        }

        Vector3 TargetPosition()
        {
            Vector3 forward = Flat(m_Camera.forward);
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.forward;
            return m_Camera.position + forward.normalized * m_Distance + Vector3.up * m_HeightOffset;
        }

        void FaceCamera()
        {
            Vector3 away = Flat(transform.position - m_Camera.position);
            if (away.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        bool FindCamera()
        {
            if (m_Camera == null && Camera.main != null)
                m_Camera = Camera.main.transform;
            return m_Camera != null;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
