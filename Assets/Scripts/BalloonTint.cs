using UnityEngine;

// Lists the parts of an enemy that take the balloon's colour (red / blue / green ...).
// Anything not listed here (eyes, horns, fangs...) keeps its own look when WaveSpawner tints the enemy.
public class BalloonTint : MonoBehaviour
{
    [SerializeField] private Renderer[] renderers;

    public void Apply(Material material)
    {
        if (renderers == null || material == null)
            return;

        foreach (var r in renderers)
            if (r != null)
                r.sharedMaterial = material;
    }
}
