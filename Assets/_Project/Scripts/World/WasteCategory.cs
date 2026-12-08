using UnityEngine;

namespace ArcaneRestoration.World
{
    public enum WasteCategory
    {
        Packaging,
        Paper,
        Glass,
        Organic,
        Undifferentiated,
    }

    public static class WasteCategoryInfo
    {
        public static Color BinColour(this WasteCategory category) => category switch
        {
            WasteCategory.Packaging => new Color(0.99f, 0.80f, 0.10f),
            WasteCategory.Paper => new Color(0.13f, 0.42f, 0.86f),
            WasteCategory.Glass => new Color(0.16f, 0.62f, 0.27f),
            WasteCategory.Organic => new Color(0.50f, 0.32f, 0.17f),
            _ => new Color(0.42f, 0.44f, 0.47f),
        };

        public static string BinName(this WasteCategory category) => category switch
        {
            WasteCategory.Packaging => "Yellow bin",
            WasteCategory.Paper => "Blue bin",
            WasteCategory.Glass => "Green bin",
            WasteCategory.Organic => "Brown bin",
            _ => "Grey bin",
        };

        public static string DisplayName(this WasteCategory category) => category switch
        {
            WasteCategory.Packaging => "Packaging",
            WasteCategory.Paper => "Paper & cardboard",
            WasteCategory.Glass => "Glass",
            WasteCategory.Organic => "Organic",
            _ => "Undifferentiated",
        };
    }
}
