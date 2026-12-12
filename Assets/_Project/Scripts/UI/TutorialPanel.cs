using ArcaneRestoration.Tutorial;
using TMPro;
using UnityEngine;

namespace ArcaneRestoration.UI
{
    /// <summary>The tutorial page of the <see cref="HandTablet"/>: the current step, its instructions and a Skip button.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MenuRows))]
    public class TutorialPanel : MonoBehaviour
    {
        [Tooltip("The panel object that moves to the tablet.")]
        [SerializeField] Transform m_Panel;

        TMP_Text m_StepText;
        TMP_Text m_Body;

        void Awake()
        {
            var rows = GetComponent<MenuRows>();
            m_StepText = rows.AddText("", 50f);
            m_Body = rows.AddText("", 200f);
            rows.AddButton("Already know how to play?", "Skip", OnSkip);
            var tablet = m_Panel != null ? HandTablet.Get() : null;
            if (tablet != null)
                tablet.SetTutorialPage(m_Panel);
        }

        void OnEnable()
        {
            TutorialSequence.StepShown += OnStep;
        }

        void OnDisable()
        {
            TutorialSequence.StepShown -= OnStep;
        }

        void OnStep(int index, string text)
        {
            if (m_StepText != null)
                m_StepText.text = $"Step {index + 1} of {TutorialSequence.k_StepCount}";
            if (m_Body != null)
                m_Body.text = text;
            HandTablet.Pulse();
        }

        static void OnSkip()
        {
            if (TutorialSequence.instance != null)
                TutorialSequence.instance.Skip();
        }
    }
}
