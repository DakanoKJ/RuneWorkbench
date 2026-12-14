using System;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Постоянное хранилище настроек звука, обучения и рекордов игрока в PlayerPrefs.
    /// Работает без выделения памяти и синхронизирует меню настроек, аудио и обучающий контур.
    /// </summary>
    public static class GameSettingsStore
    {
        private const string KeySfxVolume = "RW_SfxVolume";
        private const string KeyMusicVolume = "RW_MusicVolume";
        private const string KeyMuted = "RW_Muted";
        private const string KeyTutorial = "RW_TutorialEnabled";
        private const string KeyBestCurrency = "RW_BestCurrency";
        private const string KeyBestOrders = "RW_BestOrders";

        public static event Action SettingsChanged;

        public static float SfxVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVolume, 0.85f));
            set
            {
                float v = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(KeySfxVolume, v);
                PlayerPrefs.Save();
                SettingsChanged?.Invoke();
            }
        }

        public static float MusicVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVolume, 0.25f));
            set
            {
                float v = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(KeyMusicVolume, v);
                PlayerPrefs.Save();
                SettingsChanged?.Invoke();
            }
        }

        public static bool IsMuted
        {
            get => PlayerPrefs.GetInt(KeyMuted, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(KeyMuted, value ? 1 : 0);
                PlayerPrefs.Save();
                SettingsChanged?.Invoke();
            }
        }

        public static bool TutorialEnabled
        {
            get => PlayerPrefs.GetInt(KeyTutorial, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(KeyTutorial, value ? 1 : 0);
                PlayerPrefs.Save();
                SettingsChanged?.Invoke();
            }
        }

        public static int BestCurrency => PlayerPrefs.GetInt(KeyBestCurrency, 0);
        public static int BestOrders => PlayerPrefs.GetInt(KeyBestOrders, 0);

        public static void RecordProgress(int currency, int completedOrders)
        {
            bool changed = false;
            if (currency > BestCurrency)
            {
                PlayerPrefs.SetInt(KeyBestCurrency, currency);
                changed = true;
            }

            if (completedOrders > BestOrders)
            {
                PlayerPrefs.SetInt(KeyBestOrders, completedOrders);
                changed = true;
            }

            if (changed)
            {
                PlayerPrefs.Save();
            }
        }
    }
}
