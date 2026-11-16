using UnityEngine;

// Marks an area of the map that ordinary towers can't be built in (a pond, a lava pond...). TowerPlacer respects it.
// Either a circle (Radius, in this object's local units) or, if Bounds Source is set, an oval that
// fits that renderer's footprint (good for irregular ponds).
// A tower whose BuildArea matches this blocker's Kind must instead be built INSIDE it (see AllowsBuildingInside).
public class PlacementBlocker : MonoBehaviour
{
    public enum Kind { Water, Lava }

    [SerializeField] private Kind kind = Kind.Water;
    [Tooltip("Blocked radius in this object's local units (scales with the object). Ignored if Bounds Source is set.")]
    [SerializeField, Min(0f)] private float radius = 1f;
    [Tooltip("Optional: block the oval footprint of this renderer instead of a circle.")]
    [SerializeField] private Renderer boundsSource;
    [Tooltip("For towers that must be built inside this area: how far in from the edge (world units) they have to stay.")]
    [SerializeField, Min(0f)] private float insideMargin = 0f;

    public Kind AreaKind => kind;

    public float WorldRadius => radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));

    // True if a tower footprint of radius 'margin' centred at 'p' would overlap this area.
    // A negative margin shrinks the area instead.
    public bool Blocks(Vector3 p, float margin)
    {
        if (boundsSource != null)
        {
            var b = boundsSource.bounds;
            float rx = b.extents.x + margin, rz = b.extents.z + margin;
            if (rx <= 0f || rz <= 0f)
                return false;
            float dx = (p.x - b.center.x) / rx, dz = (p.z - b.center.z) / rz;
            return dx * dx + dz * dz < 1f;
        }

        float r = WorldRadius + margin;
        if (r <= 0f)
            return false;
        var d = transform.position - p;
        d.y = 0f;
        return d.magnitude < r;
    }

    // True if a tower that has to live in this kind of area may stand at 'p' (well inside the edge).
    public bool AllowsBuildingInside(Vector3 p) => Blocks(p, -insideMargin);

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);
        DrawRing(0f);
        if (insideMargin > 0f)
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
            DrawRing(-insideMargin);
        }
    }

    private void DrawRing(float margin)
    {
        const int segments = 40;
        Vector3 c = transform.position;
        float rx = WorldRadius + margin, rz = WorldRadius + margin;
        if (boundsSource != null)
        {
            var b = boundsSource.bounds;
            c = b.center;
            rx = b.extents.x + margin;
            rz = b.extents.z + margin;
        }
        if (rx <= 0f || rz <= 0f)
            return;
        var prev = c + new Vector3(rx, 0.05f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var next = c + new Vector3(Mathf.Cos(a) * rx, 0.05f, Mathf.Sin(a) * rz);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}
