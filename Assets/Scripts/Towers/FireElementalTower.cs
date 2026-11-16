using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Fire Elemental: lives in a lava pond and flings globs of lava onto the road ahead of the balloons.
// Each glob leaves a lava pool; every balloon that passes over it catches fire and takes damage over time.
// It never waits for a target: from the moment it is placed (even before a round starts) it keeps the road in its
// range paved with lava, then switches to leading balloons once one comes in range.
public class FireElementalTower : MonoBehaviour, ITower, ITowerStats
{
    [Header("Combat")]
    [SerializeField, Min(0.5f)] private float range = 5.5f;
    [SerializeField, Min(0.05f)] private float attacksPerSecond = 0.5f;
    [SerializeField, Min(0.1f)] private float globSpeed = 6f;
    [Tooltip("Aim this many seconds ahead of the balloon's arrival, so it walks into the fresh lava.")]
    [SerializeField, Min(0f)] private float leadTime = 0.35f;
    [SerializeField] private LavaGlobProjectile globPrefab;
    [Tooltip("With no balloon in range, keep pre-laying lava on the road it covers (also before the round starts).")]
    [SerializeField] private bool layLavaWhenIdle = true;

    [Header("Lava Pools")]
    [SerializeField] private LavaPuddle puddlePrefab;
    [SerializeField, Min(0.5f)] private float puddleLifetime = 5f;
    [Tooltip("Pools this elemental may have on the road at once. Throwing another cools the oldest.")]
    [SerializeField, Min(1)] private int maxPuddles = 3;
    [SerializeField] private LavaPuddle.BurnSettings burn = new LavaPuddle.BurnSettings { damagePerTick = 1, tickInterval = 1f, duration = 3f };
    [Tooltip("Flames shown on a burning balloon.")]
    [SerializeField] private GameObject burnEffectPrefab;

    [Header("Rig")]
    [SerializeField] private Transform rig;
    [SerializeField] private Transform body;
    [SerializeField] private Transform throwArm;
    [SerializeField] private Transform otherArm;
    [SerializeField] private Transform heldGlob;
    [SerializeField, Min(1f)] private float turnSpeed = 260f;

    [Header("Fire")]
    [Tooltip("Flame meshes that flicker (scaled around their rest size).")]
    [SerializeField] private Transform[] flames;
    [SerializeField] private Light glow;
    [SerializeField] private float flickerSpeed = 7f;
    [SerializeField, Range(0f, 1f)] private float flickerAmount = 0.25f;

    [Header("Idle")]
    [SerializeField] private float breatheAmount = 0.035f;
    [SerializeField] private float breatheSpeed = 1.9f;

    private readonly List<LavaPuddle> puddles = new List<LavaPuddle>();
    // Points along the road inside this elemental's range, for pre-laying lava.
    private readonly List<Vector3> roadSpots = new List<Vector3>();
    private Vector3 idleSpot;
    private bool hasIdleSpot;
    private BalloonPathFollower target;
    private float cooldown;
    private bool throwing;
    private float throwArmAngle;
    private float bodyLean;
    private float flare;
    private Vector3 bodyRestPosition;
    private Quaternion bodyRestRotation;
    private Quaternion throwArmRest;
    private Quaternion otherArmRest;
    private Vector3 heldGlobScale;
    private Vector3[] flameRest;
    private float glowIntensity;
    private float idleTime;

    public float Range => range;

    public bool CanBuildOnRoad => false;

    public BuildArea BuildArea => BuildArea.LavaPond;

    public string Role => "Paves the road with lava that sets ghosts on fire.";

    public IEnumerable<(string label, string value)> Stats
    {
        get
        {
            yield return ("Damage", burn.damagePerTick + " every " + StatFormat.Num(burn.tickInterval) + "s (burn)");
            yield return ("Burn time", StatFormat.Num(burn.duration) + "s");
            yield return ("Attack", StatFormat.Rate(attacksPerSecond));
            yield return ("Range", StatFormat.Num(range));
            yield return ("Lava pools", "Up to " + maxPuddles + ", last " + StatFormat.Num(puddleLifetime) + "s");
            yield return ("Builds on", "Lava ponds");
        }
    }

