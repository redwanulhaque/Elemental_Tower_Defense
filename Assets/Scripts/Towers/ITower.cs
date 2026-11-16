// Where a tower is allowed to stand.
public enum BuildArea
{
    // Anywhere on the map except ponds and lava ponds (and the road, unless the tower may build on it).
    Ground,
    // Only inside a lava pond.
    LavaPond,
    // Only inside a water pond.
    Water,
    // Only on top of a drifting cloud (one tower per cloud); the tower rides along with it.
    Cloud,
}

// Shared by every tower so placement and UI can treat them alike.
public interface ITower
{
    // Attack range in world units, measured flat on the ground.
    float Range { get; }

    // Whether this tower may be built on the balloon road. Only matters for BuildArea.Ground towers.
    bool CanBuildOnRoad { get; }

    BuildArea BuildArea { get; }
}

// Numbers shown in the shop tooltip when hovering a tower card. Read from the tower prefab, so they always match
// the values the tower really uses.
public interface ITowerStats
{
    // One short line on what the tower is for.
    string Role { get; }

    // (label, value) rows, e.g. ("Damage", "2").
    System.Collections.Generic.IEnumerable<(string label, string value)> Stats { get; }
}

public static class StatFormat
{
    // 0.6 -> "0.6", 2 -> "2", 1.25 -> "1.25"
    public static string Num(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    // Attacks per second as a readable rate: "1 every 1.7s".
    public static string Rate(float perSecond) => perSecond > 0f ? "1 every " + Num(1f / perSecond) + "s" : "-";
}
