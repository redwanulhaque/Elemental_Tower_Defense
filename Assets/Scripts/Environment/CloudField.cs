using System.Collections.Generic;
using UnityEngine;

// Little clouds drifting all around the ghost path. Each cloud follows the road, off to one side of it, gliding
// round the corners; at either end of the road it turns around and drifts back (so a tower riding it never jumps).
// It also bobs and slowly turns, and is kept on screen.
// Clouds are building spots: Air Elementals stand on top of them (one per cloud) and ride along.
public class CloudField : MonoBehaviour
{
    // Top surface of a cloud (where a tower stands), relative to its pivot, and how far out from the
    // centre that surface reaches. Both in the cloud's local units (scaled with it).
    public const float TopHeight = 0.55f;
    public const float TopRadius = 0.7f;

    [Header("Drift along the path")]
    [Tooltip("World units per second along the road.")]
    [SerializeField, Min(0f)] private float driftSpeed = 0.35f;
    [Tooltip("How far to the side of the road's centre line clouds keep (min/max).")]
    [SerializeField] private Vector2 sideOffset = new Vector2(1.6f, 2.4f);
    [Tooltip("How much the road is smoothed for the clouds, so they glide round sharp corners.")]
    [SerializeField, Min(0.1f)] private float cornerSmoothing = 1.2f;
    [SerializeField] private float bobHeight = 0.12f;
    [SerializeField] private float bobSpeed = 0.5f;
    [SerializeField] private float spinDegreesPerSecond = 2f;

    [Header("Keep on screen")]
    [SerializeField] private bool keepOnScreen = true;
    [Tooltip("Camera to stay inside. Empty = the main camera.")]
    [SerializeField] private Camera viewCamera;
    [Tooltip("How far in from each screen edge (0-1 of the screen) clouds stay. Top is larger to clear the HUD bar.")]
    [SerializeField] private float edgeLeft = 0.05f;
    [SerializeField] private float edgeRight = 0.05f;
    [SerializeField] private float edgeBottom = 0.06f;
    [SerializeField] private float edgeTop = 0.12f;

    private readonly List<Vector3> path = new List<Vector3>();
    private readonly List<float> cumulative = new List<float>();
    private float pathLength;

    private Transform[] clouds;
    private float[] distanceAlong;
    private float[] direction;
    private float[] offsets;
    private float[] heights;
    private float[] phases;

    // The camera's starting view. Clouds are kept inside that view, not the live one: otherwise zooming in
    // drags every off-screen cloud right up to the lens, where it fills the screen.
    private bool hasStartView;
    private Matrix4x4 startViewMatrix;

    private void Start()
    {
        var startCam = viewCamera != null ? viewCamera : Camera.main;
        if (startCam != null)
        {
            startViewMatrix = startCam.worldToCameraMatrix;
            hasStartView = true;
        }

        // The spawner fills in its waypoints in Awake, so read the path here.
        var spawner = FindAnyObjectByType<WaveSpawner>();
        if (spawner != null)
            foreach (var w in spawner.Waypoints)
                if (w != null)
                    path.Add(new Vector3(w.position.x, 0f, w.position.z));
        cumulative.Add(0f);
        for (int i = 1; i < path.Count; i++)
            cumulative.Add(cumulative[i - 1] + Vector3.Distance(path[i - 1], path[i]));
        pathLength = cumulative[cumulative.Count - 1];

        clouds = new Transform[transform.childCount];
        distanceAlong = new float[clouds.Length];
        direction = new float[clouds.Length];
        offsets = new float[clouds.Length];
        heights = new float[clouds.Length];
        phases = new float[clouds.Length];
        for (int i = 0; i < clouds.Length; i++)
        {
            clouds[i] = transform.GetChild(i);
            heights[i] = clouds[i].position.y;
            phases[i] = Random.Range(0f, Mathf.PI * 2f);
            direction[i] = 1f;

            // Start from where the cloud already is: its nearest spot on the road and which side it is on.
            if (path.Count >= 2)
            {
                Project(clouds[i].position, out distanceAlong[i], out float signedSide);
                float side = Mathf.Abs(signedSide) < 0.01f ? (i % 2 == 0 ? 1f : -1f) : Mathf.Sign(signedSide);
                offsets[i] = side * Mathf.Clamp(Mathf.Abs(signedSide), sideOffset.x, sideOffset.y);
            }
        }
    }

    private void Update()
    {
        if (clouds == null)
            return;
        var cam = keepOnScreen && hasStartView ? (viewCamera != null ? viewCamera : Camera.main) : null;
        float follow = 1f - Mathf.Exp(-3f * Time.deltaTime);

        for (int i = 0; i < clouds.Length; i++)
        {
            var c = clouds[i];
            if (c == null)
                continue;

            Vector3 target;
            if (path.Count >= 2 && pathLength > 0f)
            {
                // Advance along the road; turn around at either end.
                distanceAlong[i] += direction[i] * driftSpeed * Time.deltaTime;
                if (distanceAlong[i] >= pathLength) { distanceAlong[i] = pathLength; direction[i] = -1f; }
                else if (distanceAlong[i] <= 0f) { distanceAlong[i] = 0f; direction[i] = 1f; }

                var dir = PointAt(distanceAlong[i] + cornerSmoothing) - PointAt(distanceAlong[i] - cornerSmoothing);
                dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
                var normal = new Vector3(-dir.z, 0f, dir.x);
                target = SmoothPointAt(distanceAlong[i]) + normal * offsets[i];
            }
            else
            {
                target = c.position;
            }
            target.y = heights[i] + Mathf.Sin(Time.time * bobSpeed + phases[i]) * bobHeight;
            if (cam != null)
                ClampToView(cam, ref target);

            // Ease towards the target so corners and screen edges never cause a jump.
            c.position = Vector3.Lerp(c.position, target, follow);
            c.Rotate(0f, spinDegreesPerSecond * Time.deltaTime * (i % 2 == 0 ? 1f : -1f), 0f, Space.World);
        }
    }

