using UnityEngine;

namespace HouseArrest.MenuUI
{
    internal static class FullscreenPreference
    {
        private const string Key = "HouseArrest.Fullscreen";
        public static bool Read() => PlayerPrefs.GetInt(Key, Screen.fullScreen ? 1 : 0) != 0;
        public static void Save(bool fullscreen) => PlayerPrefs.SetInt(Key, fullscreen ? 1 : 0);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplySavedChoice()
        {
            if (PlayerPrefs.HasKey(Key))
                Screen.fullScreenMode = Read() ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }
    }
}
