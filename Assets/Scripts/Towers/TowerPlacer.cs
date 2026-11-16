using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Click a shop card, then click the map to buy and place that tower.
//   Left click   -> place (if the spot is valid and you can afford it). Hold Shift to keep placing.
//   Right click / Esc -> cancel
// While placing, a ghost of the tower follows the mouse with its range ring:
// green = can build here, red = blocked (on the road, too close to another tower, off the map, not enough money,
// or the tower limit has been reached).
public class TowerPlacer : MonoBehaviour
{
    [SerializeField] private TowerShopPanel shop;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private WaveSpawner waveSpawner;
    [Tooltip("Towers must be placed inside this renderer's bounds.")]
    [SerializeField] private Renderer groundBounds;
    [SerializeField] private Material rangeRingMaterial;

    [Header("Rules")]
    [Tooltip("Most towers the player may have on the map at once.")]
    [SerializeField, Min(1)] private int maxTowers = 20;
    [SerializeField] private float groundHeight = 0f;
    [Tooltip("Half the road's width, measured from the balloon path's centre line.")]
    [SerializeField] private float roadHalfWidth = 0.8f;
    [Tooltip("Radius of a tower's footprint on the ground.")]
    [SerializeField] private float towerRadius = 0.55f;
    [Tooltip("How far the road keeps going past the ends of the balloon path (decorative road extensions).")]
    [SerializeField] private float roadExtension = 30f;

    [Header("Look")]
    [SerializeField] private Color validColor = new Color(0.45f, 1f, 0.45f, 0.9f);
    [SerializeField] private Color invalidColor = new Color(1f, 0.3f, 0.3f, 0.9f);
    [SerializeField] private float ringWidth = 0.06f;

    private const int RingSegments = 64;

    private readonly List<Transform> towers = new List<Transform>();
    private readonly List<Vector3> path = new List<Vector3>();
    private readonly List<PlacementBlocker> blockers = new List<PlacementBlocker>();
    private readonly List<CloudField> cloudFields = new List<CloudField>();

    // NonSerialized: TowerCard is a serializable class, so a script hot-reload during play would otherwise
    // rebuild this as an empty card instead of null and leave the placer "placing" with no ghost.
    [System.NonSerialized] private TowerShopPanel.TowerCard placing;
    private GameObject ghost;
    private LineRenderer ring;
    private float ghostRange;
    private bool ghostCanBuildOnRoad;
    private BuildArea ghostBuildArea;
    private bool spotValid;
    private Vector3 spot;

    public bool IsPlacing => placing != null;

    public int MaxTowers => maxTowers;

    // Towers currently standing on the map.
    public int TowerCount
    {
        get
        {
            towers.RemoveAll(t => t == null);
            return towers.Count;
        }
    }

    public bool AtTowerLimit => TowerCount >= maxTowers;

    // Towers the player has placed (and that are still standing).
    public IReadOnlyList<Transform> Towers
    {
        get
        {
            towers.RemoveAll(t => t == null);
            return towers;
        }
    }

    public Material RangeRingMaterial => rangeRingMaterial;

    private void Awake()
    {
        if (shop == null || worldCamera == null || waveSpawner == null)
        {
            Debug.LogError("TowerPlacer requires a shop panel, a world camera and the wave spawner.", this);
            enabled = false;
            return;
        }

        ring = gameObject.AddComponent<LineRenderer>();
        ring.loop = true;
        ring.useWorldSpace = true;
        ring.positionCount = RingSegments;
        ring.widthMultiplier = ringWidth;
        ring.sharedMaterial = rangeRingMaterial;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.enabled = false;
    }

    private void Start()
    {
        BuildPathPolyline();

        // Towers already standing in the scene still block placement.
        foreach (var mb in FindObjectsByType<MonoBehaviour>())
            if (mb is ITower)
                towers.Add(mb.transform);

        blockers.AddRange(FindObjectsByType<PlacementBlocker>());
        cloudFields.AddRange(FindObjectsByType<CloudField>());
    }

    private void OnEnable()
    {
        if (shop != null)
            shop.CardClicked += OnCardClicked;
    }

    private void OnDisable()
    {
        if (shop != null)
            shop.CardClicked -= OnCardClicked;
        Cancel();
    }

    private void OnCardClicked(TowerShopPanel.TowerCard card)
    {
        if (card.towerPrefab == null)
        {
            Debug.Log(card.displayName + " tower isn't available yet.", this);
            Cancel();
            return;
        }

        if (placing == card)
            return;

        Cancel();
        placing = card;

        ghost = Instantiate(card.towerPrefab);
        ghost.name = card.displayName + " (Ghost)";
        // The ghost is just a preview: it must not attack or animate.
        foreach (var behaviour in ghost.GetComponentsInChildren<MonoBehaviour>())
            behaviour.enabled = false;
        var tower = ghost.GetComponent<ITower>();
        ghostRange = tower != null ? tower.Range : 0f;
        ghostCanBuildOnRoad = tower != null && tower.CanBuildOnRoad;
        ghostBuildArea = tower != null ? tower.BuildArea : BuildArea.Ground;
        ghost.SetActive(false);
    }

