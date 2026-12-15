using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseArrest.MenuUI
{
    /// <summary>Short-lived 2D UI audio that survives a button-triggered scene change.</summary>
    public sealed class MenuClickAudio : MonoBehaviour
    {
        private static MenuClickAudio instance;
        private AudioSource source;
        private AudioListener fallbackListener;
        private float expiresAt;
        private float playbackEndsAt;
        private float nextAllowedAt;
        private const float MinimumClickInterval = .3f;

        public static float Play()
        {
            if (!Application.isPlaying) return 0;
            float now = Time.realtimeSinceStartup;
            // A rapid second press shares the current sound instead of stacking it.
            // Return remaining audio time so scene changes still wait appropriately.
            if (instance != null && now < instance.nextAllowedAt)
                return Mathf.Max(0, instance.playbackEndsAt - now);
            var clip = Resources.Load<AudioClip>("MenuUIAudio/button_click");
            if (clip == null) return 0;
            if (instance == null)
            {
                var player = new GameObject("Menu Button Click Audio");
                instance = player.AddComponent<MenuClickAudio>();
                instance.source = player.AddComponent<AudioSource>();
                instance.source.playOnAwake = false;
                instance.source.spatialBlend = 0;
                RefreshVolume();
                instance.source.ignoreListenerPause = true;
                instance.fallbackListener = player.AddComponent<AudioListener>();
                instance.RefreshListener();
                SceneManager.sceneLoaded += instance.OnSceneLoaded;
                DontDestroyOnLoad(player);
            }
            instance.playbackEndsAt = now + clip.length;
            instance.nextAllowedAt = now + Mathf.Max(MinimumClickInterval, clip.length);
            instance.expiresAt = Mathf.Max(instance.playbackEndsAt + .1f, instance.nextAllowedAt + .05f);
            instance.source.PlayOneShot(clip);
            return clip.length;
        }

        internal static void RefreshVolume()
        {
            if (instance != null) instance.source.volume = .8f * SettingsScreen.SfxVolume;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RefreshListener();

        private void RefreshListener()
        {
            // Never disable or reconfigure another scene's listener. The loading
            // scene has none, so use a temporary listener only while it is needed.
            bool hasSceneListener = false;
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (listener != fallbackListener && listener.isActiveAndEnabled)
                    hasSceneListener = true;
            fallbackListener.enabled = !hasSceneListener;
        }

        private void Update()
        {
            RefreshListener();
            if (Time.realtimeSinceStartup >= expiresAt) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }
    }
}
