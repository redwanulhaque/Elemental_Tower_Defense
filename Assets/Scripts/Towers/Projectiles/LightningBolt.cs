using UnityEngine;

// A short-lived jagged lightning bolt between two points. It re-jags a few times while it flickers and fades.
// Create with LightningBolt.Spawn; it cleans itself up.
[RequireComponent(typeof(LineRenderer))]
public class LightningBolt : MonoBehaviour
{
    private const int Points = 12;

    private LineRenderer line;
    private Vector3 from, to;
    private float width;
    private float lifetime;
    private float age;
    private float rejagTimer;

    public static LightningBolt Spawn(Vector3 from, Vector3 to, Material material, Color color, float width, float lifetime)
    {
        var go = new GameObject("Lightning Bolt");
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = true;
        line.positionCount = Points;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.startColor = line.endColor = color;

        var bolt = go.AddComponent<LightningBolt>();
        bolt.line = line;
        bolt.from = from;
        bolt.to = to;
        bolt.width = width;
        bolt.lifetime = Mathf.Max(0.05f, lifetime);
        bolt.Jag();
        return bolt;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        rejagTimer -= Time.deltaTime;
        if (rejagTimer <= 0f)
            Jag();

        // Bright flash, then thin out.
        float k = age / lifetime;
        line.widthMultiplier = width * (1f - k * k) * (0.7f + Random.value * 0.6f);
    }

    private void Jag()
    {
        rejagTimer = 0.05f;
        var dir = to - from;
        float length = dir.magnitude;
        var side = Vector3.Cross(dir.normalized, Vector3.up);
        if (side.sqrMagnitude < 0.01f)
            side = Vector3.right;
        side.Normalize();
        var other = Vector3.Cross(dir.normalized, side);

        for (int i = 0; i < Points; i++)
        {
            float t = i / (Points - 1f);
            var p = Vector3.Lerp(from, to, t);
            if (i > 0 && i < Points - 1)
            {
                // Bigger kinks in the middle, pinned at both ends.
                float amp = length * 0.07f * Mathf.Sin(t * Mathf.PI);
                p += side * Random.Range(-amp, amp) + other * Random.Range(-amp, amp);
            }
            line.SetPosition(i, p);
        }
    }
}
