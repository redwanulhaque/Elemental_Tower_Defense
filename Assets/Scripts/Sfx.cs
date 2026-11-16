using System.Collections.Generic;
using UnityEngine;

// Plays one-shot sound effects by name, e.g. Sfx.Play("earth_impact").
// Clips are loaded from Resources/Sfx/<name>. Each play gets a little random pitch so repeats don't sound
// identical, and the same sound is limited to a few overlapping copies (and can't restart within a few
// milliseconds), so a whole wave being hit at once doesn't turn into a wall of noise.
public static class Sfx
{
    private const int MaxVoicesPerClip = 3;
    private const float MinGap = 0.04f;   // seconds between two starts of the same clip
    private const int PoolSize = 16;
    public static float MasterVolume = 0.8f;

    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    private static readonly List<AudioSource> pool = new List<AudioSource>();
    private static GameObject host;

    public static void Play(string name, float volume = 1f, float pitchJitter = 0.06f)
    {
        var clip = Load(name);
        if (clip == null)
            return;

        // Unscaled time: works the same at 1x/2x/3x game speed.
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(name, out float last) && now - last < MinGap)
            return;

        EnsurePool();
        int playing = 0;
        AudioSource free = null;
        foreach (var source in pool)
        {
            if (source.isPlaying)
            {
                if (source.clip == clip)
                    playing++;
            }
            else if (free == null)
            {
                free = source;
            }
        }
        if (playing >= MaxVoicesPerClip || free == null)
            return;

        lastPlayed[name] = now;
        free.clip = clip;
        free.volume = Mathf.Clamp01(volume * MasterVolume);
        free.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        free.Play();
    }

    private static AudioClip Load(string name)
    {
        if (!clips.TryGetValue(name, out var clip))
        {
            clip = Resources.Load<AudioClip>("Sfx/" + name);
            if (clip == null)
                Debug.LogWarning("Sfx: no sound named '" + name + "' in Resources/Sfx.");
            clips[name] = clip;
        }
        return clip;
    }

    private static void EnsurePool()
    {
        // The host is destroyed with the scene (e.g. on Play Again), so rebuild it when needed.
        if (host != null)
            return;
        pool.Clear();
        host = new GameObject("Sfx");
        for (int i = 0; i < PoolSize; i++)
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D: the camera looks down on the whole map
        }
        pool.AddRange(host.GetComponents<AudioSource>());
    }
}
