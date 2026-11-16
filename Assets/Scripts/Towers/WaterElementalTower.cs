using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Water Elemental: lives in a water pond and can reach any ghost on the map. It hurls ice shards that freeze
// (slow) a ghost for good (or for a few seconds, if Permanent Freeze is off). It deals no damage: it buys time for the other towers.
// It picks the ghost furthest along the path that isn't frozen yet (and isn't already being targeted).
public class WaterElementalTower : MonoBehaviour, ITower, ITowerStats
{
    [Header("Freeze")]
    [SerializeField, Min(0.05f)] private float attacksPerSecond = 0.8f;
    [Tooltip("Frozen ghosts move at this fraction of their speed (0.5 = half speed).")]
    [SerializeField, Range(0.05f, 1f)] private float slowFactor = 0.5f;
    [Tooltip("Frozen ghosts stay slowed until they are popped or escape.")]
    [SerializeField] private bool permanentFreeze = false;
    [Tooltip("How long the slow lasts when Permanent Freeze is off.")]
    [SerializeField, Min(0.1f)] private float slowDuration = 5f;
    [Tooltip("A ghost whose freeze has less than this many seconds left counts as unfrozen again.")]
    [SerializeField, Min(0f)] private float refreezeWindow = 0.6f;
    [SerializeField, Min(0.1f)] private float shardSpeed = 14f;
    [SerializeField] private IceShardProjectile shardPrefab;
    [Tooltip("Ice shown on a frozen ghost.")]
    [SerializeField] private GameObject frostEffectPrefab;

    [Header("Rig")]
    [SerializeField] private Transform rig;
    [SerializeField] private Transform body;
    [SerializeField] private Transform throwArm;
    [SerializeField] private Transform heldShard;
    [Tooltip("Tentacle segments, root first; each sways a little more than the one before.")]
    [SerializeField] private Transform[] tentacleSegments;
    [SerializeField] private Transform[] waveCrests;
    [SerializeField, Min(1f)] private float turnSpeed = 280f;

    [Header("Idle")]
    [SerializeField] private float swayDegrees = 4f;
    [SerializeField] private float swaySpeed = 1.4f;
    [SerializeField] private float tentacleDegrees = 14f;

    private BalloonPathFollower target;
    private float cooldown;
    private bool throwing;
    private float throwArmAngle;
    private float bodyLean;
    private Quaternion bodyRest;
    private Quaternion throwArmRest;
    private Vector3 heldShardScale;
    private Quaternion[] tentacleRest;
    private Vector3[] crestRest;
    private float idleTime;

    // 0: no range circle while placing; it reaches the whole map.
    public float Range => 0f;

    public bool CanBuildOnRoad => false;

    public BuildArea BuildArea => BuildArea.Water;

    public string Role => "Freezes ghosts so your other elementals get more hits.";

    public IEnumerable<(string label, string value)> Stats
    {
        get
        {
            yield return ("Damage", "None");
            yield return ("Slow", Mathf.RoundToInt(slowFactor * 100f) + "% speed");
            yield return ("Freeze time", permanentFreeze ? "Permanent" : StatFormat.Num(slowDuration) + "s");
            yield return ("Attack", StatFormat.Rate(attacksPerSecond));
            yield return ("Range", "Whole map");
            yield return ("Builds on", "Water ponds");
        }
    }

    private void Awake()
    {
        if (shardPrefab == null || rig == null || body == null || throwArm == null || heldShard == null)
        {
            Debug.LogError("WaterElementalTower requires a shard prefab, rig, body, throw arm and held shard.", this);
            enabled = false;
            return;
        }

        bodyRest = body.localRotation;
        throwArmRest = throwArm.localRotation;
        heldShardScale = heldShard.localScale;
        heldShard.gameObject.SetActive(false);

        if (tentacleSegments != null)
        {
            tentacleRest = new Quaternion[tentacleSegments.Length];
            for (int i = 0; i < tentacleSegments.Length; i++)
                if (tentacleSegments[i] != null)
                    tentacleRest[i] = tentacleSegments[i].localRotation;
        }
        if (waveCrests != null)
        {
            crestRest = new Vector3[waveCrests.Length];
            for (int i = 0; i < waveCrests.Length; i++)
                if (waveCrests[i] != null)
                    crestRest[i] = waveCrests[i].localScale;
        }

        idleTime = Random.Range(0f, 10f);
    }

    private void Update()
    {
        idleTime += Time.deltaTime;
        cooldown -= Time.deltaTime;

        if (!throwing)
            target = FindTarget();

        if (target != null)
            FaceTarget(target.transform.position);

        if (!throwing && target != null && cooldown <= 0f)
            StartCoroutine(ThrowRoutine());

        AnimateIdle();
    }

