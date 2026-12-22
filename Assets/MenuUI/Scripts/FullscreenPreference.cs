using UnityEngine;

namespace HouseArrest.MenuUI
{
    internal static class FullscreenPreference
    {
        private const string Key = "HouseArrest.Fullscreen";
#if UNITY_WEBGL && !UNITY_EDITOR
        // Browsers always start windowed and Esc leaves fullscreen, so show the real state.
        public static bool Read() => Screen.fullScreen;
#else
        public static bool Read() => PlayerPrefs.GetInt(Key, Screen.fullScreen ? 1 : 0) != 0;
#endif
        public static void Save(bool fullscreen) => PlayerPrefs.SetInt(Key, fullscreen ? 1 : 0);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplySavedChoice()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (PlayerPrefs.HasKey(Key))
                Screen.fullScreenMode = Read() ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
#endif
        }
    }
}