    public void Cancel()
    {
        placing = null;
        if (ghost != null)
            Destroy(ghost);
        ghost = null;
        if (ring != null)
            ring.enabled = false;
    }

    private void Update()
    {
        if (placing == null)
            return;

        // The ghost can vanish without us (e.g. a scene change); drop out of placement instead of erroring.
        if (ghost == null)
        {
            Cancel();
            return;
        }

        if (!ReadInput(out var mousePos, out bool click, out bool cancel, out bool keepPlacing))
            return;

        if (cancel)
        {
            Cancel();
            return;
        }

        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        // Cloud towers only preview while the cursor is on a cloud, never on the ground.
        bool onGround = ghostBuildArea == BuildArea.Cloud ? TryGetCloudPoint(mousePos, out spot) : TryGetGroundPoint(mousePos, out spot);
        bool show = onGround && !overUI;

        ghost.SetActive(show);
        ring.enabled = show;
        if (!show)
            return;

        spotValid = !AtTowerLimit && IsValidSpot(spot) && PlayerCurrency.Instance != null && PlayerCurrency.Instance.CanAfford(placing.price);
        ghost.transform.position = spot;
        // Towers that reach the whole map have no range circle; show their footprint so green/red still reads.
        DrawRing(spot, ghostRange > 0f ? ghostRange : towerRadius * 1.6f, spotValid ? validColor : invalidColor);

        if (click)
        {
            if (spotValid)
                TryPlaceAt(spot, keepPlacing);
            else
                Sfx.Play("ui_error", 0.5f, 0.02f);
        }
    }

    // Buys and places the tower being placed at 'point'. Returns false if not placing, the spot is blocked, or it's unaffordable.
    public bool TryPlaceAt(Vector3 point, bool keepPlacing = false)
    {
        if (placing == null || AtTowerLimit || !IsValidSpot(point))
            return false;
        if (PlayerCurrency.Instance == null || !PlayerCurrency.Instance.TrySpend(placing.price))
            return false;

        var tower = Instantiate(placing.towerPrefab, point, Quaternion.Euler(0f, 180f, 0f));
        tower.name = placing.displayName + " Tower";
        tower.AddComponent<PlacedTower>().Init(placing.displayName, placing.price);
        towers.Add(tower.transform);
        Sfx.Play("tower_place", 0.7f);

        // Ride along with the cloud it stands on (keeping its own size).
        if (ghostBuildArea == BuildArea.Cloud)
        {
            var cloud = FindCloudAt(point);
            if (cloud != null)
                tower.transform.SetParent(cloud, true);
        }

        if (!keepPlacing)
            Cancel();
        return true;
    }

    // Removes a placed tower and refunds its sell value (half what was paid). Returns the amount refunded.
    public int Sell(PlacedTower tower)
    {
        if (tower == null)
            return 0;

        int refund = tower.SellValue;
        if (refund > 0 && PlayerCurrency.Instance != null)
            PlayerCurrency.Instance.AddMoney(refund);

        towers.Remove(tower.transform);
        // Unparent first: Destroy is deferred, and a cloud still holding the tower this frame would count as taken.
        tower.transform.SetParent(null, true);
        Destroy(tower.gameObject);
        Sfx.Play("tower_sell", 0.7f, 0.03f);
        return refund;
    }

    private bool ReadInput(out Vector2 mousePos, out bool click, out bool cancel, out bool keepPlacing)
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        mousePos = default;
        click = cancel = keepPlacing = false;
        if (mouse == null)
            return false;
        mousePos = mouse.position.ReadValue();
        click = mouse.leftButton.wasPressedThisFrame;
        cancel = mouse.rightButton.wasPressedThisFrame || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame);
        keepPlacing = keyboard != null && keyboard.shiftKey.isPressed;
