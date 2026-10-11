using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[Serializable]
public class EnemyEntry
{
    public GameObject obj;
    [Min(1)] public int value = 1;
}

[Serializable]
public class BossWave
{
    [Min(1)] public int wave = 5;
    public GameObject boss;
    [Tooltip("Shown above the boss health bar. Falls back to the prefab's name.")]
    public string displayName;
    [Tooltip("0 = only on that one wave. 5 = it comes back every 5 waves after (wave 5, 10, 15...).")]
    [Min(0)] public int repeatEvery = 0;
}

public class WaveManager : MonoBehaviour
{
    [SerializeField] private GameObject _player;

    [SerializeField] private List<EnemyEntry> _enemies = new List<EnemyEntry>();

    [Header("Boss waves")]
    [Tooltip("On these waves the normal enemies don't spawn at all. Only the boss does, and the wave ends when it dies.")]
    [SerializeField] private List<BossWave> _bossWaves = new List<BossWave>();

    [Header("Wave budget")]
    [SerializeField] private int _baseWaveValue = 25;
    [SerializeField] private int _waveValueIncrease = 100;
    [SerializeField] private float _waveCooldown = 5f;

    [Header("Spawning over time")]
    [Tooltip("Roughly how long a wave takes to finish spawning, however many enemies it has.")]
    [SerializeField] private float _waveSpawnDuration = 12f;
    [Tooltip("Upper limit on the average gap between spawns, so small waves don't trickle in too slowly.")]
    [SerializeField] private float _maxSpawnGap = 1.5f;
    [Tooltip("Lower limit on the gap between spawns. Without this, huge waves squeeze into the duration and all pop in at once.")]
    [SerializeField] private float _minSpawnGap = 0.35f;
    [Tooltip("Spawning pauses while this many enemies are alive, like survivor-style games. 0 = no cap.")]
    [SerializeField] private int _maxAliveEnemies = 40;

    [Header("Spawn ring around the player")]
    [Tooltip("Keep this larger than the distance from the player to the screen edge to spawn offscreen. " +
             "Lower it if you want to see the spawn pop.")]
    [SerializeField] private float _minSpawnDistance = 8f;
    [SerializeField] private float _maxSpawnDistance = 12f;

    [Header("Spawn on paper only")]
    [Tooltip("Enemies only spawn on unburnt paper. Leave empty to auto-find it, or spawn anywhere if there isn't one.")]
    [SerializeField] private BurnZone _burnZone;
    [Tooltip("How many positions to try before skipping that enemy. Each try squeezes the ring a bit closer to the player.")]
    [SerializeField] private int _spawnAttempts = 12;
    [Tooltip("When the arena is tiny, spawns can get this close to the player at the very least.")]
    [SerializeField] private float _closestSpawnDistance = 3f;

    [Header("Spawn placement (predicting the player's path)")]
    [Tooltip("Chance that a spawn goes ahead of the player. The rest spawn anywhere on the ring so it isn't predictable.")]
    [SerializeField, Range(0f, 1f)] private float _predictedChance = 0.8f;
    [Tooltip("Spawns land within this many degrees either side of the player's heading.")]
    [SerializeField, Range(0f, 180f)] private float _coneAngle = 35f;
    [Tooltip("Higher = heading reacts faster to the player changing direction.")]
    [SerializeField] private float _headingSmoothing = 6f;
    [Tooltip("Below this speed the player counts as standing still and the last heading is reused.")]
    [SerializeField] private float _minHeadingSpeed = 0.5f;

    [Header("Spawn pop")]
    [Tooltip("Length of the scale-punch animation. 0 disables it.")]
    [SerializeField] private float _popDuration = 0.3f;

    // SFX
    [Header("Sounds")]
    [SerializeField] private SoundEffect _waveStartSound = new SoundEffect();
    [Tooltip("Plays when the last enemy of a wave is gone.")]
    [SerializeField] private SoundEffect _waveClearedSound = new SoundEffect();

    private readonly HashSet<GameObject> _waveSpawns = new HashSet<GameObject>();
    private readonly List<EnemyEntry> _affordable = new List<EnemyEntry>(); // reused to avoid allocations
    private readonly List<GameObject> _spawnQueue = new List<GameObject>();

