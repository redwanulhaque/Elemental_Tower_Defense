using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Air Elemental: rides a drifting cloud and calls down thunder. Every few seconds it raises its arms and
// lightning strikes every ghost on the map at once for a small amount of damage.
public class AirElementalTower : MonoBehaviour, ITower, ITowerStats
{
    [Header("Thunder")]
    [SerializeField, Min(0.5f)] private float strikeInterval = 5f;
    [SerializeField, Min(1)] private int damage = 1;
    [Tooltip("How long it charges up (arms raised, glowing) before the lightning falls.")]
    [SerializeField, Min(0f)] private float chargeTime = 0.6f;
    [Tooltip("Bolts fall onto each ghost from this high above it.")]
    [SerializeField, Min(1f)] private float boltHeight = 7f;
    [SerializeField] private Material boltMaterial;
    [SerializeField] private Color boltColor = new Color(0.75f, 0.88f, 1f);
    [SerializeField, Min(0.01f)] private float boltWidth = 0.12f;

    [Header("Rig")]
    [SerializeField] private Transform rig;
    [SerializeField] private Transform body;
    [SerializeField] private Transform armLeft;
    [SerializeField] private Transform armRight;
    [Tooltip("Swirling rings of the tail; they spin around the body.")]
    [SerializeField] private Transform[] tailRings;
    [SerializeField] private Transform[] wisps;
    [SerializeField] private Light glow;
    [SerializeField] private Transform boltOrigin;

    [Header("Idle")]
    [SerializeField] private float floatHeight = 0.06f;
    [SerializeField] private float floatSpeed = 1.3f;
    [SerializeField] private float tailSpinSpeed = 90f;

    // Balloons float with their body about this far above their pivot.
    private const float BalloonBodyHeight = 1f;

    private float cooldown;
    private bool striking;
    private float armRaise;
    private Vector3 bodyRest;
    private Quaternion armLeftRest, armRightRest;
    private Vector3[] wispRest;
    private float glowIntensity;
    private float idleTime;

    // 0: no range circle while placing; thunder reaches the whole map.
    public float Range => 0f;

    public bool CanBuildOnRoad => false;

    public BuildArea BuildArea => BuildArea.Cloud;

    public string Role => "Lightning strikes every ghost on the map at once.";

    public IEnumerable<(string label, string value)> Stats
    {
        get
        {
            yield return ("Damage", damage + " to every ghost");
            yield return ("Attack", "1 every " + StatFormat.Num(strikeInterval) + "s");
            yield return ("Range", "Whole map");
            yield return ("Builds on", "Clouds (1 per cloud)");
        }
    }

    private void Awake()
    {
        if (rig == null || body == null || boltMaterial == null)
        {
            Debug.LogError("AirElementalTower requires a rig, body and bolt material.", this);
            enabled = false;
            return;
        }

        bodyRest = body.localPosition;
        if (armLeft != null) armLeftRest = armLeft.localRotation;
        if (armRight != null) armRightRest = armRight.localRotation;
        if (wisps != null)
        {
            wispRest = new Vector3[wisps.Length];
            for (int i = 0; i < wisps.Length; i++)
                if (wisps[i] != null)
                    wispRest[i] = wisps[i].localScale;
        }
        if (glow != null)
            glowIntensity = glow.intensity;

        cooldown = strikeInterval;
        idleTime = Random.Range(0f, 10f);
    }

    private void Update()
    {
        idleTime += Time.deltaTime;
        cooldown -= Time.deltaTime;

        // Thunder only when there is something to hit; otherwise stay charged and ready.
        if (!striking && cooldown <= 0f && BalloonPathFollower.Active.Count > 0)
            StartCoroutine(StrikeRoutine());

        FaceFurthestGhost();
        Animate();
    }