#else
        mousePos = Input.mousePosition;
        click = Input.GetMouseButtonDown(0);
        cancel = Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape);
        keepPlacing = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
        return true;
    }

    // The spot on top of the cloud under the cursor, if the cursor is on one.
    private bool TryGetCloudPoint(Vector2 screenPos, out Vector3 point)
    {
        point = default;
        if (!worldCamera.pixelRect.Contains(screenPos))
            return false;
        var ray = worldCamera.ScreenPointToRay(screenPos);
        float best = float.MaxValue;
        bool found = false;
        foreach (var field in cloudFields)
        {
            if (field == null || !field.Raycast(ray, out _, out var hit))
                continue;
            float d = (hit - ray.origin).sqrMagnitude;
            if (d < best)
            {
                best = d;
                point = hit;
                found = true;
            }
        }
        return found;
    }

    private Transform FindCloudAt(Vector3 p)
    {
        foreach (var field in cloudFields)
        {
            var cloud = field != null ? field.CloudAt(p) : null;
            if (cloud != null)
                return cloud;
        }
        return null;
    }

    private bool TryGetGroundPoint(Vector2 screenPos, out Vector3 point)
    {
        point = default;
        if (!worldCamera.pixelRect.Contains(screenPos))
            return false;
        var ray = worldCamera.ScreenPointToRay(screenPos);
        var plane = new Plane(Vector3.up, new Vector3(0f, groundHeight, 0f));
        if (!plane.Raycast(ray, out float distance))
            return false;
        point = ray.GetPoint(distance);
        return true;
    }

    // True if the tower currently being placed may stand at 'p'. Ignores money.
    public bool IsValidSpot(Vector3 p) => IsValidSpot(p, ghostCanBuildOnRoad, ghostBuildArea);

    // True if a tower may stand at 'p', clear of other towers and on the map. Ignores money.
    //   Ground towers: outside ponds / lava ponds and (unless allowed) off the road.
    //   LavaPond / Water towers: inside a lava / water pond, and nowhere else.
    public bool IsValidSpot(Vector3 p, bool canBuildOnRoad, BuildArea area)
    {
        // Cloud towers: on top of a cloud nobody else stands on. Ground rules (map edge, spacing) don't apply up there.
        if (area == BuildArea.Cloud)
            return CloudField.IsFree(FindCloudAt(p));

        if (groundBounds != null)
        {
            var b = groundBounds.bounds;
            if (p.x - towerRadius < b.min.x || p.x + towerRadius > b.max.x ||
                p.z - towerRadius < b.min.z || p.z + towerRadius > b.max.z)
                return false;
        }

        if (area != BuildArea.Ground)
        {
            var kind = area == BuildArea.LavaPond ? PlacementBlocker.Kind.Lava : PlacementBlocker.Kind.Water;
            bool inside = false;
            foreach (var blocker in blockers)
            {
                if (blocker == null || !blocker.isActiveAndEnabled || blocker.AreaKind != kind)
                    continue;
                if (blocker.AllowsBuildingInside(p))
                {
                    inside = true;
                    break;
                }
            }
            if (!inside)
                return false;
        }
        else
        {
            if (!canBuildOnRoad)
            {
                float minRoad = roadHalfWidth + towerRadius;
                for (int i = 0; i + 1 < path.Count; i++)
                    if (DistanceToSegmentXZ(p, path[i], path[i + 1]) < minRoad)
                        return false;
            }

            foreach (var blocker in blockers)
            {
                if (blocker == null || !blocker.isActiveAndEnabled)
                    continue;
                if (blocker.Blocks(p, towerRadius))
                    return false;
            }
        }

        float minGap = towerRadius * 2f;
        for (int i = towers.Count - 1; i >= 0; i--)
        {
            if (towers[i] == null)
            {
                towers.RemoveAt(i);
                continue;
            }
            var d = towers[i].position - p;
            d.y = 0f;
            if (d.sqrMagnitude < minGap * minGap)
                return false;
        }
        return true;
    }

    private void BuildPathPolyline()
    {
        path.Clear();
        var waypoints = waveSpawner.Waypoints;
        if (waypoints.Count < 2)
            return;

        // The road carries on past both ends of the path, so extend the centre line to cover it.
        var first = waypoints[0].position;
        var second = waypoints[1].position;
        path.Add(first + (first - second).normalized * roadExtension);
        foreach (var w in waypoints)
            path.Add(w.position);
        var last = waypoints[waypoints.Count - 1].position;
        var beforeLast = waypoints[waypoints.Count - 2].position;
        path.Add(last + (last - beforeLast).normalized * roadExtension);
    }

    private static float DistanceToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
    {
        var p2 = new Vector2(p.x, p.z);
        var a2 = new Vector2(a.x, a.z);
        var ab = new Vector2(b.x, b.z) - a2;
        float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p2 - a2, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(p2, a2 + ab * t);
    }

    private void DrawRing(Vector3 center, float radius, Color color)
    {
        ring.startColor = ring.endColor = color;
        for (int i = 0; i < RingSegments; i++)
        {
            float a = i * Mathf.PI * 2f / RingSegments;
            ring.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0.05f, Mathf.Sin(a) * radius));
        }
    }
}