    private float _currentCooldown;
    private int _waveNumber;
    private bool _isSpawning; // true while a wave is still trickling in

    // Player heading tracking
    private Vector2 _lastPlayerPos;
    private Vector2 _smoothedVelocity;
    private Vector2 _heading;
    private bool _hasHeading;

    public int WaveNumber => _waveNumber;

    public event Action<GameObject> OnEnemyDefeated;
    public event Action<int> OnWaveCleared; // passes the wave number that was just cleared
    public event Action<GameObject, string> OnBossSpawned;  // the boss and its display name
    public event Action<GameObject> OnBossDefeated;

    private GameObject _currentBoss;

    private void Start()
    {
        if (_burnZone == null)
            _burnZone = FindAnyObjectByType<BurnZone>();

        if (_player != null)
            _lastPlayerPos = _player.transform.position;
    }

    private void Update()
    {
        TrackPlayerHeading();

        // A wave isn't over until everything has spawned AND been killed
        if (_isSpawning || _waveSpawns.Count > 0) return;

        _currentCooldown += Time.deltaTime;
        if (_currentCooldown < _waveCooldown) return;

        _currentCooldown = 0f;
        _waveNumber++; // wave 1 is the first wave
        SoundManager.Play(_waveStartSound); // SFX

        BossWave bossWave = GetBossForWave(_waveNumber);
        if (bossWave != null)
            SpawnBoss(bossWave); // boss wave: no regular enemies at all
        else
            StartCoroutine(SpawnWaveRoutine(_baseWaveValue + (_waveNumber - 1) * _waveValueIncrease));
    }

    // Works out which way the player is moving from position changes, smoothed so jittery input doesn't swing it around
    private void TrackPlayerHeading()
    {
        if (_player == null || Time.deltaTime <= 0f) return;

        Vector2 position = _player.transform.position;
        Vector2 velocity = (position - _lastPlayerPos) / Time.deltaTime;
        _lastPlayerPos = position;

        float blend = 1f - Mathf.Exp(-_headingSmoothing * Time.deltaTime);
        _smoothedVelocity = Vector2.Lerp(_smoothedVelocity, velocity, blend);

        if (_smoothedVelocity.magnitude > _minHeadingSpeed)
        {
            _heading = _smoothedVelocity.normalized;
            _hasHeading = true;
        }
    }

    private IEnumerator SpawnWaveRoutine(int waveValue)
    {
        _isSpawning = true;
        BuildWaveQueue(waveValue);

        int count = _spawnQueue.Count;
        float averageGap = count > 1
            ? Mathf.Clamp(_waveSpawnDuration / count, _minSpawnGap, Mathf.Max(_minSpawnGap, _maxSpawnGap))
            : 0f;

        for (int i = 0; i < count; i++)
        {
            // Don't flood the screen: wait for the player to thin the crowd before the next one comes in
            while (_maxAliveEnemies > 0 && _waveSpawns.Count >= _maxAliveEnemies && _player != null)
                yield return null;

            if (_player == null) break; // player died, stop spawning

            // Position is picked at spawn time, so it follows wherever the player is heading right now
            if (TryGetSpawnPosition(out Vector2 spawnPosition))
                Spawn(_spawnQueue[i], spawnPosition);
            // else: no unburnt paper anywhere near, so this enemy is skipped rather than spawned in the fire

            if (i < count - 1)
                yield return new WaitForSeconds(averageGap * Random.Range(0.5f, 1.5f));
        }

        _spawnQueue.Clear();
        _isSpawning = false;
    }

    // Keep buying random affordable enemies until nothing fits in the leftover budget.
    private void BuildWaveQueue(int waveValue)
    {
        _spawnQueue.Clear();
        int budget = waveValue;

        while (true)
        {
            _affordable.Clear();
            foreach (var entry in _enemies)
            {
                if (entry.obj != null && entry.value > 0 && entry.value <= budget)
                    _affordable.Add(entry);
            }

            if (_affordable.Count == 0) break;

            EnemyEntry pick = _affordable[Random.Range(0, _affordable.Count)];
            budget -= pick.value;
            _spawnQueue.Add(pick.obj);
        }
    }

