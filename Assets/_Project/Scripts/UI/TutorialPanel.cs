using ArcaneRestoration.Tutorial;
using TMPro;
using UnityEngine;

namespace ArcaneRestoration.UI
{
    /// <summary>The tutorial page of the <see cref="HandTablet"/>: the current step, its instructions and a Skip button.</summary>
    [DisallowMultipleComponent]
    public class TutorialPanel : MonoBehaviour
    {
        static readonly Vector2 k_PageSize = new Vector2(700f, 980f);

        [Tooltip("The old floating panel of the prefab. It stays hidden: the page on the tablet replaces it.")]
        [SerializeField] Transform m_Panel;

        TMP_Text m_StepText;
        TMP_Text m_Body;

        void Awake()
        {
            if (m_Panel != null)
                m_Panel.gameObject.SetActive(false);
            var tablet = HandTablet.Get();
            if (tablet == null)
                return;

            // The texts shrink to fit their area, so a long step is never cut.
            var page = WorldCanvas.Create("Tutorial", tablet.transform, k_PageSize, .0003f, true);
            WorldCanvas.AddBox(page, "Background", new Rect(Vector2.zero, k_PageSize), new Color(.10f, .12f, .15f));
            m_StepText = WorldCanvas.AddText(page, "", new Rect(40f, 36f, 620f, 64f), 46f, new Color(.55f, .78f, 1f));
            WorldCanvas.AddBox(page, "Rule", new Rect(40f, 112f, 620f, 3f), new Color(.35f, .40f, .46f));
            m_Body = WorldCanvas.AddText(page, "", new Rect(40f, 140f, 620f, 540f), 56f, Color.white);

            // Below this line, the card of the held item can cover the page.
            var skip = WorldCanvas.AddButton(page, "Skip", new Rect(40f, 800f, 620f, 130f), new Color(.24f, .48f, .78f), OnSkip);
            WorldCanvas.AddText(skip.transform, "<b>Skip tutorial</b>", new Rect(0f, 0f, 620f, 130f), 50f, Color.white, TextAlignmentOptions.Center);
            tablet.SetTutorialPage(page);
        }

        void OnEnable() => TutorialSequence.StepShown += OnStep;

        void OnDisable() => TutorialSequence.StepShown -= OnStep;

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
