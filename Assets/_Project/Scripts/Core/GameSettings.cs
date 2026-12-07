using System;
using UnityEngine;

namespace ArcaneRestoration
{
    /// <summary>
    /// Player options, kept between sessions in PlayerPrefs. Changed from the start menu and the wrist menu.
    /// </summary>
    public static class GameSettings
    {
        public enum TrashAmount { Few, Normal, Lots }

        /// <summary>Raised after any setting changes.</summary>
        public static event Action Changed;

        const string k_Prefix = "ArcaneRestoration.";

        /// <summary>How much trash the plaza starts with.</summary>
        public static TrashAmount trashAmount
        {
            get => (TrashAmount)Mathf.Clamp(GetInt("TrashAmount", (int)TrashAmount.Few), 0, 2);
            set => SetInt("TrashAmount", (int)value);
        }

        /// <summary>Number of waste items for the current <see cref="trashAmount"/>.</summary>
        public static int trashCount => TrashCountFor(trashAmount);

        public static int TrashCountFor(TrashAmount amount) => amount switch
        {
            TrashAmount.Few => 24,
            TrashAmount.Normal => 36,
            _ => 48,
        };

        /// <summary>Number of residents living around the plaza (0, 4 or 8). The key changed when the
        /// options went down from 0 / 10 / 20, so an old saved 20 doesn't stick.</summary>
        public static int residents
        {
            get => Mathf.Clamp(GetInt("ResidentCount", 4), 0, 8);
            set => SetInt("ResidentCount", Mathf.Clamp(value, 0, 8));
        }

        /// <summary>Play the tutorial before the game.</summary>
        public static bool tutorial
        {
            get => GetInt("Tutorial", 1) != 0;
            set => SetInt("Tutorial", value ? 1 : 0);
        }

        /// <summary>Show hints (glowing bins, reminder messages).</summary>
        public static bool hints
        {
            get => GetInt("Hints", 1) != 0;
            set => SetInt("Hints", value ? 1 : 0);
        }

        /// <summary>Smooth turn (true) or snap turn (false).</summary>
        public static bool smoothTurn
        {
            get => GetInt("SmoothTurn", 1) != 0;
            set => SetInt("SmoothTurn", value ? 1 : 0);
        }

        /// <summary>Comfort vignette while moving and turning.</summary>
        public static bool vignette
        {
            get => GetInt("Vignette", 0) != 0;
            set => SetInt("Vignette", value ? 1 : 0);
        }

        static int GetInt(string key, int defaultValue) => PlayerPrefs.GetInt(k_Prefix + key, defaultValue);

        static void SetInt(string key, int value)
        {
            if (PlayerPrefs.HasKey(k_Prefix + key) && PlayerPrefs.GetInt(k_Prefix + key) == value)
                return;
            PlayerPrefs.SetInt(k_Prefix + key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;
    }
}