    private void Awake()
    {
        if (globPrefab == null || puddlePrefab == null || rig == null || body == null || throwArm == null || heldGlob == null)
        {
            Debug.LogError("FireElementalTower requires a glob prefab, a puddle prefab, rig, body, throw arm and held glob.", this);
            enabled = false;
            return;
        }

        bodyRestPosition = body.localPosition;
        bodyRestRotation = body.localRotation;
        throwArmRest = throwArm.localRotation;
        if (otherArm != null)
            otherArmRest = otherArm.localRotation;
        heldGlobScale = heldGlob.localScale;
        heldGlob.gameObject.SetActive(false);

        if (flames != null)
        {
            flameRest = new Vector3[flames.Length];
            for (int i = 0; i < flames.Length; i++)
                if (flames[i] != null)
                    flameRest[i] = flames[i].localScale;
        }
        if (glow != null)
            glowIntensity = glow.intensity;

        // Stagger towers so several placed together don't move in lockstep.
        idleTime = Random.Range(0f, 10f);
    }

    private void Start()
    {
        CollectRoadSpots();
    }

    // Samples the balloon path every few centimetres and keeps the points this elemental can reach.
    private void CollectRoadSpots()
    {
        roadSpots.Clear();
        var spawner = FindAnyObjectByType<WaveSpawner>();
        if (spawner == null)
            return;

        const float step = 0.25f;
        float reach = Mathf.Max(0f, range - 0.2f);
        var waypoints = spawner.Waypoints;
        for (int i = 0; i + 1 < waypoints.Count; i++)
        {
            if (waypoints[i] == null || waypoints[i + 1] == null)
                continue;
            var a = waypoints[i].position;
            var b = waypoints[i + 1].position;
            int samples = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / step));
            for (int k = 0; k < samples; k++)
            {
                var p = Vector3.Lerp(a, b, k / (float)samples);
                var flat = p - transform.position;
                flat.y = 0f;
                if (flat.sqrMagnitude <= reach * reach)
                    roadSpots.Add(p);
            }
        }
    }

    private void Update()
    {
        idleTime += Time.deltaTime;
        cooldown -= Time.deltaTime;
        puddles.RemoveAll(p => p == null);

        if (!throwing)
            target = BalloonPathFollower.FindFurthestInRange(transform.position, range);

        if (target != null)
            FaceTarget(target.transform.position);
        else if (hasIdleSpot)
            FaceTarget(idleSpot);

        if (!throwing && cooldown <= 0f)
        {
            if (target != null)
            {
                hasIdleSpot = false;
                StartCoroutine(ThrowRoutine());
            }
            else if (layLavaWhenIdle && TryPickIdleSpot(out idleSpot))
            {
                hasIdleSpot = true;
                StartCoroutine(ThrowRoutine());
            }
        }

        flare = Mathf.MoveTowards(flare, 0f, Time.deltaTime * 2.5f);
        AnimateIdle();
        AnimateFire();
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

    // Overhand fling, same arm convention as the Earth Elemental:
    // 0 = hanging down, 90 = pointing back, 180 = straight up, 270 = straight forward.
    private IEnumerator ThrowRoutine()
    {
        throwing = true;
        cooldown = 1f / attacksPerSecond;
        heldGlob.gameObject.SetActive(true);

        // The glob swells in the hand during the wind-up.
        float windup = Mathf.Min(0.4f, cooldown * 0.3f);
        float t = 0f;
        while (t < windup)
        {
            t += Time.deltaTime;
            float k = EaseOut(Mathf.Clamp01(t / windup));
            throwArmAngle = Mathf.Lerp(0f, 150f, k);
            bodyLean = Mathf.Lerp(0f, -0.12f, k);
            heldGlob.localScale = heldGlobScale * Mathf.Lerp(0.2f, 1f, k);
            yield return null;
        }

        float swing = Mathf.Min(0.16f, cooldown * 0.15f);
        bool released = false;
        t = 0f;
        while (t < swing)
        {
            t += Time.deltaTime;
            float k = EaseIn(Mathf.Clamp01(t / swing));
            throwArmAngle = Mathf.Lerp(150f, 290f, k);
            bodyLean = Mathf.Lerp(-0.12f, 0.25f, k);
            if (!released && throwArmAngle >= 235f)
            {
                Release();
                released = true;
            }
            yield return null;
        }
        if (!released)
            Release();

        float recover = Mathf.Min(0.45f, cooldown * 0.35f);
        t = 0f;
        while (t < recover)
        {
            t += Time.deltaTime;
            float k = EaseInOut(Mathf.Clamp01(t / recover));
            throwArmAngle = Mathf.Lerp(290f, 360f, k);
            bodyLean = Mathf.Lerp(0.25f, 0f, k);
            yield return null;
        }
        throwArmAngle = 0f;
        throwing = false;
    }

    private void Release()
    {
        heldGlob.gameObject.SetActive(false);
        flare = 1f;

        if (target == null || target.IsRemoved)
            target = BalloonPathFollower.FindFurthestInRange(transform.position, range);

        var from = heldGlob.position;
        Vector3 landing;
        if (target != null)
            landing = PickLandingPoint(target, from);
        else if (hasIdleSpot)
            landing = idleSpot;
        else
            return;
        hasIdleSpot = false;

        var glob = Instantiate(globPrefab, from, Random.rotation);
        glob.transform.localScale = heldGlob.lossyScale;
        glob.Launch(landing, globSpeed, puddlePrefab, OnPuddleLanded);
        Sfx.Play("fire_throw", 0.55f);
    }

    // A spot on the road just ahead of the balloon, preferring one not already covered by our own lava.
    private Vector3 PickLandingPoint(BalloonPathFollower balloon, Vector3 from)
    {
        float flight = Vector3.Distance(from, balloon.transform.position) / globSpeed;
        Vector3 fallback = balloon.transform.position;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            var p = balloon.PositionAfter(flight + leadTime + attempt * 0.5f);
            var flat = p - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > range * range)
                break;
            if (attempt == 0)
                fallback = p;
            if (!CoveredByOwnLava(p))
                return p;
        }
        return fallback;
    }

    // The stretch of road in range that is furthest from our existing lava, so pools spread out along it.
    // False if there's no road in range or it is all already covered.
    private bool TryPickIdleSpot(out Vector3 spot)
    {
        spot = default;
        float bestScore = float.MinValue;
        foreach (var p in roadSpots)
        {
            if (CoveredByOwnLava(p))
                continue;
            float nearest = 100f;
            foreach (var puddle in puddles)
            {
                if (puddle == null || !puddle.IsHot)
                    continue;
                var d = puddle.transform.position - p;
                d.y = 0f;
                nearest = Mathf.Min(nearest, d.magnitude);
            }
            float score = nearest + Random.Range(0f, 0.4f);
            if (score > bestScore)
            {
                bestScore = score;
                spot = p;
            }
        }
        return bestScore > float.MinValue;
    }

    private bool CoveredByOwnLava(Vector3 p)
    {
        foreach (var puddle in puddles)
            if (puddle != null && puddle.IsHot && puddle.Covers(p))
                return true;
        return false;
    }

    private void OnPuddleLanded(LavaPuddle puddle)
    {
        puddle.Init(burn, puddleLifetime, burnEffectPrefab);
        if (this == null)
            return;

        puddles.Add(puddle);
        int hot = 0;
        for (int i = puddles.Count - 1; i >= 0; i--)
        {
            if (puddles[i] == null || !puddles[i].IsHot)
                continue;
            if (++hot > maxPuddles)
                puddles[i].Expire();
        }
    }

    private void AnimateIdle()
    {
        float breathe = Mathf.Sin(idleTime * breatheSpeed);
        body.localPosition = bodyRestPosition + Vector3.up * breathe * breatheAmount;
        body.localRotation = bodyRestRotation * Quaternion.Euler(bodyLean * 40f + breathe * 1.5f, 0f, 0f);

        throwArm.localRotation = throwArmRest * Quaternion.Euler(throwArmAngle, 0f, 0f);
        if (otherArm != null)
            otherArm.localRotation = otherArmRest * Quaternion.Euler(Mathf.Sin(idleTime * breatheSpeed + 1f) * 5f - bodyLean * 30f, 0f, 0f);
    }

    private void AnimateFire()
    {
        float boost = 1f + flare * 0.45f;
        if (flames != null && flameRest != null)
        {
            for (int i = 0; i < flames.Length; i++)
            {
                if (flames[i] == null)
                    continue;
                float n = Mathf.PerlinNoise(i * 3.1f, idleTime * flickerSpeed);
                float h = (1f - flickerAmount + n * flickerAmount * 2f) * boost;
                float w = 1f - (n - 0.5f) * flickerAmount;
                var rest = flameRest[i];
                flames[i].localScale = new Vector3(rest.x * w, rest.y * h, rest.z * w);
            }
        }

        if (glow != null)
        {
            float n = Mathf.PerlinNoise(77f, idleTime * flickerSpeed * 0.6f);
            glow.intensity = glowIntensity * (0.8f + n * 0.4f) * (1f + flare * 0.6f);
        }
    }

    private static float EaseIn(float x) => x * x;
    private static float EaseOut(float x) => 1f - (1f - x) * (1f - x);
    private static float EaseInOut(float x) => x < 0.5f ? 2f * x * x : 1f - Mathf.Pow(-2f * x + 2f, 2f) * 0.5f;

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.45f, 0.15f, 0.8f);
        const int segments = 48;
        var prev = transform.position + new Vector3(range, 0.05f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var next = transform.position + new Vector3(Mathf.Cos(a) * range, 0.05f, Mathf.Sin(a) * range);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}
