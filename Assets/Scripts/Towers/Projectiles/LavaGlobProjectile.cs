using System;
using UnityEngine;

// A glob of lava flung by the Fire Elemental: flies in an arc to a spot on the road and leaves a LavaPuddle there.
public class LavaGlobProjectile : MonoBehaviour
{
    [SerializeField] private Transform visual;
    [Tooltip("Optional fire trail. It is left behind to fade out when the glob lands.")]
    [SerializeField] private ParticleSystem trail;
    [SerializeField] private Vector3 spinDegreesPerSecond = new Vector3(260f, 120f, 60f);
    [Tooltip("How far above the landing point the puddle is placed, so it sits on top of the road.")]
    [SerializeField] private float puddleLift = 0.03f;

    private Vector3 start;
    private Vector3 landing;
    private float flightTime;
    private float elapsed;
    private float arcHeight;
    private LavaPuddle puddlePrefab;
    private Action<LavaPuddle> landed;

    public void Launch(Vector3 groundPoint, float speed, LavaPuddle puddle, Action<LavaPuddle> onLanded)
    {
        start = transform.position;
        landing = groundPoint;
        float distance = Vector3.Distance(start, landing);
        flightTime = Mathf.Max(0.15f, distance / Mathf.Max(0.1f, speed));
        arcHeight = Mathf.Clamp(distance * 0.35f, 0.6f, 3f);
        puddlePrefab = puddle;
        landed = onLanded;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.0001f, flightTime));
        var position = Vector3.Lerp(start, landing, t);
        position.y += arcHeight * 4f * t * (1f - t);
        transform.position = position;

        if (visual != null)
            visual.Rotate(spinDegreesPerSecond * Time.deltaTime, Space.Self);

        if (t >= 1f)
            Land();
    }

    private void Land()
    {
        Sfx.Play("fire_splash", 0.55f);
        if (puddlePrefab != null)
        {
            var puddle = Instantiate(puddlePrefab, landing + Vector3.up * puddleLift, Quaternion.identity);
            landed?.Invoke(puddle);
        }

        if (trail != null)
        {
            trail.transform.SetParent(null, true);
            trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(trail.gameObject, trail.main.startLifetime.constantMax + 0.1f);
        }
        Destroy(gameObject);
    }
}
