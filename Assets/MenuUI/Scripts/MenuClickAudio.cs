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

        public static float Play()
        {
            if (!Application.isPlaying) return 0;
            var clip = Resources.Load<AudioClip>("MenuUIAudio/button_click");
            if (clip == null) return 0;
            if (instance == null)
            {
                var player = new GameObject("Menu Button Click Audio");
                instance = player.AddComponent<MenuClickAudio>();
                instance.source = player.AddComponent<AudioSource>();
                instance.source.playOnAwake = false;
                instance.source.spatialBlend = 0;
                instance.source.volume = .8f;
                instance.source.ignoreListenerPause = true;
                instance.fallbackListener = player.AddComponent<AudioListener>();
                instance.RefreshListener();
                SceneManager.sceneLoaded += instance.OnSceneLoaded;
                DontDestroyOnLoad(player);
            }
            instance.expiresAt = Time.realtimeSinceStartup + clip.length + .1f;
            instance.source.PlayOneShot(clip);
            return clip.length;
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
