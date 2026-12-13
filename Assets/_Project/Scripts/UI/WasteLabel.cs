using ArcaneRestoration.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// What the wand is holding: name, material and the bin it goes in, on a card of the <see cref="HandTablet"/>.
    /// Nothing floats next to the item.
    /// </summary>
    [DisallowMultipleComponent]
    public class WasteLabel : MonoBehaviour
    {
        static readonly Vector2 k_CardSize = new Vector2(700f, 280f);

        [Tooltip("The old floating label of the prefab. It stays hidden: the card on the tablet replaces it.")]
        [SerializeField] GameObject m_Root;

        GameObject m_Card;
        TMP_Text m_Title;
        TMP_Text m_Material;
        TMP_Text m_Bin;
        Image m_BinChip;
        WasteItem m_Item;

        void Awake()
        {
            if (m_Root != null)
                m_Root.SetActive(false);
            var tablet = HandTablet.Get();
            if (tablet == null)
                return;

            var card = WorldCanvas.Create("Held item", tablet.transform, k_CardSize, .0003f, false);
            card.GetComponent<Canvas>().sortingOrder = 5;
            WorldCanvas.AddBox(card, "Background", new Rect(Vector2.zero, k_CardSize), new Color(.10f, .12f, .15f));
            m_BinChip = WorldCanvas.AddBox(card, "Bin colour", new Rect(0f, 0f, 36f, k_CardSize.y), Color.white);
            m_Title = WorldCanvas.AddText(card, "", new Rect(64f, 20f, 610f, 72f), 58f, Color.white, TextAlignmentOptions.Left);
            m_Material = WorldCanvas.AddText(card, "", new Rect(64f, 96f, 610f, 56f), 38f, new Color(.75f, .79f, .84f), TextAlignmentOptions.Left);
            m_Bin = WorldCanvas.AddText(card, "", new Rect(64f, 160f, 610f, 100f), 46f, Color.white, TextAlignmentOptions.Left);
            tablet.SetCard(card);
            m_Card = card.gameObject;
            m_Card.SetActive(false);
        }

        void OnEnable()
        {
            WasteItem.AnyGrabbed += Show;
            WasteItem.AnyReleased += Hide;
        }

        void OnDisable()
        {
            WasteItem.AnyGrabbed -= Show;
            WasteItem.AnyReleased -= Hide;
        }

        void Show(WasteItem item)
        {
            if (m_Card == null)
                return;
            m_Item = item;
            m_Title.text = $"<b>{item.displayName}</b>";
            m_Material.text = item.materialDescription;
            m_Bin.text = $"Goes in: <b>{item.category.BinName()}</b> ({item.category.DisplayName()})";
            m_BinChip.color = item.category.BinColour();
            m_Card.SetActive(true);
        }

        void Hide(WasteItem item)
        {
            if (item != m_Item)
                return;
            Clear();
        }

        void Clear()
        {
            m_Item = null;
            if (m_Card != null)
                m_Card.SetActive(false);
        }

        void LateUpdate()
        {
            // The bin can swallow the item while it is still held.
            if (m_Card != null && m_Card.activeSelf && (m_Item == null || !m_Item.gameObject.activeInHierarchy))
                Clear();
        }
    }
}