    // Point on the road 's' units from its start (clamped to the ends).
    private Vector3 PointAt(float s)
    {
        s = Mathf.Clamp(s, 0f, pathLength);
        int i = 1;
        while (i < path.Count - 1 && cumulative[i] < s)
            i++;
        float leg = Mathf.Max(0.0001f, cumulative[i] - cumulative[i - 1]);
        return Vector3.Lerp(path[i - 1], path[i], Mathf.Clamp01((s - cumulative[i - 1]) / leg));
    }

    // Road point averaged over a short stretch, which rounds off the sharp corners.
    private Vector3 SmoothPointAt(float s)
    {
        const int samples = 5;
        var sum = Vector3.zero;
        for (int k = 0; k < samples; k++)
            sum += PointAt(s + Mathf.Lerp(-cornerSmoothing, cornerSmoothing, k / (samples - 1f)));
        return sum / samples;
    }

    // Nearest spot on the road to 'p': how far along it is, and how far to the side (+ = left of travel).
    private void Project(Vector3 p, out float along, out float side)
    {
        along = 0f;
        side = 0f;
        float best = float.MaxValue;
        var flat = new Vector3(p.x, 0f, p.z);
        for (int i = 1; i < path.Count; i++)
        {
            var a = path[i - 1];
            var ab = path[i] - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(flat - a, ab) / ab.sqrMagnitude) : 0f;
            var q = a + ab * t;
            float d = (flat - q).sqrMagnitude;
            if (d < best)
            {
                best = d;
                along = cumulative[i - 1] + ab.magnitude * t;
                var normal = new Vector3(-ab.z, 0f, ab.x).normalized;
                side = Vector3.Dot(flat - q, normal);
            }
        }
    }

    // Pulls 'p' back inside the screen edges of the starting view if it has strayed outside.
    // Uses the camera's current lens (so window resizes still count) but its starting position and angle.
    private void ClampToView(Camera cam, ref Vector3 p)
    {
        var viewProj = cam.projectionMatrix * startViewMatrix;
        var clip = viewProj * new Vector4(p.x, p.y, p.z, 1f);
        if (clip.w <= 0f)
            return;
        float vx = clip.x / clip.w * 0.5f + 0.5f, vy = clip.y / clip.w * 0.5f + 0.5f;
        float minX = edgeLeft, maxX = 1f - edgeRight, minY = edgeBottom, maxY = 1f - edgeTop;
        if (vx >= minX && vx <= maxX && vy >= minY && vy <= maxY)
            return;

        // Ray through the clamped screen point, from the starting camera.
        float nx = Mathf.Clamp(vx, minX, maxX) * 2f - 1f, ny = Mathf.Clamp(vy, minY, maxY) * 2f - 1f;
        var inv = viewProj.inverse;
        var near = inv.MultiplyPoint(new Vector3(nx, ny, -1f));
        var far = inv.MultiplyPoint(new Vector3(nx, ny, 1f));
        var ray = new Ray(near, far - near);
        if (new Plane(Vector3.up, new Vector3(0f, p.y, 0f)).Raycast(ray, out float d))
            p = ray.GetPoint(d);
    }

    // Where a tower stands on a cloud: the middle of its top.
    public static Vector3 TopOf(Transform cloud) => cloud.position + Vector3.up * TopHeight * cloud.lossyScale.y;

    // The cloud the ray hits first (tested against its actual puffs, so the whole visible cloud is clickable),
    // and the spot on top of it where a tower would stand. False if the ray misses every cloud.
    public bool Raycast(Ray ray, out Transform cloud, out Vector3 point)
    {
        cloud = null;
        point = default;
        float best = float.MaxValue;
        foreach (Transform c in transform)
        {
            // Only the cloud's own puffs (direct children with a renderer), not a tower standing on it.
            foreach (Transform part in c)
            {
                var r = part.GetComponent<Renderer>();
                if (r == null || !r.bounds.IntersectRay(ray, out float distance) || distance >= best)
                    continue;
                best = distance;
                cloud = c;
            }
        }
        if (cloud == null)
            return false;
        point = TopOf(cloud);
        return true;
    }

    // The cloud whose top spot is at (or very near) 'p', or null. Picks the closest if clouds overlap.
    public Transform CloudAt(Vector3 p)
    {
        Transform best = null;
        float bestDistance = float.MaxValue;
        foreach (Transform c in transform)
        {
            var offset = p - TopOf(c);
            if (Mathf.Abs(offset.y) > 0.5f)
                continue;
            offset.y = 0f;
            float d = offset.magnitude;
            if (d <= TopRadius * c.lossyScale.x && d < bestDistance)
            {
                best = c;
                bestDistance = d;
            }
        }
        return best;
    }

    // True if no tower stands on this cloud yet.
    public static bool IsFree(Transform cloud)
    {
        if (cloud == null)
            return false;
        foreach (var mb in cloud.GetComponentsInChildren<MonoBehaviour>())
            if (mb is ITower)
                return false;
        return true;
    }
}
