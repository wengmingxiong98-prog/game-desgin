using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(AudioSource))]
internal sealed class FKeyAudio : MonoBehaviour
{
    private AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
    }

    private static void Install(Scene scene, LoadSceneMode _)
    {
        if (scene.path != "Assets/Scenes/Level1.unity" &&
            scene.path != "Assets/Scenes/L2_House.unity" &&
            scene.path != "Assets/Scenes/L3_Countermeasures.unity")
            return;

        var player = new GameObject("F Key SFX");
        SceneManager.MoveGameObjectToScene(player, scene);
        player.AddComponent<FKeyAudio>();
    }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.clip = Resources.Load<AudioClip>("GameplaySfx/f_button");
    }

    private void Update()
    {
        if (Keyboard.current?.fKey.wasPressedThisFrame != true || source.clip == null)
            return;

        source.volume = SettingsScreen.SfxVolume;
        if (source.volume > 0f) source.Play();
    }
}