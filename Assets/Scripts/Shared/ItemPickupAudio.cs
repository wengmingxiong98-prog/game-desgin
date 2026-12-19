using HouseArrest.MenuUI;
using UnityEngine;

internal static class ItemPickupAudio
{
    private static AudioClip pickupClip;
    private static AudioClip transferClip;
    private static AudioSource source;
    private static int lastPlayedFrame;

    internal static void Play() => Play(ref pickupClip, "GameplaySfx/item_pickup");

    internal static void PlayTransfer() => Play(ref transferClip, "GameplaySfx/item_transfer");

    private static void Play(ref AudioClip clip, string path)
    {
        if (!Application.isPlaying) return;
        float volume = Mathf.Clamp01(SettingsScreen.SfxVolume * 1.25f);
        if (volume <= 0) return;

        // A single pickup action can add multiple units to the backpack.
        if (source != null && lastPlayedFrame == Time.frameCount) return;
        if (clip == null) clip = Resources.Load<AudioClip>(path);
        if (clip == null) return;

        if (source == null)
        {
            source = new GameObject("Item Pickup SFX").AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
        }

        source.PlayOneShot(clip, volume);
        lastPlayedFrame = Time.frameCount;
    }
}