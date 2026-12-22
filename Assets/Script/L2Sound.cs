using UnityEngine;

// Simple 2D sounds: volume falls off with distance to the player (no 3D audio needed)
// and always follows the SFX slider in Settings, also for sounds that are already playing.
public sealed class L2Sound : MonoBehaviour
{
    public float hearDistance = 12f;
    AudioSource loop, shots;
    Transform listener;

    void Awake()
    {
        loop = gameObject.AddComponent<AudioSource>();
        loop.loop = true; loop.playOnAwake = false; loop.spatialBlend = 0;
        shots = gameObject.AddComponent<AudioSource>();
        shots.playOnAwake = false; shots.spatialBlend = 0;
    }

    float Falloff()
    {
        if (listener == null) { var p = FindFirstObjectByType<L2FrontDoorRoute>(); listener = p != null ? p.transform : null; }
        if (listener == null) return 1;
        bool sameFloor = L2Floors.Current == "" || L2Floors.CountsOn(this, L2Floors.Current);
        if (!sameFloor) return 0;
        return Mathf.Clamp01(1 - Vector2.Distance(listener.position, transform.position) / hearDistance);
    }

    public void Loop(AudioClip clip, float volume = 1)
    {
        if (clip == null) { Stop(); return; }
        baseVolume = volume;
        ApplyVolume();
        if (loop.clip != clip) { loop.clip = clip; loop.Play(); }
        else if (!loop.isPlaying) loop.Play();
    }

    public void Stop() { if (loop.isPlaying) loop.Stop(); loop.clip = null; }

    public void Once(AudioClip clip, float volume = 1)
    {
        if (clip == null) return;
        ApplyVolume();
        if (shots.volume > 0) shots.PlayOneShot(clip, volume * Falloff());
    }

    float baseVolume = 1;
    void Update() => ApplyVolume();

    void ApplyVolume()
    {
        float sfx = Mathf.Clamp01(HouseArrest.MenuUI.SettingsScreen.SfxVolume);
        shots.volume = sfx;
        loop.volume = baseVolume * Falloff() * sfx;
    }
}
