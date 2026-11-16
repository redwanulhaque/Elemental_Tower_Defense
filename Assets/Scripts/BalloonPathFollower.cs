using System;
using System.Collections.Generic;
using UnityEngine;

public class BalloonPathFollower : MonoBehaviour
{
    [SerializeField] private Transform[] waypoints;
    [SerializeField] private float speed = 1.5f;
    [SerializeField] private bool loop = true;
    // Ghosts with at least this much health play the heavier pop sound.
    private const int BigPopHealth = 50;

    [SerializeField] private int maxHealth = 1;
    [SerializeField] private int livesCost = 1;
    [Tooltip("Money for popping this balloon. 0 = PlayerCurrency.BalloonPopReward per point of max health.")]
    [SerializeField, Min(0)] private int popReward;

    private static readonly List<BalloonPathFollower> active = new List<BalloonPathFollower>();

    private int targetIndex;
    private bool removed;

    // Every balloon currently on the map, for towers to search.
    public static IReadOnlyList<BalloonPathFollower> Active => active;

    public bool IsRemoved => removed;

    // How far along the path this balloon is: whole waypoints passed plus the fraction of the current leg.
    public float PathProgress
    {
        get
        {
            if (waypoints == null || waypoints.Length < 2)
                return 0f;
            if (targetIndex == 0)
                return 0f;

            var from = waypoints[targetIndex - 1].position;
            var to = waypoints[targetIndex].position;
            float leg = Vector3.Distance(from, to);
            float done = leg > 0f ? 1f - Vector3.Distance(transform.position, to) / leg : 1f;
            return targetIndex - 1 + Mathf.Clamp01(done);
        }
    }

    // Where this balloon will be after 'seconds' more travel along its path (it stops at the end).
    public Vector3 PositionAfter(float seconds)
    {
        if (waypoints == null || waypoints.Length < 2)
            return transform.position;

        var pos = transform.position;
        float remaining = speed * SpeedMultiplier * Mathf.Max(0f, seconds);
        int index = targetIndex;
        while (remaining > 0f && index < waypoints.Length)
        {
            var next = waypoints[index].position;
            float leg = Vector3.Distance(pos, next);
            if (leg >= remaining)
                return Vector3.MoveTowards(pos, next, remaining);
            remaining -= leg;
            pos = next;
            index++;
        }
        return pos;
    }

    // The live balloon furthest along the path within 'range' (flat distance) of 'origin', or null.
    public static BalloonPathFollower FindFurthestInRange(Vector3 origin, float range)
    {
        BalloonPathFollower best = null;
        float bestProgress = float.MinValue;
        float rangeSqr = range * range;

        foreach (var balloon in active)
        {
            if (balloon == null || balloon.removed)
                continue;
            var offset = balloon.transform.position - origin;
            offset.y = 0f;
            if (offset.sqrMagnitude > rangeSqr)
                continue;

            float progress = balloon.PathProgress;
            if (progress > bestProgress)
            {
                bestProgress = progress;
                best = balloon;
            }
        }
        return best;
    }

    // Ghosts popped this session (for the game over screen). Reset when a game starts.
    public static int PoppedCount { get; private set; }

    public static void ResetStats() => PoppedCount = 0;

    public int MaxHealth => maxHealth;

    public int Health { get; private set; }

    public float Speed => speed;

    // Temporary speed change from effects such as ice (0.5 = half speed). Managed by BalloonSlow.
    public float SpeedMultiplier { get; set; } = 1f;

    // Raised exactly once when the balloon is popped or escapes off the end of the path.
    public event Action<BalloonPathFollower> Removed;

    private void Awake()
    {
        Health = Mathf.Max(1, maxHealth);
    }

    private void OnEnable()
    {
        active.Add(this);
    }

    private void OnDisable()
    {
        active.Remove(this);
    }

    private void Start()
    {
        if (waypoints == null || waypoints.Length < 2)
        {
            Debug.LogError("BalloonPathFollower requires at least two waypoints.", this);
            enabled = false;
        }
    }

    public void Initialize(Transform[] path, float moveSpeed, int health, int escapeLivesCost, int reward = 0)
    {
        if (path == null || path.Length < 2)
        {
            Debug.LogError("BalloonPathFollower requires at least two waypoints.", this);
            enabled = false;
            return;
        }

        waypoints = path;
        speed = Mathf.Max(0.01f, moveSpeed);
        maxHealth = Mathf.Max(1, health);
        Health = maxHealth;
        livesCost = Mathf.Max(1, escapeLivesCost);
        popReward = Mathf.Max(0, reward);
        loop = false;
        targetIndex = 0;
        transform.position = waypoints[0].position;
    }

    private void Update()
    {
        var target = waypoints[targetIndex];
        transform.position = Vector3.MoveTowards(transform.position, target.position, speed * SpeedMultiplier * Time.deltaTime);

        if (transform.position != target.position)
            return;

        if (targetIndex == waypoints.Length - 1)
        {
            var lives = PlayerLives.Instance;
            if (lives == null)
                Debug.LogError("PlayerLives must be active when a balloon reaches the end of its path.", this);
            else
                lives.LoseLives(livesCost);

            if (!loop)
            {
                Remove();
                return;
            }

            targetIndex = 0;
        }
        else
        {
            targetIndex++;
        }
    }

    public void TakeDamage(int amount)
    {
        if (removed || amount <= 0)
            return;

        Health -= amount;
        if (Health <= 0)
            Pop();
    }

    public void Pop()
    {
        if (removed)
            return;

        PoppedCount++;
        // Extra pitch wobble so a crowd of pops sounds varied.
        // Tough ghosts go out with a heavier pop.
        if (maxHealth >= BigPopHealth)
            Sfx.Play("ghost_pop_big", 0.6f, 0.08f);
        else
            Sfx.Play("ghost_pop", 0.45f, 0.12f);
        var currency = PlayerCurrency.Instance;
        if (currency == null)
            Debug.LogError("PlayerCurrency must be active when a balloon is popped.", this);
        else
            currency.AddMoney(popReward > 0 ? popReward : PlayerCurrency.BalloonPopReward * maxHealth);

        Remove();
    }

    private void Remove()
    {
        if (removed)
            return;

        removed = true;
        Removed?.Invoke(this);
        Destroy(gameObject);
    }
}
