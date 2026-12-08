using ArcaneRestoration.World;
using UnityEngine;

namespace ArcaneRestoration.UI
{
    /// <summary>
    /// With hints on, the first few times the player lifts an item, the matching bins nearby pulse in their colour,
    /// so a new player learns to read the bin colours.
    /// </summary>
    [DisallowMultipleComponent]
    public class SortHints : MonoBehaviour
    {
        [Tooltip("Hints stop after this many correct sorts.")]
        [SerializeField, Min(0)] int m_HintedSorts = 3;
        [Tooltip("Only bins this close to the item pulse, in metres.")]
        [SerializeField] float m_Radius = 15f;

        void OnEnable() => WasteItem.AnyGrabbed += OnGrabbed;

        void OnDisable() => WasteItem.AnyGrabbed -= OnGrabbed;

        void OnGrabbed(WasteItem item)
        {
            if (!GameSettings.hints || CityCleanlinessManager.correctSorts >= m_HintedSorts)
                return;
            float radiusSqr = m_Radius * m_Radius;
            Color colour = item.category.BinColour() * 1.6f;
            foreach (var bin in FindObjectsByType<RecyclingBin>(FindObjectsInactive.Exclude))
                if (bin.accepts == item.category && (bin.transform.position - item.transform.position).sqrMagnitude <= radiusSqr)
                    bin.Tint(colour, 1.2f, 2);
        }
    }
}
