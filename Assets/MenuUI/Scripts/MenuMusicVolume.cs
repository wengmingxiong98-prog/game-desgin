using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseArrest.MenuUI
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class MenuMusicVolume : MonoBehaviour
    {
        private const string MenuFolder = "Assets/MenuUI/Scenes/";
        private static AudioSource menuMusic;
        private static AudioListener menuListener;

        [SerializeField, Range(0, 1)] private float baseVolume = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneMusic()
        {
            menuMusic = null;
            menuListener = null;
            SceneManager.sceneLoaded -= StartSceneMusic;
            SceneManager.sceneLoaded += StartSceneMusic;
        }

        private static void StartSceneMusic(Scene scene, LoadSceneMode mode)
        {
            switch (scene.path)
            {
                case MenuFolder + "MainMenu.unity":
                case "Assets/Scenes/MainMenu.unity":
                case MenuFolder + "CharacterSelection.unity":
                case MenuFolder + "LevelSelection.unity":
                    if (menuMusic == null)
                    {
                        menuMusic = CreateSource("pixel_dreams", scene);
                        if (menuMusic == null) return;
                        DontDestroyOnLoad(menuMusic.gameObject);
                        menuListener = menuMusic.gameObject.AddComponent<AudioListener>();
                    }
                    UpdateMenuListener();
                    return;
                case MenuFolder + "Credits.unity":
                case MenuFolder + "Settings.unity":
                case MenuFolder + "Loading.unity":
                    UpdateMenuListener();
                    return;
            }

            string track = scene.path switch
            {
                "Assets/Scenes/Level1.unity" => "sneaky_snitch",
                "Assets/Scenes/L2_House.unity" => "low_level_enemy",
                "Assets/Scenes/L3_Countermeasures.unity" => "vs_robbot",
                _ => null
            };
            if (track == null && mode == LoadSceneMode.Additive) return;

            if (menuMusic != null)
            {
                menuMusic.Stop();
                if (menuListener != null) menuListener.enabled = false;
                Destroy(menuMusic.gameObject);
                menuMusic = null;
                menuListener = null;
            }
            if (track != null) CreateSource(track, scene);
        }

        private static void UpdateMenuListener()
        {
            if (menuListener == null) return;
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            {
                if (listener != menuListener && listener.isActiveAndEnabled &&
                    !listener.TryGetComponent<MenuClickAudio>(out _))
                {
                    menuListener.enabled = false;
                    return;
                }
            }
            menuListener.enabled = true;
        }

        private static AudioSource CreateSource(string track, Scene scene)
        {
            var clip = Resources.Load<AudioClip>("SceneMusic/" + track);
            if (clip == null)
            {
                Debug.LogWarning("Background music is missing for " + scene.name);
                return null;
            }

            var player = new GameObject("Background Music");
            SceneManager.MoveGameObjectToScene(player, scene);
            var source = player.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0;
            source.clip = clip;
            var volume = player.AddComponent<MenuMusicVolume>();
            volume.baseVolume = track == "pixel_dreams" ? .55f : .45f;
            volume.ApplyVolume();
            source.Play();
            return source;
        }

        private void OnEnable() => ApplyVolume();

        private void ApplyVolume() => GetComponent<AudioSource>().volume = baseVolume * SettingsScreen.MusicVolume;

        internal static void RefreshAll()
        {
            foreach (var music in FindObjectsByType<MenuMusicVolume>(FindObjectsSortMode.None))
                music.ApplyVolume();
        }
    }
}
