using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Mouse camera controls:
//   Scroll wheel          -> zoom in / out
//   Left mouse + drag     -> orbit around the map (drag sideways to turn, up/down to tilt)
// The camera orbits the point on the ground it is looking at when the game starts.
// Uses unscaled time so it keeps working while paused or fast-forwarded.
[RequireComponent(typeof(Camera))]
public class CameraController : MonoBehaviour
{
    [Header("Zoom")]
    [SerializeField] private float minDistance = 9f;
    [Tooltip("Furthest zoom, as a multiple of the starting distance.")]
    [SerializeField] private float maxDistanceMultiplier = 1.15f;
    [Tooltip("Fraction of the current distance moved per scroll notch.")]
    [SerializeField] private float zoomStep = 0.12f;

    [Header("Orbit")]
    [SerializeField] private float rotateSpeed = 0.25f;
    [SerializeField] private float minPitch = 30f;
    [SerializeField] private float maxPitch = 85f;
    [Tooltip("How far you can turn left/right from the starting view, in degrees. 180 or more = unlimited (spin all the way round).")]
    [SerializeField] private float yawLimit = 50f;

    [Header("Keep the view on the land")]
    [Tooltip("The ground the camera must stay over. Moves that would show past its edges are limited. Leave empty to disable.")]
    [SerializeField] private Renderer groundBounds;
    [Tooltip("Grass margin (world units) kept between the view and the ground edge.")]
    [SerializeField] private float edgeMargin = 1f;

    [Header("Feel")]
    [SerializeField] private float smoothing = 12f;

    private Camera cam;
    private Vector3 pivot;
    private float startYaw, startPitch, startDistance, maxDistance;
    private float yaw, pitch, distance;
    private float targetYaw, targetPitch, targetDistance;
    private bool dragging;

    private void Awake()
    {
        cam = GetComponent<Camera>();

        // Pivot = where the camera's centre ray meets the ground.
        var fwd = transform.forward;
        float t = fwd.y < -0.01f ? -transform.position.y / fwd.y : 20f;
        pivot = transform.position + fwd * t;
        distance = targetDistance = startDistance = Vector3.Distance(transform.position, pivot);
        maxDistance = distance * Mathf.Max(1f, maxDistanceMultiplier);

        var e = transform.rotation.eulerAngles;
        yaw = targetYaw = startYaw = e.y;
        pitch = targetPitch = startPitch = e.x;
    }

    private void LateUpdate()
    {
        ReadInput();

        float k = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
        yaw = Mathf.Lerp(yaw, targetYaw, k);
        pitch = Mathf.Lerp(pitch, targetPitch, k);
        distance = Mathf.Lerp(distance, targetDistance, k);

        var rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.SetPositionAndRotation(pivot - rot * Vector3.forward * distance, rot);
    }

    // Smoothly returns to the view the game started with (angle, tilt and zoom).
    // Hooked up to the compass button in the HUD.
    public void ResetView()
    {
        // Re-base the current turn to within 180 degrees of the start so it takes the short way round,
        // even after the player has spun the camera several times.
        yaw = startYaw + Mathf.DeltaAngle(startYaw, yaw);
        targetYaw = startYaw;
        targetPitch = startPitch;
        targetDistance = startDistance;
        dragging = false;
    }

    // Positive steps zoom in, negative zoom out. Works from any angle.
    public void Zoom(float steps)
    {
        float wanted = Mathf.Clamp(targetDistance * Mathf.Pow(1f - zoomStep, steps), minDistance, maxDistance);

        // Moving closer only shrinks the view around the pivot, so zooming in is always safe.
        if (wanted <= targetDistance || ViewStaysOnGround(targetYaw, targetPitch, wanted))
        {
            targetDistance = wanted;
            return;
        }

        // Zooming out from a turned/tilted angle would show past the land: ease the angle back
        // towards the starting view just enough to make room, instead of refusing to zoom.
        wanted = Limit(targetDistance, wanted, d => ViewStaysOnGround(startYaw, startPitch, d));
        float yawFrom = targetYaw, pitchFrom = targetPitch;
        // s = 0 is the starting angle (always fits), s = 1 the current angle; keep as much of the current angle as fits.
        float t = Limit(0f, 1f, s => ViewStaysOnGround(Mathf.LerpAngle(startYaw, yawFrom, s), Mathf.Lerp(startPitch, pitchFrom, s), wanted));
        targetYaw = Mathf.LerpAngle(startYaw, yawFrom, t);
        targetPitch = Mathf.Lerp(startPitch, pitchFrom, t);
        targetDistance = wanted;
    }

