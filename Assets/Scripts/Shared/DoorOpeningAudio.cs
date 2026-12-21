using HouseArrest.MenuUI;
using UnityEngine;

internal static class DoorOpeningAudio
{
    private static AudioClip clip;

    internal static void Play(Vector3 position)
    {
        if (!Application.isPlaying) return;
        float volume = Mathf.Clamp01(SettingsScreen.SfxVolume * 1.25f);
        if (volume <= 0) return;
        if (clip == null) clip = Resources.Load<AudioClip>("GameplaySfx/door_open");
        if (clip == null) return;

        var player = new GameObject("Door SFX");
        player.transform.position = position;
        var source = player.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = 8f;
        source.maxDistance = 30f;
        source.volume = volume;
        source.clip = clip;
        source.Play();
        Object.Destroy(player, clip.length);
    }
}