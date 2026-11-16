using UnityEngine;

// Ghost enemy visuals: always turns its face to the camera, floats up and down, sways and swings its arms.
// Purely cosmetic: it only moves its own child objects, never the enemy's path position.
public class GhostBalloonVisual : MonoBehaviour
{
    [SerializeField] private Transform armLeft;
    [SerializeField] private Transform armRight;
    [SerializeField] private float bobHeight = 0.07f;
    [SerializeField] private float bobSpeed = 2.4f;
    [SerializeField] private float swayDegrees = 5f;
    [SerializeField] private float armSwingDegrees = 16f;

    private Camera cam;
    private float phase;
    private Vector3 restPosition;
    private Quaternion armLeftRest = Quaternion.identity;
    private Quaternion armRightRest = Quaternion.identity;

    private void Awake()
    {
        // Stagger ghosts so a wave doesn't bob in lockstep.
        phase = Random.Range(0f, Mathf.PI * 2f);
        restPosition = transform.localPosition;
        if (armLeft != null) armLeftRest = armLeft.localRotation;
        if (armRight != null) armRightRest = armRight.localRotation;
    }

    private void LateUpdate()
    {
        float t = Time.time * bobSpeed + phase;
        transform.localPosition = restPosition + Vector3.up * (Mathf.Sin(t) * bobHeight);

        if (cam == null)
            cam = Camera.main;

        var face = transform.parent != null ? transform.parent.rotation : Quaternion.identity;
        if (cam != null)
        {
            var toCamera = cam.transform.position - transform.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude > 0.0001f)
                face = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
        }
        transform.rotation = face * Quaternion.Euler(Mathf.Sin(t * 0.7f) * swayDegrees * 0.5f, 0f, Mathf.Sin(t * 0.9f + 1f) * swayDegrees);

        if (armLeft != null)
            armLeft.localRotation = armLeftRest * Quaternion.Euler(Mathf.Sin(t * 1.3f) * armSwingDegrees, 0f, 0f);
        if (armRight != null)
            armRight.localRotation = armRightRest * Quaternion.Euler(Mathf.Sin(t * 1.3f + 1.6f) * armSwingDegrees, 0f, 0f);
    }
}
