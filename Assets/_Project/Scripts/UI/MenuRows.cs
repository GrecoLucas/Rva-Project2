using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ArcaneRestoration.UI
{
    [DisallowMultipleComponent]
    public class MenuRows : MonoBehaviour
    {
        [Tooltip("Parent of the rows (the Content of a Spatial Panel Scroll).")]
        [SerializeField] RectTransform m_Content;
        [SerializeField] GameObject m_ButtonRow;
        [SerializeField] GameObject m_ToggleRow;
        [SerializeField] GameObject m_ChoiceRow;
        [SerializeField] GameObject m_ProgressRow;

        // Soft colours, so the dark text on the bar stays readable from empty to full.
        static readonly Color k_BarEmpty = new Color(.86f, .62f, .58f);
        static readonly Color k_BarHalf = new Color(.88f, .81f, .60f);
        static readonly Color k_BarFull = new Color(.60f, .79f, .61f);
        static readonly Color k_BarTrack = new Color(.80f, .81f, .82f);
        static readonly Color k_BarText = new Color(.07f, .08f, .10f);

        public class ProgressRow
        {
            public Slider slider;
            public TMP_Text label;
            public TMP_Text valueText;
            public TMP_Text percentText;
            public Graphic fill;

            public void Set(float value, string valueLabel)
            {
                value = Mathf.Clamp01(value);
                if (slider != null) slider.SetValueWithoutNotify(value);
                if (fill != null)
                    fill.color = value < .5f
                        ? Color.Lerp(k_BarEmpty, k_BarHalf, value * 2f)
                        : Color.Lerp(k_BarHalf, k_BarFull, value * 2f - 1f);
                if (valueText != null) valueText.text = valueLabel;
                if (percentText != null) percentText.text = $"{Mathf.RoundToInt(value * 100f)}%";
            }
        }

        readonly List<Action> m_Refreshers = new List<Action>();

        public RectTransform content => m_Content;

        public Button AddButton(string label, string buttonText, UnityAction onClick)
        {
            var row = Spawn(m_ButtonRow, label);
            if (row == null)
                return null;
            var button = row.GetComponentInChildren<Button>(true);
            if (button != null)
            {
                var text = button.GetComponentInChildren<TMP_Text>(true);
                if (text != null)
                    text.text = buttonText;
                button.onClick.AddListener(onClick);
            }
            return button;
        }

        public Toggle AddToggle(string label, Func<bool> get, Action<bool> set)
        {
            var row = Spawn(m_ToggleRow, label);
            if (row == null)
                return null;
            var toggle = row.GetComponentInChildren<Toggle>(true);
            if (toggle == null)
                return null;
            toggle.isOn = get();
            toggle.onValueChanged.AddListener(value => set(value));
            m_Refreshers.Add(() =>
            {
                bool value = get();
                if (toggle.isOn != value)
                    toggle.isOn = value;
            });
            return toggle;
        }

        public TMP_Dropdown AddChoice(string label, IList<string> options, Func<int> getIndex, Action<int> setIndex)
        {
            var row = Spawn(m_ChoiceRow, label);
            if (row == null)
                return null;
            var dropdown = row.GetComponentInChildren<TMP_Dropdown>(true);
            if (dropdown == null)
                return null;
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(options));
            dropdown.SetValueWithoutNotify(getIndex());
            dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(index => setIndex(index));
            m_Refreshers.Add(() =>
            {
                int index = getIndex();
                if (dropdown.value != index)
                {
                    dropdown.SetValueWithoutNotify(index);
                    dropdown.RefreshShownValue();
                }
            });
            return dropdown;
        }

        public ProgressRow AddProgress(string label)
        {
            var row = Spawn(m_ProgressRow, label);
            if (row == null)
                return null;
            var result = new ProgressRow { slider = row.GetComponentInChildren<Slider>(true), label = Label(row) };
            if (result.slider != null)
            {
                result.slider.interactable = false;
                result.slider.transition = Selectable.Transition.None;
                result.slider.minValue = 0f;
                result.slider.maxValue = 1f;
                result.slider.wholeNumbers = false;
                if (result.slider.handleRect != null)
                    result.slider.handleRect.gameObject.SetActive(false);
                foreach (var graphic in result.slider.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                result.valueText = FindText(result.slider.transform, "Value Text");
                result.percentText = FindText(result.slider.transform, "Type Text");
                StyleBar(result);
            }
            result.Set(0f, "");
            return result;
        }

        static void StyleBar(ProgressRow row)
        {
            if (row.slider.fillRect != null)
            {
                row.fill = row.slider.fillRect.GetComponent<Graphic>();
                if (row.fill != null)
                    row.fill.material = null; // The template's material tints the bar.
                var track = row.slider.fillRect.parent.GetComponent<Graphic>();
                if (track != null)
                    track.color = k_BarTrack;
            }
            foreach (var text in new[] { row.valueText, row.percentText })
            {
                if (text == null)
                    continue;
                text.color = k_BarText;
                text.fontStyle = FontStyles.Bold;
            }
        }

        public TMP_Text AddText(string text, float height = 60f)
        {
            if (m_Content == null)
                return null;
            var go = new GameObject("Text Row", typeof(RectTransform));
            go.layer = m_Content.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(m_Content, false);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            var template = m_ButtonRow != null ? Label(m_ButtonRow) : null;
            if (template != null)
            {
                tmp.font = template.font;
                tmp.fontSharedMaterial = template.fontSharedMaterial;
                tmp.fontSize = template.fontSize;
                tmp.color = template.color;
            }
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            tmp.text = text;
            return tmp;
        }

        public void Refresh()
        {
            foreach (var refresh in m_Refreshers)
                refresh();
        }

        GameObject Spawn(GameObject prefab, string label)
        {
            if (prefab == null || m_Content == null)
            {
                Debug.LogWarning($"{nameof(MenuRows)}: a row prefab or the content is missing.", this);
                return null;
            }
            var row = Instantiate(prefab, m_Content, false);
            row.name = $"{prefab.name} ({label})";
            var text = Label(row);
            if (text != null)
            {
                // The label only has a third of the row: shrink long names instead of cutting them.
                text.enableAutoSizing = true;
                text.fontSizeMax = text.fontSize;
                text.fontSizeMin = text.fontSize * .5f;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.text = label;
            }
            return row;
        }

        static TMP_Text Label(GameObject row) => FindText(row.transform, "Label");

        static TMP_Text FindText(Transform parent, string name)
        {
            var child = parent.Find(name);
            return child != null ? child.GetComponent<TMP_Text>() : null;
        }
    }
}
