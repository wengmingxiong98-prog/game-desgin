using UnityEngine;

namespace HouseArrest.MenuUI
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class MenuMusicVolume : MonoBehaviour
    {
        [SerializeField, Range(0, 1)] private float baseVolume = 1f;

        private void OnEnable() => ApplyVolume();

        private void ApplyVolume() => GetComponent<AudioSource>().volume = baseVolume * SettingsScreen.MusicVolume;

        internal static void RefreshAll()
        {
            foreach (var music in FindObjectsByType<MenuMusicVolume>(FindObjectsSortMode.None))
                music.ApplyVolume();
        }
    }
}
