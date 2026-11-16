using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Earth Elemental: a slow, heavy tower that hurls boulders in an arc. Each boulder hits everything in a small area.
public class EarthElementalTower : MonoBehaviour, ITower, ITowerStats
{
    [Header("Combat")]
    [SerializeField, Min(0.5f)] private float range = 3.5f;
    [SerializeField, Min(0.05f)] private float attacksPerSecond = 0.6f;
    [SerializeField, Min(1)] private int damage = 2;
    [SerializeField, Min(0f)] private float splashRadius = 0.9f;
    [SerializeField, Min(0.1f)] private float boulderSpeed = 7f;
    [SerializeField] private BoulderProjectile boulderPrefab;

    [Header("Placement")]
    [Tooltip("The Earth Elemental may stand anywhere except ponds and lava ponds, the road included.")]
    [SerializeField] private bool canBuildOnRoad = true;

    [Header("Rig")]
    [SerializeField] private Transform rig;
    [SerializeField] private Transform body;
    [SerializeField] private Transform throwArm;
    [SerializeField] private Transform otherArm;
    [SerializeField] private Transform heldBoulder;
    [SerializeField] private Transform orbitRoot;
    [SerializeField, Min(1f)] private float turnSpeed = 240f;

    [Header("Idle")]
    [SerializeField] private float breatheAmount = 0.03f;
    [SerializeField] private float breatheSpeed = 1.6f;
    [SerializeField] private float orbitSpeed = 35f;

    private BalloonPathFollower target;
    private float cooldown;
    private bool throwing;
    private float throwArmAngle;
    private float bodyLean;
    private Vector3 bodyRestPosition;
    private Quaternion bodyRestRotation;
    private Quaternion throwArmRest;
    private Quaternion otherArmRest;
    private Transform[] orbiters;
    private Vector3[] orbiterRest;
    private float idleTime;

    public float Range => range;

    public bool CanBuildOnRoad => canBuildOnRoad;

    public BuildArea BuildArea => BuildArea.Ground;

    public string Role => "Hurls boulders that smash a group of ghosts.";

    public IEnumerable<(string label, string value)> Stats
    {
        get
        {
            yield return ("Damage", damage + " (area)");
            yield return ("Attack", StatFormat.Rate(attacksPerSecond));
            yield return ("Range", StatFormat.Num(range));
            yield return ("Splash", StatFormat.Num(splashRadius) + " radius");
            yield return ("Builds on", canBuildOnRoad ? "Ground or road" : "Ground");
        }
    }

    private void Awake()
    {
        if (boulderPrefab == null || rig == null || body == null || throwArm == null || heldBoulder == null)
        {
            Debug.LogError("EarthElementalTower requires a boulder prefab, rig, body, throw arm and held boulder.", this);
            enabled = false;
            return;
        }

        bodyRestPosition = body.localPosition;
        bodyRestRotation = body.localRotation;
        throwArmRest = throwArm.localRotation;
        if (otherArm != null)
            otherArmRest = otherArm.localRotation;
        heldBoulder.gameObject.SetActive(false);

        if (orbitRoot != null)
        {
            orbiters = new Transform[orbitRoot.childCount];
            orbiterRest = new Vector3[orbiters.Length];
            for (int i = 0; i < orbiters.Length; i++)
            {
                orbiters[i] = orbitRoot.GetChild(i);
                orbiterRest[i] = orbiters[i].localPosition;
            }
        }

        // Stagger towers so several placed together don't move in lockstep.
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

    // Targets the balloon that has travelled furthest along the path.
    private BalloonPathFollower FindTarget() => BalloonPathFollower.FindFurthestInRange(transform.position, range);

    private void FaceTarget(Vector3 point)
    {
        var dir = point - rig.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            return;
        var wanted = Quaternion.LookRotation(dir, Vector3.up);
        rig.rotation = Quaternion.RotateTowards(rig.rotation, wanted, turnSpeed * Time.deltaTime);
    }

    // Overhand throw: the arm swings back and up behind the head, then forward over the top.
    // 0 = hanging down, 90 = pointing back, 180 = straight up, 270 = straight forward.
    private IEnumerator ThrowRoutine()
    {
        throwing = true;
        cooldown = 1f / attacksPerSecond;
        heldBoulder.gameObject.SetActive(true);

        float windup = Mathf.Min(0.35f, cooldown * 0.3f);
        yield return Animate(windup, 0f, 150f, 0f, -0.12f, EaseOut);

        float swing = Mathf.Min(0.18f, cooldown * 0.15f);
        bool released = false;
        float t = 0f;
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
        yield return Animate(recover, 290f, 360f, 0.25f, 0f, EaseInOut);
        throwArmAngle = 0f;
        throwing = false;
    }

    private void Release()
    {
        heldBoulder.gameObject.SetActive(false);
        if (target == null || target.IsRemoved)
        {
            target = FindTarget();
            if (target == null)
                return;
        }

        var boulder = Instantiate(boulderPrefab, heldBoulder.position, Random.rotation);
        boulder.transform.localScale = heldBoulder.lossyScale;
        boulder.Launch(target, boulderSpeed, damage, splashRadius);
        Sfx.Play("earth_throw", 0.7f);
    }

    private IEnumerator Animate(float duration, float fromAngle, float toAngle, float fromLean, float toLean, System.Func<float, float> ease)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = ease(Mathf.Clamp01(t / duration));
            throwArmAngle = Mathf.Lerp(fromAngle, toAngle, k);
            bodyLean = Mathf.Lerp(fromLean, toLean, k);
            yield return null;
        }
    }

    private void AnimateIdle()
    {
        float breathe = Mathf.Sin(idleTime * breatheSpeed);
        body.localPosition = bodyRestPosition + Vector3.up * breathe * breatheAmount;
        body.localRotation = bodyRestRotation * Quaternion.Euler(bodyLean * 40f + breathe * 1.5f, 0f, 0f);

        throwArm.localRotation = throwArmRest * Quaternion.Euler(throwArmAngle, 0f, 0f);
        if (otherArm != null)
            otherArm.localRotation = otherArmRest * Quaternion.Euler(Mathf.Sin(idleTime * breatheSpeed + 1f) * 4f - bodyLean * 30f, 0f, 0f);

        if (orbiters == null)
            return;
        orbitRoot.localRotation = Quaternion.Euler(0f, idleTime * orbitSpeed, 0f);
        for (int i = 0; i < orbiters.Length; i++)
        {
            float phase = i * 1.7f;
            orbiters[i].localPosition = orbiterRest[i] + Vector3.up * Mathf.Sin(idleTime * 1.3f + phase) * 0.12f;
            orbiters[i].Rotate(new Vector3(20f, 35f, 10f) * Time.deltaTime, Space.Self);
        }
    }

    private static float EaseIn(float x) => x * x;
    private static float EaseOut(float x) => 1f - (1f - x) * (1f - x);
    private static float EaseInOut(float x) => x < 0.5f ? 2f * x * x : 1f - Mathf.Pow(-2f * x + 2f, 2f) * 0.5f;

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.55f, 0.8f, 0.35f, 0.8f);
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