    private void FaceFurthestGhost()
    {
        var target = BalloonPathFollower.FindFurthestInRange(transform.position, 1000f);
        if (target == null)
            return;
        var dir = target.transform.position - rig.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            return;
        rig.rotation = Quaternion.RotateTowards(rig.rotation, Quaternion.LookRotation(dir, Vector3.up), 120f * Time.deltaTime);
    }

    private IEnumerator StrikeRoutine()
    {
        striking = true;
        cooldown = strikeInterval;
        Sfx.Play("air_charge", 0.5f);

        // Charge: arms rise and it glows brighter.
        float t = 0f;
        while (t < chargeTime)
        {
            t += Time.deltaTime;
            armRaise = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.0001f, chargeTime));
            yield return null;
        }

        Strike();

        // Hold the pose for a beat, then lower the arms.
        yield return new WaitForSeconds(0.25f);
        t = 0f;
        while (t < 0.5f)
        {
            t += Time.deltaTime;
            armRaise = 1f - Mathf.SmoothStep(0f, 1f, t / 0.5f);
            yield return null;
        }
        armRaise = 0f;
        striking = false;
    }

    private void Strike()
    {
        // One big thunderclap for the whole strike, however many ghosts it hits.
        Sfx.Play("air_thunder", 1f, 0.1f);
        // Copy first: popping a ghost removes it from the active list.
        var targets = new List<BalloonPathFollower>();
        foreach (var balloon in BalloonPathFollower.Active)
            if (balloon != null && !balloon.IsRemoved)
                targets.Add(balloon);

        var origin = boltOrigin != null ? boltOrigin.position : body.position + Vector3.up;
        LightningBolt.Spawn(origin, origin + Vector3.up * 3f, boltMaterial, boltColor, boltWidth * 1.4f, 0.35f);

        foreach (var balloon in targets)
        {
            if (balloon == null || balloon.IsRemoved)
                continue;
            var hit = balloon.transform.position + Vector3.up * BalloonBodyHeight * balloon.transform.lossyScale.y;
            var sky = hit + Vector3.up * boltHeight + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
            LightningBolt.Spawn(sky, hit, boltMaterial, boltColor, boltWidth, 0.3f);
            balloon.TakeDamage(damage);
        }

        if (glow != null)
            StartCoroutine(Flash());
    }

    private IEnumerator Flash()
    {
        float t = 0f;
        while (t < 0.3f)
        {
            t += Time.deltaTime;
            glow.intensity = glowIntensity * Mathf.Lerp(6f, 1f, t / 0.3f);
            yield return null;
        }
        glow.intensity = glowIntensity;
    }

    private void Animate()
    {
        float bob = Mathf.Sin(idleTime * floatSpeed);
        body.localPosition = bodyRest + Vector3.up * bob * floatHeight;

        // Arms drift loosely at rest and sweep up overhead while charging.
        float sway = Mathf.Sin(idleTime * 1.7f) * 8f;
        if (armLeft != null)
            armLeft.localRotation = armLeftRest * Quaternion.Euler(-armRaise * 140f + sway, 0f, armRaise * 25f);
        if (armRight != null)
            armRight.localRotation = armRightRest * Quaternion.Euler(-armRaise * 140f - sway, 0f, -armRaise * 25f);

        if (tailRings != null)
            for (int i = 0; i < tailRings.Length; i++)
                if (tailRings[i] != null)
                    tailRings[i].Rotate(0f, tailSpinSpeed * (1f + i * 0.35f) * Time.deltaTime, 0f, Space.Self);

        if (wisps != null && wispRest != null)
        {
            for (int i = 0; i < wisps.Length; i++)
            {
                if (wisps[i] == null)
                    continue;
                float n = 1f + Mathf.Sin(idleTime * 2.3f + i * 1.7f) * 0.12f;
                wisps[i].localScale = wispRest[i] * n;
            }
        }

        if (glow != null && !striking)
            glow.intensity = glowIntensity * (1f + armRaise);
    }
}
