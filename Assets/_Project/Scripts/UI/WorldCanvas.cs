using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ArcaneRestoration.UI
{
    /// <summary>Builds the canvases printed on objects of the world (newspapers, signs). Positions are from the top left.</summary>
    public static class WorldCanvas
    {
        /// <summary>Rotation of a canvas that lies on a surface facing up (+Y), with its top towards +Z.</summary>
        public static readonly Quaternion FaceUp = Quaternion.LookRotation(Vector3.down, Vector3.forward);

        public static RectTransform Create(string name, Transform parent, Vector2 size, float scale, bool interactive)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.layer = LayerMask.NameToLayer("UI");
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            if (interactive)
                go.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.localScale = Vector3.one * scale;
            return rect;
        }

        public static Image AddBox(Transform parent, string name, Rect area, Color colour)
        {
            var image = AddChild<Image>(parent, name, area);
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        public static TMP_Text AddText(Transform parent, string text, Rect area, float size, Color colour,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var label = AddChild<TextMeshProUGUI>(parent, "Text", area);
            label.text = text;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = size * .6f;
            label.color = colour;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>A button whose whole area reacts to the wand. Content can be added under it.</summary>
        public static Button AddButton(Transform parent, string name, Rect area, Color colour, UnityAction onClick)
        {
            var image = AddBox(parent, name, area, colour);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            var colours = button.colors;
            colours.highlightedColor = new Color(.80f, .88f, 1f);
            colours.pressedColor = new Color(.62f, .74f, .92f);
            colours.selectedColor = Color.white;
            colours.disabledColor = Color.white;
            button.colors = colours;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(onClick);
            return button;
        }

        /// <summary>Turns off the drag handle of a Spatial Panel, so that it stays on the object that carries it.</summary>
        public static void DisableDragging(Transform panel)
        {
            var handle = panel.Find("Header Interactable");
            if (handle != null)
                handle.gameObject.SetActive(false);
        }

        static T AddChild<T>(Transform parent, string name, Rect area) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(area.x, -area.y);
            rect.sizeDelta = area.size;
            return go.AddComponent<T>();
        }
    }
}
