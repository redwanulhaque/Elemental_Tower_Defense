using UnityEngine;

// Burning status on a balloon: deals damage every tick until it runs out.
// Added to a balloon the first time it is set alight (see Apply). Touching lava again refreshes the burn
// instead of stacking a second one, so a balloon only ever burns once at a time.
[DisallowMultipleComponent]
public class BalloonBurn : MonoBehaviour
{
    // Balloons float with their body about this far above their pivot (matches the projectiles).
    private const float BalloonBodyHeight = 1f;

    private BalloonPathFollower balloon;
    private int damagePerTick;
    private float tickInterval;
    private float tickTimer;
    private float remaining;
    private GameObject effect;

    public bool IsBurning => enabled && remaining > 0f;

    // Sets 'target' alight, or tops its burn back up if it is already burning.
    public static void Apply(BalloonPathFollower target, int damage, float interval, float duration, GameObject effectPrefab)
    {
        if (target == null || target.IsRemoved || damage <= 0 || duration <= 0f)
            return;

        var burn = target.GetComponent<BalloonBurn>();
        if (burn == null)
            burn = target.gameObject.AddComponent<BalloonBurn>();
        burn.Ignite(target, damage, interval, duration, effectPrefab);
    }

    private void Ignite(BalloonPathFollower target, int damage, float interval, float duration, GameObject effectPrefab)
    {
        balloon = target;
        bool wasBurning = IsBurning;
        enabled = true;

        remaining = Mathf.Max(remaining, duration);
        damagePerTick = wasBurning ? Mathf.Max(damagePerTick, damage) : damage;
        tickInterval = Mathf.Max(0.05f, interval);
        if (!wasBurning)
        {
            tickTimer = tickInterval;
            Sfx.Play("burn_ignite", 0.3f, 0.1f);
        }

        if (effect == null && effectPrefab != null)
        {
            effect = Instantiate(effectPrefab, transform);
            effect.transform.localPosition = Vector3.up * BalloonBodyHeight;
            effect.transform.localRotation = Quaternion.identity;
        }
    }

    private void Update()
    {
        if (balloon == null || balloon.IsRemoved)
            return;

        remaining -= Time.deltaTime;
        tickTimer -= Time.deltaTime;

        // Tick before checking the timer so the last tick of a burn still lands.
        if (tickTimer <= 0f)
        {
            tickTimer += tickInterval;
            balloon.TakeDamage(damagePerTick);
            if (balloon == null || balloon.IsRemoved)
                return;
        }

        if (remaining <= 0f)
            Extinguish();
    }

    private void Extinguish()
    {
        remaining = 0f;
        damagePerTick = 0;
        enabled = false;
        if (effect != null)
            Destroy(effect);
        effect = null;
    }
}