    private BossWave GetBossForWave(int wave)
    {
        foreach (BossWave entry in _bossWaves)
        {
            if (entry == null) continue;

            if (wave == entry.wave) return entry;
            if (entry.repeatEvery > 0 && wave > entry.wave && (wave - entry.wave) % entry.repeatEvery == 0)
                return entry;
        }
        return null;
    }

    private void SpawnBoss(BossWave entry)
    {
        if (entry.boss == null)
        {
            Debug.LogWarning($"WaveManager: boss wave {_waveNumber} has no boss prefab assigned, so the wave is empty.", this);
            return;
        }

        // On paper if possible. The boss is the whole wave, so it must spawn even if nothing fits
        if (!TryGetSpawnPosition(out Vector2 position))
            position = RandomPosition(_closestSpawnDistance, _closestSpawnDistance + 2f);

        _currentBoss = Spawn(entry.boss, position);

        string label = string.IsNullOrWhiteSpace(entry.displayName) ? entry.boss.name : entry.displayName;
        OnBossSpawned?.Invoke(_currentBoss, label);
    }

    public GameObject Spawn(GameObject enemy, Vector2 position)
    {
        GameObject obj = Instantiate(enemy, position, Quaternion.identity);

        // Any enemy type (Basic, Melee, Ranged, Dasher...) derives from Enemy
        if (obj.TryGetComponent(out Enemy enemyScript))
            enemyScript.Initialization(_player);

        if (!obj.TryGetComponent(out DestroyTracker tracker))
            tracker = obj.AddComponent<DestroyTracker>();
        tracker.manager = this;

        if (_popDuration > 0f)
        {
            if (!obj.TryGetComponent(out SpawnPop pop))
                pop = obj.AddComponent<SpawnPop>();
            pop.Play(_popDuration);
        }

        _waveSpawns.Add(obj);
        return obj;
    }

    public void NotifyDestroyed(GameObject obj)
    {
        bool removed = _waveSpawns.Remove(obj);
        OnEnemyDefeated?.Invoke(obj);

        if (_currentBoss != null && obj == _currentBoss)
        {
            _currentBoss = null;
            OnBossDefeated?.Invoke(obj);
        }

        // SFX: only when this removal emptied a fully spawned wave, and not while the scene is unloading
        if (removed && _waveSpawns.Count == 0 && !_isSpawning && gameObject.scene.isLoaded)
        {
            SoundManager.Play(_waveClearedSound);
            OnWaveCleared?.Invoke(_waveNumber);
        }
    }

    // A point in the ring around the player, usually in a cone ahead of where they're heading.
    public Vector2 RandomPosition() => RandomPosition(_minSpawnDistance, _maxSpawnDistance);

    private Vector2 RandomPosition(float minDistance, float maxDistance)
    {
        Vector2 center = _player != null ? (Vector2)_player.transform.position : (Vector2)transform.position;
        Vector2 direction;

        if (_hasHeading && Random.value <= _predictedChance)
        {
            float angle = Random.Range(-_coneAngle, _coneAngle);
            direction = (Vector2)(Quaternion.Euler(0f, 0f, angle) * (Vector3)_heading);
        }
        else
        {
            direction = Random.insideUnitCircle.normalized;
            if (direction == Vector2.zero) direction = Vector2.right; // extremely rare edge case
        }

        float distance = Random.Range(minDistance, maxDistance);
        return center + direction * distance;
    }

    // Finds a spawn point on unburnt paper. If the normal ring is all burnt (late game, small arena),
    // each attempt squeezes the ring closer to the player until it finds paper.
    // Returns false if nothing was found, so the caller can skip that enemy.
    private bool TryGetSpawnPosition(out Vector2 position)
    {
        if (_burnZone == null)
        {
            position = RandomPosition(); // no burning paper in the scene, spawn anywhere
            return true;
        }

        int attempts = Mathf.Max(1, _spawnAttempts);
        for (int i = 0; i < attempts; i++)
        {
            float t = attempts > 1 ? (float)i / (attempts - 1) : 0f;
            float minDistance = Mathf.Lerp(_minSpawnDistance, _closestSpawnDistance, t);
            float maxDistance = Mathf.Lerp(_maxSpawnDistance, _closestSpawnDistance + 2f, t);

            position = RandomPosition(minDistance, maxDistance);
            if (!_burnZone.IsBurnt(position))
                return true;
        }

        position = default;
        return false;
    }
}