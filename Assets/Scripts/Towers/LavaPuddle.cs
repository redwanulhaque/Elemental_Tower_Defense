using System;
using UnityEngine;

// A pool of lava left on the road by the Fire Elemental. Every balloon that passes over it catches fire
// (see BalloonBurn) and keeps burning for a while after it leaves. The pool cools and shrinks away after its lifetime.
public class LavaPuddle : MonoBehaviour
{
    [Serializable]
    public struct BurnSettings
    {
        [Min(1)] public int damagePerTick;
        [Min(0.05f)] public float tickInterval;
        [Tooltip("How long a balloon keeps burning after it last touched the lava.")]
        [Min(0.1f)] public float duration;
    }

    [SerializeField] private Transform visual;
    [Tooltip("Burning radius in world units, measured flat on the ground.")]
    [SerializeField, Min(0.1f)] private float radius = 0.7f;
    [SerializeField, Min(0.01f)] private float growTime = 0.25f;
    [SerializeField, Min(0.01f)] private float fadeTime = 0.8f;
    [SerializeField] private float pulseAmount = 0.04f;

    private BurnSettings burn;
    private GameObject burnEffect;
    private float lifetime = 5f;
    private float age;
    private Vector3 visualScale = Vector3.one;
    private float seed;
    private AudioSource bubbling;

    private const float BubbleVolume = 0.18f;

    public float Radius => radius;

    // True until the pool has started cooling.
    public bool IsHot => age < lifetime - fadeTime;

    private void Awake()
    {
        if (visual != null)
            visualScale = visual.localScale;
        seed = UnityEngine.Random.Range(0f, 100f);
        transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        ApplyScale(0f);

        // Quiet bubbling for as long as the pool is out; it fades as the lava cools.
        var clip = Resources.Load<AudioClip>("Sfx/lava_bubble");
        if (clip != null)
        {
            bubbling = gameObject.AddComponent<AudioSource>();
            bubbling.clip = clip;
            bubbling.loop = true;
            bubbling.playOnAwake = false;
            bubbling.spatialBlend = 0f;
            bubbling.volume = 0f;
            bubbling.pitch = UnityEngine.Random.Range(0.9f, 1.1f);
            bubbling.time = UnityEngine.Random.Range(0f, clip.length * 0.9f); // pools don't bubble in sync
            bubbling.Play();
        }
    }

    public void Init(BurnSettings settings, float life, GameObject burnEffectPrefab)
    {
        burn = settings;
        lifetime = Mathf.Max(fadeTime + growTime, life);
        burnEffect = burnEffectPrefab;
    }

    // Starts cooling now (used when a tower has too many pools out).
    public void Expire() => age = Mathf.Max(age, lifetime - fadeTime);

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        float grow = Mathf.SmoothStep(0f, 1f, age / growTime);
        float fade = 1f - Mathf.Clamp01((age - (lifetime - fadeTime)) / fadeTime);
        float size = grow * Mathf.Sqrt(fade);
        ApplyScale(size);
        if (bubbling != null)
            bubbling.volume = BubbleVolume * Sfx.MasterVolume * size;

        // Cooling lava stops burning once it has mostly crusted over.
        if (fade < 0.35f)
            return;

        float r = radius * size;
        float rSqr = r * r;
        var center = transform.position;
        foreach (var balloon in BalloonPathFollower.Active)
        {
            if (balloon == null || balloon.IsRemoved)
                continue;
            var offset = balloon.transform.position - center;
            offset.y = 0f;
            if (offset.sqrMagnitude <= rSqr)
                BalloonBurn.Apply(balloon, burn.damagePerTick, burn.tickInterval, burn.duration, burnEffect);
        }
    }

    // True if 'p' (flat) lies inside this pool.
    public bool Covers(Vector3 p)
    {
        var offset = p - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= radius * radius;
    }

    private void ApplyScale(float size)
    {
        if (visual == null)
            return;
        float pulse = 1f + (Mathf.PerlinNoise(seed, Time.time * 1.7f) - 0.5f) * 2f * pulseAmount;
        var s = visualScale * size * pulse;
        s.y = visualScale.y;
        visual.localScale = s;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.8f);
        const int segments = 32;
        var c = transform.position;
        var prev = c + new Vector3(radius, 0.05f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var next = c + new Vector3(Mathf.Cos(a) * radius, 0.05f, Mathf.Sin(a) * radius);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}
