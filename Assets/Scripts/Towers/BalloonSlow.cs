using UnityEngine;

// Frozen status on a balloon: moves at a fraction of its speed until it thaws. Deals no damage.
// A duration of float.PositiveInfinity freezes it for good (until it is popped or escapes).
// Added the first time a balloon is hit by ice (see Apply). Another hit refreshes the timer and keeps the
// strongest slow; slows never stack on top of each other.
[DisallowMultipleComponent]
public class BalloonSlow : MonoBehaviour
{
    // Balloons float with their body about this far above their pivot (matches the projectiles).
    private const float BalloonBodyHeight = 1f;

    private BalloonPathFollower balloon;
    private float factor = 1f;
    private float remaining;
    private GameObject effect;

    public bool IsSlowed => enabled && remaining > 0f;

    // Seconds of slow left (0 if not slowed).
    public float Remaining => IsSlowed ? remaining : 0f;

    // How much time is left on 'target's slow, for towers choosing who to freeze next.
    public static float RemainingOn(BalloonPathFollower target)
    {
        if (target == null)
            return 0f;
        var slow = target.GetComponent<BalloonSlow>();
        return slow != null ? slow.Remaining : 0f;
    }

    // Slows 'target' to 'speedFactor' of its speed (0.5 = half) for 'duration' seconds.
    public static void Apply(BalloonPathFollower target, float speedFactor, float duration, GameObject effectPrefab)
    {
        if (target == null || target.IsRemoved || duration <= 0f)
            return;

        var slow = target.GetComponent<BalloonSlow>();
        if (slow == null)
            slow = target.gameObject.AddComponent<BalloonSlow>();
        slow.Freeze(target, speedFactor, duration, effectPrefab);
    }

    private void Freeze(BalloonPathFollower target, float speedFactor, float duration, GameObject effectPrefab)
    {
        balloon = target;
        speedFactor = Mathf.Clamp(speedFactor, 0.05f, 1f);
        if (!IsSlowed)
            Sfx.Play("freeze", 0.3f, 0.1f);
        factor = IsSlowed ? Mathf.Min(factor, speedFactor) : speedFactor;
        remaining = Mathf.Max(remaining, duration);
        enabled = true;
        balloon.SpeedMultiplier = factor;

        if (effect == null && effectPrefab != null)
        {
            effect = Instantiate(effectPrefab, transform);
            effect.transform.localPosition = Vector3.up * BalloonBodyHeight * 0.55f;
            effect.transform.localRotation = Quaternion.identity;
        }
    }

    private void Update()
    {
        if (balloon == null || balloon.IsRemoved)
            return;

        remaining -= Time.deltaTime;
        if (effect != null)
            effect.transform.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
        if (remaining <= 0f)
            Thaw();
    }

    private void Thaw()
    {
        remaining = 0f;
        factor = 1f;
        enabled = false;
        if (balloon != null)
            balloon.SpeedMultiplier = 1f;
        if (effect != null)
            Destroy(effect);
        effect = null;
    }
}