    // Mouse movement in pixels.
    public void Orbit(float dx, float dy)
    {
        float wantedYaw = targetYaw + dx * rotateSpeed;
        if (yawLimit < 180f) // 180 or more = free, continuous 360° turning
            wantedYaw = Mathf.Clamp(wantedYaw, startYaw - yawLimit, startYaw + yawLimit);
        float wantedPitch = Mathf.Clamp(targetPitch - dy * rotateSpeed, minPitch, maxPitch);
        // Turn and tilt are limited separately so one blocked direction doesn't freeze the other.
        targetYaw = Limit(targetYaw, wantedYaw, y => ViewStaysOnGround(y, targetPitch, targetDistance));
        targetPitch = Limit(targetPitch, wantedPitch, p => ViewStaysOnGround(targetYaw, p, targetDistance));
    }

    // Moves from 'from' towards 'to' as far as 'ok' allows (binary search).
    private static float Limit(float from, float to, System.Func<float, bool> ok)
    {
        if (ok(to)) return to;
        if (!ok(from)) return from;
        float good = from, bad = to;
        for (int i = 0; i < 12; i++)
        {
            float mid = (good + bad) * 0.5f;
            if (ok(mid)) good = mid; else bad = mid;
        }
        return good;
    }

    // True if all four corners of the view land on the ground (with a margin).
    private bool ViewStaysOnGround(float yawDeg, float pitchDeg, float dist)
    {
        if (groundBounds == null) return true;
        var b = groundBounds.bounds;
        var rot = Quaternion.Euler(pitchDeg, yawDeg, 0f);
        var pos = pivot - rot * Vector3.forward * dist;
        float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * cam.aspect;
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            {
                var dir = rot * new Vector3(sx * tanH, sy * tanV, 1f);
                if (dir.y > -0.01f) return false; // looking at the sky
                var hit = pos + dir * ((b.max.y - pos.y) / dir.y);
                if (hit.x < b.min.x + edgeMargin || hit.x > b.max.x - edgeMargin ||
                    hit.z < b.min.z + edgeMargin || hit.z > b.max.z - edgeMargin) return false;
            }
        return true;
    }

    private void ReadInput()
    {
        Vector2 mousePos, mouseDelta; float scroll; bool pressedThisFrame, held;
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) return;
        mousePos = mouse.position.ReadValue();
        mouseDelta = mouse.delta.ReadValue();
        scroll = mouse.scroll.ReadValue().y;
        pressedThisFrame = mouse.leftButton.wasPressedThisFrame;
        held = mouse.leftButton.isPressed;
        // Newer Input System versions report about +-1 per wheel notch; older ones report +-120 on Windows.
        if (Mathf.Abs(scroll) >= 20f)
            scroll /= 120f;
#else
        mousePos = Input.mousePosition;
        mouseDelta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
        scroll = Input.mouseScrollDelta.y;
        pressedThisFrame = Input.GetMouseButtonDown(0);
        held = Input.GetMouseButton(0);
#endif
        bool overMap = cam.pixelRect.Contains(mousePos) && !IsPointerOverUI();

        if (Mathf.Abs(scroll) > 0.01f && overMap)
            Zoom(scroll);

        if (pressedThisFrame)
            dragging = overMap;
        if (!held)
            dragging = false;
        if (dragging)
            Orbit(mouseDelta.x, mouseDelta.y);
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
