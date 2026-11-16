using System.Collections.Generic;
using UnityEngine;

// An ice shard hurled by the Water Elemental: homes in on one balloon and freezes it (slows it down). No damage.
public class IceShardProjectile : MonoBehaviour
{
    [SerializeField] private Transform visual;
    [Tooltip("Optional frost trail, left behind to fade out when the shard hits.")]
    [SerializeField] private ParticleSystem trail;
    [Tooltip("Optional burst of ice spawned where the shard shatters.")]
    [SerializeField] private ParticleSystem shatterPrefab;
    [SerializeField] private float spinDegreesPerSecond = 540f;

    // Balloons float with their body about this far above their pivot.
    private const float BalloonBodyHeight = 1f;

    // Shards already on their way to each balloon, so several elementals don't all freeze the same one.
    private static readonly Dictionary<BalloonPathFollower, int> incoming = new Dictionary<BalloonPathFollower, int>();

    private BalloonPathFollower target;
    private Vector3 lastTargetPoint;
    private float speed;
    private float slowFactor;
    private float slowDuration;
    private GameObject frostEffect;
    private float arcHeight;
    private float travelled;
    private Vector3 basePosition;
    private bool counted;

    public static bool IsIncoming(BalloonPathFollower balloon) =>
        balloon != null && incoming.TryGetValue(balloon, out int n) && n > 0;

    public void Launch(BalloonPathFollower targetBalloon, float flySpeed, float speedFactor, float duration, GameObject effectPrefab)
    {
        target = targetBalloon;
        speed = Mathf.Max(0.1f, flySpeed);
        slowFactor = speedFactor;
        slowDuration = duration;
        frostEffect = effectPrefab;
        basePosition = transform.position;
        lastTargetPoint = AimPoint(target);
        arcHeight = Mathf.Clamp(Vector3.Distance(basePosition, lastTargetPoint) * 0.12f, 0.3f, 2f);

        if (target != null)
        {
            incoming.TryGetValue(target, out int n);
            incoming[target] = n + 1;
            counted = true;
        }
    }

    private static Vector3 AimPoint(BalloonPathFollower balloon) =>
        balloon.transform.position + Vector3.up * BalloonBodyHeight * balloon.transform.lossyScale.y;

    private void Update()
    {
        if (target != null && !target.IsRemoved)
            lastTargetPoint = AimPoint(target);

        // Home straight in on the (moving) target, with a shallow arc laid on top.
        float step = speed * Time.deltaTime;
        basePosition = Vector3.MoveTowards(basePosition, lastTargetPoint, step);
        travelled += step;
        float left = Vector3.Distance(basePosition, lastTargetPoint);
        float t = travelled / Mathf.Max(0.0001f, travelled + left);

        var previous = transform.position;
        var position = basePosition + Vector3.up * arcHeight * 4f * t * (1f - t);
        transform.position = position;

        var dir = position - previous;
        if (dir.sqrMagnitude > 0.000001f)
            transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        if (visual != null)
            visual.Rotate(0f, spinDegreesPerSecond * Time.deltaTime, 0f, Space.Self);

        if (left <= 0.001f)
            Hit();
    }

    private void Hit()
    {
        Sfx.Play("ice_shatter", 0.6f);
        if (target != null && !target.IsRemoved)
            BalloonSlow.Apply(target, slowFactor, slowDuration, frostEffect);

        if (shatterPrefab != null)
        {
            var burst = Instantiate(shatterPrefab, lastTargetPoint, Quaternion.identity);
            Destroy(burst.gameObject, 1.5f);
        }

        if (trail != null)
        {
            trail.transform.SetParent(null, true);
            trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(trail.gameObject, trail.main.startLifetime.constantMax + 0.1f);
        }
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        // ReferenceEquals: the balloon may already be destroyed, but its entry still has to be cleared.
        if (!counted || ReferenceEquals(target, null))
            return;
        if (incoming.TryGetValue(target, out int n))
        {
            if (n <= 1)
                incoming.Remove(target);
            else
                incoming[target] = n - 1;
        }
    }
}
