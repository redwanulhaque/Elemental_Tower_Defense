using UnityEngine;

// Decorative lava pond: bubbles swell and pop at random spots on the surface, and the glow flickers.
public class LavaPond : MonoBehaviour
{
    [SerializeField] private Light glow;
    [SerializeField] private Transform[] bubbles;
    [Tooltip("Half-size of the lava surface (local units) that bubbles may appear in.")]
    [SerializeField] private Vector2 surfaceExtents = new Vector2(1.2f, 0.95f);
    [SerializeField] private float surfaceHeight = 0.09f;
    [SerializeField] private Vector2 bubbleLifetime = new Vector2(1.2f, 2.6f);
    [SerializeField] private Vector2 bubbleSize = new Vector2(0.12f, 0.26f);
    [SerializeField] private float flickerSpeed = 1.6f;
    [SerializeField, Range(0f, 1f)] private float flickerAmount = 0.3f;

    private float[] age;
    private float[] life;
    private float[] size;
    private float baseIntensity;
    private float seed;

    private void Awake()
    {
        seed = Random.Range(0f, 100f);
        if (glow != null)
            baseIntensity = glow.intensity;

        int n = bubbles != null ? bubbles.Length : 0;
        age = new float[n];
        life = new float[n];
        size = new float[n];
        for (int i = 0; i < n; i++)
        {
            Respawn(i);
            age[i] = Random.Range(0f, life[i]); // start mid-cycle so they don't all pop together
        }
    }

    private void Update()
    {
        if (glow != null)
        {
            float n = Mathf.PerlinNoise(seed, Time.time * flickerSpeed);
            glow.intensity = baseIntensity * (1f - flickerAmount + n * flickerAmount * 2f);
        }

        for (int i = 0; i < age.Length; i++)
        {
            age[i] += Time.deltaTime;
            float t = age[i] / life[i];
            if (t >= 1f)
            {
                Respawn(i);
                t = 0f;
            }
            // Swell slowly, then pop quickly.
            float s = t < 0.85f ? Mathf.SmoothStep(0f, 1f, t / 0.85f) : Mathf.Lerp(1.15f, 0f, (t - 0.85f) / 0.15f);
            bubbles[i].localScale = new Vector3(size[i], size[i] * 0.6f, size[i]) * s;
        }
    }

    private void Respawn(int i)
    {
        // Random point inside the surface ellipse, kept away from the rim.
        var p = Random.insideUnitCircle * 0.75f;
        bubbles[i].localPosition = new Vector3(p.x * surfaceExtents.x, surfaceHeight, p.y * surfaceExtents.y);
        life[i] = Random.Range(bubbleLifetime.x, bubbleLifetime.y);
        size[i] = Random.Range(bubbleSize.x, bubbleSize.y);
        age[i] = 0f;
        bubbles[i].localScale = Vector3.zero;
    }
}