    // Furthest-along ghost that isn't frozen and has no shard on the way. If every ghost is covered,
    // top up the freeze on the furthest one that is about to thaw.
    private BalloonPathFollower FindTarget()
    {
        BalloonPathFollower best = null, fallback = null;
        float bestProgress = float.MinValue, fallbackProgress = float.MinValue;
        foreach (var balloon in BalloonPathFollower.Active)
        {
            if (balloon == null || balloon.IsRemoved)
                continue;
            float progress = balloon.PathProgress;
            bool covered = BalloonSlow.RemainingOn(balloon) > refreezeWindow || IceShardProjectile.IsIncoming(balloon);
            if (!covered && progress > bestProgress)
            {
                best = balloon;
                bestProgress = progress;
            }
            if (!IceShardProjectile.IsIncoming(balloon) && progress > fallbackProgress)
            {
                fallback = balloon;
                fallbackProgress = progress;
            }
        }
        // With a permanent freeze there is nothing to top up: once every ghost is frozen, rest.
        if (permanentFreeze)
            return best;
        return best != null ? best : fallback;
    }

    private void FaceTarget(Vector3 point)
    {
        var dir = point - rig.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            return;
        var wanted = Quaternion.LookRotation(dir, Vector3.up);
        rig.rotation = Quaternion.RotateTowards(rig.rotation, wanted, turnSpeed * Time.deltaTime);
    }

    // Overhand hurl with the claw, same arm convention as the other elementals:
    // 0 = hanging down, 90 = pointing back, 180 = straight up, 270 = straight forward.
    private IEnumerator ThrowRoutine()
    {
        throwing = true;
        cooldown = 1f / attacksPerSecond;
        heldShard.gameObject.SetActive(true);

        // Ice forms in the claw during the wind-up.
        float windup = Mathf.Min(0.35f, cooldown * 0.3f);
        float t = 0f;
        while (t < windup)
        {
            t += Time.deltaTime;
            float k = EaseOut(Mathf.Clamp01(t / windup));
            throwArmAngle = Mathf.Lerp(0f, 140f, k);
            bodyLean = Mathf.Lerp(0f, -0.1f, k);
            heldShard.localScale = heldShardScale * Mathf.Lerp(0.2f, 1f, k);
            yield return null;
        }

        float swing = Mathf.Min(0.14f, cooldown * 0.15f);
        bool released = false;
        t = 0f;
        while (t < swing)
        {
            t += Time.deltaTime;
            float k = EaseIn(Mathf.Clamp01(t / swing));
            throwArmAngle = Mathf.Lerp(140f, 280f, k);
            bodyLean = Mathf.Lerp(-0.1f, 0.2f, k);
            if (!released && throwArmAngle >= 230f)
            {
                Release();
                released = true;
            }
            yield return null;
        }
        if (!released)
            Release();

        float recover = Mathf.Min(0.4f, cooldown * 0.35f);
        t = 0f;
        while (t < recover)
        {
            t += Time.deltaTime;
            float k = EaseInOut(Mathf.Clamp01(t / recover));
            throwArmAngle = Mathf.Lerp(280f, 360f, k);
            bodyLean = Mathf.Lerp(0.2f, 0f, k);
            yield return null;
        }
        throwArmAngle = 0f;
        throwing = false;
    }

    private void Release()
    {
        heldShard.gameObject.SetActive(false);
        if (target == null || target.IsRemoved)
        {
            target = FindTarget();
            if (target == null)
                return;
        }

        var shard = Instantiate(shardPrefab, heldShard.position, Quaternion.identity);
        float duration = permanentFreeze ? float.PositiveInfinity : slowDuration;
        shard.Launch(target, shardSpeed, slowFactor, duration, frostEffectPrefab);
        Sfx.Play("water_throw", 0.5f);
    }

    private void AnimateIdle()
    {
        float sway = Mathf.Sin(idleTime * swaySpeed);
        body.localRotation = bodyRest * Quaternion.Euler(bodyLean * 40f + sway * swayDegrees * 0.5f, 0f, Mathf.Sin(idleTime * swaySpeed * 0.7f) * swayDegrees);
        throwArm.localRotation = throwArmRest * Quaternion.Euler(throwArmAngle, 0f, 0f);

        if (tentacleSegments != null && tentacleRest != null)
        {
            for (int i = 0; i < tentacleSegments.Length; i++)
            {
                if (tentacleSegments[i] == null)
                    continue;
                // Each segment lags the one before, so a wave runs down the tentacle.
                float phase = idleTime * 2.2f - i * 0.6f;
                float a = Mathf.Sin(phase) * tentacleDegrees;
                float b = Mathf.Cos(phase * 0.8f + i) * tentacleDegrees * 0.6f;
                tentacleSegments[i].localRotation = tentacleRest[i] * Quaternion.Euler(a, 0f, b);
            }
        }

        if (waveCrests != null && crestRest != null)
        {
            for (int i = 0; i < waveCrests.Length; i++)
            {
                if (waveCrests[i] == null)
                    continue;
                float n = 1f + Mathf.Sin(idleTime * 2.6f + i * 1.3f) * 0.08f;
                waveCrests[i].localScale = new Vector3(crestRest[i].x, crestRest[i].y * n, crestRest[i].z);
            }
        }
    }

    private static float EaseIn(float x) => x * x;
    private static float EaseOut(float x) => 1f - (1f - x) * (1f - x);
    private static float EaseInOut(float x) => x < 0.5f ? 2f * x * x : 1f - Mathf.Pow(-2f * x + 2f, 2f) * 0.5f;
}
