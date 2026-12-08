using ArcaneRestoration.Tutorial;
using TMPro;
using UnityEngine;

namespace ArcaneRestoration.UI
{
    /// <summary>The tutorial's floating panel: the current step, its instructions and a Skip button.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MenuRows))]
    public class TutorialPanel : FloatingPanel
    {
        TMP_Text m_StepText;
        TMP_Text m_Body;

        void Awake()
        {
            var rows = GetComponent<MenuRows>();
            m_StepText = rows.AddText("", 50f);
            m_Body = rows.AddText("", 200f);
            rows.AddButton("Already know how to play?", "Skip", OnSkip);
        }

        void OnEnable()
        {
            GameFlow.StateChanged += OnStateChanged;
            TutorialSequence.StepShown += OnStep;
            TutorialSequence.Finished += OnFinished;
        }

        void OnDisable()
        {
            GameFlow.StateChanged -= OnStateChanged;
            TutorialSequence.StepShown -= OnStep;
            TutorialSequence.Finished -= OnFinished;
        }

        void Start() => SetVisible(GameFlow.state == GameState.Tutorial);

        void OnStateChanged(GameState state) => SetVisible(state == GameState.Tutorial);

        void OnStep(int index, string text)
        {
            if (m_StepText != null)
                m_StepText.text = $"Step {index + 1} of {TutorialSequence.k_StepCount}";
            if (m_Body != null)
                m_Body.text = text;
        }

        void OnFinished() => SetVisible(false);

        static void OnSkip()
        {
            if (TutorialSequence.instance != null)
                TutorialSequence.instance.Skip();
        }
    }
}
