using System.Collections;
using HouseArrest.MenuUI;
using UnityEngine;

internal sealed class LevelSuccessAudio : MonoBehaviour
{
    private static AudioClip clip;

    internal static void Play()
    {
        if (!Application.isPlaying) return;
        float volume = SettingsScreen.SfxVolume;
        if (volume <= 0) return;

        if (clip == null) clip = Resources.Load<AudioClip>("GameplaySfx/level_success");
        if (clip == null) return;

        var player = new GameObject("Level Success Fanfare");
        DontDestroyOnLoad(player);
        var source = player.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        source.clip = clip;
        source.volume = volume;
        source.Play();
        player.AddComponent<LevelSuccessAudio>().StartCoroutine(ReleaseAfterPlayback(clip.length, player));
    }

    private static IEnumerator ReleaseAfterPlayback(float duration, GameObject player)
    {
        yield return new WaitForSecondsRealtime(duration + .2f);
        Destroy(player);
    }
}