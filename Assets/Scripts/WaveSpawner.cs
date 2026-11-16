using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class WaveSpawner : MonoBehaviour
{
    // One kind of balloon. Tougher types take more hits, move faster and cost more lives if they escape.
    [Serializable]
    public class BalloonType
    {
        public string name = "Red";
        [Min(1)] public int health = 1;
        [Min(0.1f)] public float speed = 1.5f;
        [Min(1)] public int livesCostPerEscape = 1;
        [Min(0.1f)] public float scale = 1f;
        public Material material;
        [Tooltip("Icon shown in the Next Wave box. Leave empty to show the old balloon icon tinted with the material colour.")]
        public Sprite icon;
        [Tooltip("Money for popping one. Grows slower than health so tough ghosts are harder, not a jackpot. 0 = $5 per health point.")]
        [Min(0)] public int popReward;
    }

    // "count" balloons of balloonTypes[typeIndex].
    [Serializable]
    public class Group
    {
        [Min(0)] public int typeIndex;
        [Min(1)] public int count = 1;
    }

    [Serializable]
    public class Wave
    {
        [Min(0.05f)] public float spawnInterval = 1f;
        public Group[] groups;
        // Late-game toughness: multiplies every balloon's health / speed in this wave.
        [NonSerialized] public float healthMultiplier = 1f;
        [NonSerialized] public float speedMultiplier = 1f;

        public int TotalCount
        {
            get
            {
                int total = 0;
                foreach (var g in groups) total += g.count;
                return total;
            }
        }
    }

    [SerializeField] private BalloonType[] balloonTypes =
    {
        new BalloonType { name = "Red",    health = 1,  speed = 1.65f, livesCostPerEscape = 1, scale = 1.00f, popReward = 4 },
        new BalloonType { name = "Blue",   health = 2,  speed = 1.98f, livesCostPerEscape = 2, scale = 1.08f, popReward = 6 },
        new BalloonType { name = "Green",  health = 5,  speed = 2.31f, livesCostPerEscape = 3, scale = 1.16f, popReward = 10 },
        new BalloonType { name = "Yellow", health = 9,  speed = 2.64f, livesCostPerEscape = 4, scale = 1.24f, popReward = 15 },
        new BalloonType { name = "Purple", health = 15, speed = 2.97f, livesCostPerEscape = 5, scale = 1.32f, popReward = 21 },
        new BalloonType { name = "Orange", health = 24, speed = 3.10f, livesCostPerEscape = 6, scale = 1.38f, popReward = 28 },
        new BalloonType { name = "Pink",   health = 35, speed = 3.20f, livesCostPerEscape = 7, scale = 1.44f, popReward = 36 },
        new BalloonType { name = "Cyan",   health = 50, speed = 3.30f, livesCostPerEscape = 8, scale = 1.50f, popReward = 46 },
        new BalloonType { name = "White",  health = 70, speed = 3.40f, livesCostPerEscape = 9, scale = 1.56f, popReward = 58 },
        // Slow, huge-health tank.
        new BalloonType { name = "Black",  health = 120, speed = 2.70f, livesCostPerEscape = 12, scale = 1.70f, popReward = 80 },
    };

    // Endless mode: waves are generated for any round, and the game steps up every 'roundsPerTier' rounds.
    //   - Each new tier brings in a tougher colour, and the weakest colours fade out.
    //   - Every round brings a few more enemies; every tier they also spawn closer together.
    //   - Once every colour is in play, each further tier adds health and speed to all of them.
    [Header("Endless waves")]
    [Tooltip("How many rounds between each difficulty step (new ghost colour, more health and speed).")]
    [SerializeField, Min(1)] private int roundsPerTier = 2;
    [SerializeField, Min(1)] private int startingCount = 8;
    [SerializeField, Min(0)] private int extraPerRound = 1;
    [SerializeField, Min(0)] private int extraPerTier = 4;
    [SerializeField, Min(0.05f)] private float startingInterval = 1f;
    [SerializeField, Min(0f)] private float intervalDropPerTier = 0.08f;
    [SerializeField, Min(0.05f)] private float minInterval = 0.25f;
    [Tooltip("Extra health per tier once all colours are unlocked (0.3 = +30% each tier).")]
    [SerializeField, Min(0f)] private float healthGrowthPerTier = 0.3f;
    [SerializeField, Min(0f)] private float speedGrowthPerTier = 0.04f;
    [SerializeField, Min(1f)] private float maxSpeedMultiplier = 1.5f;

    private readonly Dictionary<int, Wave> generatedWaves = new Dictionary<int, Wave>();

    // Which balance pass the ghost stats in this scene have had (see GhostTypesInstaller).
    [SerializeField, HideInInspector] private int balanceVersion;

    [SerializeField] private BalloonPathFollower balloonPrefab;
    [SerializeField] private Transform waypointsRoot;
    [SerializeField] private Button startButton;

    private Transform[] waypoints;
    private int aliveCount;
    private int pendingSpawns;
    private bool spawning;

    // The balloon path, in order. Empty until Awake has run.
    public IReadOnlyList<Transform> Waypoints => waypoints ?? Array.Empty<Transform>();

    public int RoundsCompleted { get; private set; }

    public bool RoundInProgress => spawning || aliveCount > 0;

    // Balloons still to deal with in the current round: on the map plus not yet spawned.
    public int BalloonsRemaining => aliveCount + pendingSpawns;

    public bool IsGameOver => PlayerLives.Instance != null && PlayerLives.Instance.CurrentLives <= 0;

    // 0-based difficulty tier of a wave: rounds 1-2 are tier 0, rounds 3-4 tier 1, ... (with 2 rounds per step)
    public int TierOf(int waveIndex) => Mathf.Max(0, waveIndex) / roundsPerTier;

    // The wave for any round (0-based), generated on first use.
    public Wave GetWave(int index)
    {
        index = Mathf.Max(0, index);
        if (!generatedWaves.TryGetValue(index, out var wave))
        {
            wave = GenerateWave(index);
            generatedWaves[index] = wave;
        }
        return wave;
    }

    public BalloonType GetBalloonType(int index) => balloonTypes[Mathf.Clamp(index, 0, balloonTypes.Length - 1)];

    // Difficulty settings changed in the Inspector: regenerate waves from the new values.
    private void OnValidate() => generatedWaves.Clear();

    private void Awake()
    {
        if (balloonPrefab == null || waypointsRoot == null || startButton == null ||
            balloonTypes == null || balloonTypes.Length == 0)
        {
            Debug.LogError("WaveSpawner requires a balloon prefab, a waypoints root, a start button and balloon types.", this);
            enabled = false;
            return;
        }

        waypoints = new Transform[waypointsRoot.childCount];
        for (int i = 0; i < waypoints.Length; i++)
            waypoints[i] = waypointsRoot.GetChild(i);

        if (waypoints.Length < 2)
        {
            Debug.LogError("WaveSpawner requires at least two waypoints under the waypoints root.", this);
            enabled = false;
        }
    }

    private void Start()
    {
        if (!enabled)
            return;

        if (RoundDisplay.Instance != null)
            RoundDisplay.Instance.SetRound(1);

        startButton.interactable = true;
    }

    public void StartNextRound()
    {
        if (!enabled || RoundInProgress || IsGameOver)
            return;

        startButton.interactable = false;
        Sfx.Play("round_start", 0.7f, 0f);
        StartCoroutine(SpawnWave(RoundsCompleted));
    }

    // Round index at which balloon type 'k' first appears: the first round of tier k (rounds 3, 5, 7, 9... with 2 per step).
    private int UnlockIndex(int k) => Mathf.Max(0, k) * roundsPerTier;

    private Wave GenerateWave(int index)
    {
        int tier = TierOf(index);
        int step = index % roundsPerTier;
        int last = balloonTypes.Length - 1;

        int newest = 0;
        while (newest < last && index >= UnlockIndex(newest + 1))
            newest++;
        int oldest = Mathf.Max(0, newest - 3); // the weakest colours drop out as tougher ones arrive

        // Tougher colours make up more of the wave; a colour that has only just arrived comes in small numbers.
        var weights = new float[newest - oldest + 1];
        float weightSum = 0f;
        for (int k = oldest; k <= newest; k++)
        {
            float w = 1f + 0.2f * (k - oldest);
            if (k == newest && k > 0 && index - UnlockIndex(k) < roundsPerTier)
                w = 0.6f;
            weights[k - oldest] = w;
            weightSum += w;
        }

        int total = startingCount + index * extraPerRound + tier * extraPerTier;
        var groups = new Group[weights.Length];
        for (int i = 0; i < groups.Length; i++)
            groups[i] = new Group { typeIndex = oldest + i, count = Mathf.Max(1, Mathf.RoundToInt(total * weights[i] / weightSum)) };

        int tiersPastAllColours = Mathf.Max(0, tier - TierOf(UnlockIndex(last)));
        return new Wave
        {
            groups = groups,
            spawnInterval = Mathf.Max(minInterval, startingInterval - intervalDropPerTier * tier - 0.02f * step),
            healthMultiplier = 1f + healthGrowthPerTier * tiersPastAllColours,
            speedMultiplier = Mathf.Min(maxSpeedMultiplier, 1f + speedGrowthPerTier * tiersPastAllColours),
        };
    }

    // Mixes all groups together; tougher types lean towards the end of the wave.
    private List<BalloonType> BuildSpawnOrder(int waveIndex)
    {
        var wave = GetWave(waveIndex);
        var rng = new System.Random(1000 + waveIndex);
        var entries = new List<(float key, BalloonType type)>();
        foreach (var g in wave.groups)
            for (int i = 0; i < g.count; i++)
                entries.Add(((float)rng.NextDouble() + g.typeIndex * 0.35f, balloonTypes[g.typeIndex]));
        entries.Sort((a, b) => a.key.CompareTo(b.key));

        var order = new List<BalloonType>(entries.Count);
        foreach (var e in entries) order.Add(e.type);
        return order;
    }

    private IEnumerator SpawnWave(int waveIndex)
    {
        var wave = GetWave(waveIndex);
        var order = BuildSpawnOrder(waveIndex);

        spawning = true;
        pendingSpawns = order.Count;
        foreach (var type in order)
        {
            if (IsGameOver)
                break;

            pendingSpawns--;
            SpawnBalloon(type, wave);
            yield return new WaitForSeconds(wave.spawnInterval);
        }

        pendingSpawns = 0;
        spawning = false;
        CheckRoundComplete();
    }

    private void SpawnBalloon(BalloonType type, Wave wave)
    {
        var balloon = Instantiate(balloonPrefab, waypoints[0].position, Quaternion.identity, transform);
        int health = Mathf.CeilToInt(type.health * wave.healthMultiplier);
        // Late-game health growth makes ghosts harder without paying more.
        balloon.Initialize(waypoints, type.speed * wave.speedMultiplier, health, type.livesCostPerEscape, type.popReward);
        balloon.transform.localScale = Vector3.one * type.scale;

        if (type.material != null)
        {
            var tint = balloon.GetComponent<BalloonTint>();
            if (tint != null)
            {
                // Enemies that list their colourable parts (e.g. the ghost) tint only those.
                tint.Apply(type.material);
            }
            else
            {
                foreach (var r in balloon.GetComponentsInChildren<MeshRenderer>())
                    if (r.name != "Balloon String")
                        r.sharedMaterial = type.material;
            }
        }

        aliveCount++;
        balloon.Removed += OnBalloonRemoved;
    }

    private void OnBalloonRemoved(BalloonPathFollower balloon)
    {
        balloon.Removed -= OnBalloonRemoved;
        aliveCount--;
        CheckRoundComplete();
    }

    private void CheckRoundComplete()
    {
        if (RoundInProgress)
            return;

        if (IsGameOver)
        {
            Debug.Log("Game over: no lives left.", this);
            startButton.interactable = false;
            return;
        }

        RoundsCompleted++;
        Sfx.Play("round_clear", 0.7f, 0f);

        if (RoundDisplay.Instance != null)
            RoundDisplay.Instance.SetRound(RoundsCompleted + 1);

        startButton.interactable = true;
    }
}
