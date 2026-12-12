using System;
using UnityEngine;

namespace ArcaneRestoration
{
    public static class GameSettings
    {
        public enum TrashAmount { Few, Normal, Lots, Minimal }

        /// <summary>The job picked in the taxi's newspaper: it sets the trash amount and the number of residents.</summary>
        public enum Difficulty { Easy, Normal, Hard }

        public static event Action Changed;

        const string k_Prefix = "ArcaneRestoration.";

        public static TrashAmount trashAmount
        {
            get => (TrashAmount)Mathf.Clamp(GetInt("TrashAmount", (int)TrashAmount.Few), 0, 3);
            set => SetInt("TrashAmount", (int)value);
        }

        public static int trashCount => TrashCountFor(trashAmount);

        public static int TrashCountFor(TrashAmount amount) => amount switch
        {
            TrashAmount.Minimal => 10,
            TrashAmount.Few => 24,
            TrashAmount.Normal => 36,
            _ => 48,
        };

        public static int residents
        {
            get => Mathf.Clamp(GetInt("ResidentCount", 4), 0, 8);
            set => SetInt("ResidentCount", Mathf.Clamp(value, 0, 8));
        }

        public static TrashAmount TrashFor(Difficulty difficulty) => difficulty switch
        {
            Difficulty.Easy => TrashAmount.Minimal,
            Difficulty.Normal => TrashAmount.Few,
            _ => TrashAmount.Lots,
        };

        public static int ResidentsFor(Difficulty difficulty) => difficulty == Difficulty.Hard ? 8 : 4;

        public static void SetDifficulty(Difficulty difficulty)
        {
            trashAmount = TrashFor(difficulty);
            residents = ResidentsFor(difficulty);
        }

        public static bool tutorial
        {
            get => GetInt("Tutorial", 1) != 0;
            set => SetInt("Tutorial", value ? 1 : 0);
        }

        public static bool hints
        {
            get => GetInt("Hints", 1) != 0;
            set => SetInt("Hints", value ? 1 : 0);
        }

        public static bool smoothTurn
        {
            get => GetInt("SmoothTurn", 1) != 0;
            set => SetInt("SmoothTurn", value ? 1 : 0);
        }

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
