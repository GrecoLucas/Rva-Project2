using System;
using ArcaneRestoration.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneRestoration.UI
{
    /// <summary>The newspaper on the player's lap in the taxi: its job ads choose the difficulty.</summary>
    [DisallowMultipleComponent]
    public class NewspaperMenu : MonoBehaviour
    {
        static readonly Color k_Paper = new Color(.95f, .94f, .89f);
        static readonly Color k_Ink = new Color(.12f, .12f, .13f);
        static readonly Color k_Faded = new Color(.36f, .36f, .37f);
        static readonly Color k_Pen = new Color(.78f, .12f, .12f);

        const float k_AdWidth = 392f;
        const float k_AdHeight = 500f;

        public event Action<GameSettings.Difficulty> JobChosen;
        public event Action SkipPressed;

        readonly Button[] m_Ads = new Button[3];
        TMP_Text m_Footer;
        GameObject m_Skip;
        bool m_Chosen;

        /// <summary>The newspaper, lying flat under the parent. Null if the model is missing.</summary>
        public static NewspaperMenu Create(Transform parent)
        {
            var root = Props.Spawn("Newspaper", parent);
            if (root == null)
                return null;
            var menu = root.gameObject.AddComponent<NewspaperMenu>();
            menu.Build();
            return menu;
        }

        void Build()
        {
            var page = WorldCanvas.Create("Print", transform, new Vector2(1280f, 850f), .0005f, true);
            page.localPosition = Vector3.up * .002f;
            page.localRotation = WorldCanvas.FaceUp;

            WorldCanvas.AddText(page, "<b>THE CITY GAZETTE</b>", new Rect(30f, 12f, 1220f, 92f), 80f, k_Ink, TextAlignmentOptions.Center);
            WorldCanvas.AddBox(page, "Rule", new Rect(30f, 108f, 1220f, 4f), k_Ink);
            WorldCanvas.AddText(page, "<b>HELP WANTED</b>: the main plaza is buried in trash. Pick your job.",
                new Rect(30f, 120f, 1220f, 50f), 36f, k_Ink, TextAlignmentOptions.Center);
            WorldCanvas.AddBox(page, "Rule", new Rect(30f, 176f, 1220f, 2f), k_Ink);

            AddAd(page, 0, GameSettings.Difficulty.Easy, "EASY", "Neighbourhood helper",
                "Quiet morning shift. A few things left on the ground. No experience needed.");
            AddAd(page, 1, GameSettings.Difficulty.Normal, "NORMAL", "Cleaning crew",
                "Full day in the plaza. Must know the colours of the bins.");
            AddAd(page, 2, GameSettings.Difficulty.Hard, "HARD", "Plaza emergency",
                "Trash everywhere and the whole neighbourhood watching. Only for the brave.");

            m_Footer = WorldCanvas.AddText(page, "Point the wand at an ad and pull the trigger.",
                new Rect(30f, 736f, 1220f, 90f), 34f, k_Faded, TextAlignmentOptions.Center);

            var skip = WorldCanvas.AddButton(page, "Skip ride", new Rect(990f, 744f, 250f, 76f), k_Paper, () => SkipPressed?.Invoke());
            AddFrame(skip.transform, new Vector2(250f, 76f), 3f, k_Ink);
            WorldCanvas.AddText(skip.transform, "<b>Skip ride</b>", new Rect(0f, 0f, 250f, 76f), 34f, k_Ink, TextAlignmentOptions.Center);
            m_Skip = skip.gameObject;
            m_Skip.SetActive(false);
        }

        void AddAd(Transform page, int index, GameSettings.Difficulty difficulty, string level, string title, string body)
        {
            var area = new Rect(30f + index * (k_AdWidth + 22f), 200f, k_AdWidth, k_AdHeight);
            var ad = WorldCanvas.AddButton(page, title, area, k_Paper, () => Choose(index, difficulty));
            m_Ads[index] = ad;
            AddFrame(ad.transform, area.size, 3f, k_Ink);
            float width = k_AdWidth - 48f;
            WorldCanvas.AddText(ad.transform, level, new Rect(24f, 20f, width, 40f), 30f, k_Faded);
            WorldCanvas.AddText(ad.transform, $"<b>{title}</b>", new Rect(24f, 62f, width, 112f), 48f, k_Ink);
            WorldCanvas.AddText(ad.transform, body, new Rect(24f, 186f, width, 180f), 32f, k_Ink);
            WorldCanvas.AddText(ad.transform,
                $"Trash: <b>{GameSettings.TrashCountFor(GameSettings.TrashFor(difficulty))}</b>\nResidents: <b>{GameSettings.ResidentsFor(difficulty)}</b>",
                new Rect(24f, 382f, width, 100f), 34f, k_Ink);
        }

        void Choose(int index, GameSettings.Difficulty difficulty)
        {
            if (m_Chosen)
                return;
            m_Chosen = true;
            foreach (var ad in m_Ads)
                ad.interactable = false;
            AddFrame(m_Ads[index].transform, new Vector2(k_AdWidth, k_AdHeight), 12f, k_Pen);
            m_Footer.text = "On our way! Your work tablet will be in your left hand.";
            m_Footer.rectTransform.sizeDelta = new Vector2(930f, 90f);
            m_Skip.SetActive(true);
            Feedback.Play(Feedback.Sound.MessageProgress, transform.position);
            JobChosen?.Invoke(difficulty);
        }

        static void AddFrame(Transform parent, Vector2 size, float width, Color colour)
        {
            WorldCanvas.AddBox(parent, "Frame", new Rect(0f, 0f, size.x, width), colour);
            WorldCanvas.AddBox(parent, "Frame", new Rect(0f, size.y - width, size.x, width), colour);
            WorldCanvas.AddBox(parent, "Frame", new Rect(0f, 0f, width, size.y), colour);
            WorldCanvas.AddBox(parent, "Frame", new Rect(size.x - width, 0f, width, size.y), colour);
        }
    }
}
