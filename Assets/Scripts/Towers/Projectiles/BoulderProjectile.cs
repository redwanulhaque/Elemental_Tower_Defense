using System.Collections.Generic;
using UnityEngine;

// A thrown boulder: flies in an arc towards a balloon, then smashes and damages every balloon near the impact.
public class BoulderProjectile : MonoBehaviour
{
    [SerializeField] private Transform visual;
    [SerializeField] private Material debrisMaterial;
    [SerializeField] private Mesh debrisMesh;
    [SerializeField, Min(0)] private int debrisCount = 6;
    [SerializeField, Min(0.1f)] private float debrisLifetime = 0.7f;
    [SerializeField] private Vector3 spinDegreesPerSecond = new Vector3(420f, 160f, 90f);

    // Balloons float with their body about this far above their pivot.
    private const float BalloonBodyHeight = 1f;

    private BalloonPathFollower target;
    private Vector3 start;
    private Vector3 lastTargetPoint;
    private float flightTime;
    private float elapsed;
    private float arcHeight;
    private int damage;
    private float splashRadius;
    private bool landed;

    private readonly List<Transform> debris = new List<Transform>();
    private readonly List<Vector3> debrisVelocity = new List<Vector3>();
    private readonly List<Vector3> debrisScale = new List<Vector3>();
    private float debrisAge;

    public void Launch(BalloonPathFollower targetBalloon, float speed, int hitDamage, float radius)
    {
        target = targetBalloon;
        start = transform.position;
        lastTargetPoint = AimPoint(targetBalloon);
        float distance = Vector3.Distance(start, lastTargetPoint);
        flightTime = Mathf.Max(0.15f, distance / Mathf.Max(0.1f, speed));
        arcHeight = Mathf.Clamp(distance * 0.3f, 0.5f, 3f);
        damage = hitDamage;
        splashRadius = radius;
    }

    private static Vector3 AimPoint(BalloonPathFollower balloon)
    {
        return balloon.transform.position + Vector3.up * BalloonBodyHeight * balloon.transform.lossyScale.y;
    }

    private void Update()
    {
        if (landed)
        {
            UpdateDebris();
            return;
        }

        // Keep tracking the balloon while it lives, so slow boulders still connect.
        if (target != null && !target.IsRemoved)
            lastTargetPoint = AimPoint(target);

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / flightTime);
        var position = Vector3.Lerp(start, lastTargetPoint, t);
        position.y += arcHeight * 4f * t * (1f - t);
        transform.position = position;

        if (visual != null)
            visual.Rotate(spinDegreesPerSecond * Time.deltaTime, Space.Self);

        if (t >= 1f)
            Impact();
    }

    private void Impact()
    {
        landed = true;
        Sfx.Play("earth_impact", 0.9f);

        // Copy first: popping a balloon removes it from the active list.
        var hits = new List<BalloonPathFollower>();
        foreach (var balloon in BalloonPathFollower.Active)
        {
            if (balloon == null || balloon.IsRemoved)
                continue;
            var offset = AimPoint(balloon) - lastTargetPoint;
            if (offset.sqrMagnitude <= splashRadius * splashRadius)
                hits.Add(balloon);
        }
        if (target != null && !target.IsRemoved && !hits.Contains(target))
            hits.Add(target);

        foreach (var balloon in hits)
            balloon.TakeDamage(damage);

        if (visual != null)
            visual.gameObject.SetActive(false);
        SpawnDebris();

        if (debris.Count == 0)
            Destroy(gameObject);
    }

    private void SpawnDebris()
    {
        if (debrisMesh == null || debrisMaterial == null)
            return;

        float size = visual != null ? visual.lossyScale.x * 0.4f : 0.15f;
        for (int i = 0; i < debrisCount; i++)
        {
            var chunk = new GameObject("Debris");
            chunk.transform.SetParent(transform, false);
            chunk.transform.position = transform.position;
            chunk.transform.rotation = Random.rotation;
            chunk.transform.localScale = Vector3.one * size * Random.Range(0.6f, 1.2f) / Mathf.Max(0.0001f, transform.lossyScale.x);
            chunk.AddComponent<MeshFilter>().sharedMesh = debrisMesh;
            var r = chunk.AddComponent<MeshRenderer>();
            r.sharedMaterial = debrisMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var dir = Random.insideUnitSphere;
            dir.y = Mathf.Abs(dir.y) + 0.6f;
            debris.Add(chunk.transform);
            debrisScale.Add(chunk.transform.localScale);
            debrisVelocity.Add(dir.normalized * Random.Range(2.5f, 4.5f));
        }
    }

    private void UpdateDebris()
    {
        debrisAge += Time.deltaTime;
        float shrink = 1f - Mathf.Clamp01((debrisAge - debrisLifetime * 0.5f) / (debrisLifetime * 0.5f));
        for (int i = 0; i < debris.Count; i++)
        {
            debrisVelocity[i] += Physics.gravity * Time.deltaTime;
            debris[i].position += debrisVelocity[i] * Time.deltaTime;
            debris[i].Rotate(spinDegreesPerSecond * Time.deltaTime, Space.Self);
            debris[i].localScale = debrisScale[i] * shrink;
        }

        if (debrisAge >= debrisLifetime)
            Destroy(gameObject);
    }
}
