using UnityEngine;

// Background music: loops Resources/Music/background_music from the moment the game starts. It survives scene
// reloads (Play Again doesn't restart the song), fades in at the start, and drops to a quieter level while the
// game is paused or the game over screen is up. Creates itself; nothing to set up in the scene.
public class MusicPlayer : MonoBehaviour
{
    private const string ClipPath = "Music/background_music";
    public static float Volume = 0.35f;
    private const float DuckedShare = 0.4f;   // share of Volume while paused / game over
    private const float FadeSpeed = 0.6f;     // volume units per second

    private static MusicPlayer instance;
    private AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (instance != null)
            return;
        var clip = Resources.Load<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogWarning("MusicPlayer: no clip at Resources/" + ClipPath + ".");
            return;
        }

        var go = new GameObject("Music");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MusicPlayer>();
        instance.source = go.AddComponent<AudioSource>();
        instance.source.clip = clip;
        instance.source.loop = true;
        instance.source.playOnAwake = false;
        instance.source.spatialBlend = 0f;
        instance.source.priority = 0; // never cut off by sound effects
        instance.source.volume = 0f;
        instance.source.Play();
    }

    private void Update()
    {
        bool ducked = PauseButton.IsPaused || GameOverScreen.IsShown;
        float target = Volume * (ducked ? DuckedShare : 1f);
        // Unscaled: the game is frozen (timeScale 0) while paused or on the game over screen.
        source.volume = Mathf.MoveTowards(source.volume, target, FadeSpeed * Time.unscaledDeltaTime);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}
