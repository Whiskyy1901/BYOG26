using System.Collections;
using UnityEngine;

public class RangedEnemy : Enemy
{
    [Header("Ranged")]
    [Tooltip("Starts shooting once the player is this close. It keeps shooting while it moves.")]
    [SerializeField] private float _shootRange = 7f;
    [SerializeField] private float _fireInterval = 1.5f;
    [SerializeField] private Transform _firePos; // optional, falls back to the enemy's position

    [Header("Positioning")]
    [Tooltip("The distance it tries to hold from the player. Keep this below Shoot Range.")]
    [SerializeField] private float _preferredDistance = 5.5f;
    [Tooltip("How far off the preferred distance it can be before it moves at full speed to correct. " +
             "Bigger = softer, less twitchy.")]
    [SerializeField] private float _distanceTolerance = 2f;
    [Tooltip("How much of its speed goes into sidestepping once it's in range. 0 = stands and shoots, 1 = full speed.")]
    [SerializeField, Range(0f, 1f)] private float _strafeAmount = 0.8f;
    [Tooltip("It swaps strafe direction at a random time between these two values (seconds).")]
    [SerializeField] private Vector2 _strafeSwitchTime = new Vector2(1f, 2.5f);

    [Header("Projectile")]
    [SerializeField] private GameObject _bullet;
    [SerializeField] private float _bulletSpeed = 8f;
    [SerializeField] private float _spread = 3f; 

    [Header("Burst (1 = single shot)")]
    [SerializeField] private int _burstCount = 1;
    [SerializeField] private float _burstInterval = 0.1f;

    // SFX
    [Header("Ranged Sounds")]
    [Tooltip("Plays for every bullet, so a burst plays it once per shot.")]
    [SerializeField] private SoundEffect _shootSound = new SoundEffect();

    private float _fireTimer;
    private bool _isBursting;
    private float _strafeDirection = 1f; // 1 = one side, -1 = the other
    private float _strafeTimer;

    private void OnValidate()
    {
        _preferredDistance = Mathf.Min(_preferredDistance, _shootRange);
    }

    protected override void Awake()
    {
        base.Awake();
        _damageOnContact = false; // this enemy only hurts with bullets

        _strafeDirection = Random.value < 0.5f ? -1f : 1f; // so a group doesn't all circle the same way
        _strafeTimer = Random.Range(_strafeSwitchTime.x, _strafeSwitchTime.y);
    }

    protected override void Behave()
    {
        float distance = DistanceToPlayer;
        Vector2 toPlayer = DirectionToPlayer;

        Move(distance, toPlayer);

        // Shoots whenever the player is in range, including while it's moving
        _fireTimer += Time.fixedDeltaTime;
        if (distance <= _shootRange && _fireTimer >= _fireInterval && !_isBursting)
        {
            _fireTimer = 0f;
            StartCoroutine(FireBurst());
        }
    }

    private void Move(float distance, Vector2 toPlayer)
    {
        // Out of range: just close the gap
        if (distance > _shootRange)
        {
            _rb.linearVelocity = toPlayer * _speed;
            return;
        }

        // In range: -1 (too close, back off) to +1 (too far, move in), easing to 0 at the preferred distance
        float radial = Mathf.Clamp((distance - _preferredDistance) / Mathf.Max(0.01f, _distanceTolerance), -1f, 1f);

        // Swap strafe direction now and then so it isn't predictable
        _strafeTimer -= Time.fixedDeltaTime;
        if (_strafeTimer <= 0f)
        {
            _strafeDirection = -_strafeDirection;
            _strafeTimer = Random.Range(_strafeSwitchTime.x, _strafeSwitchTime.y);
        }

        // Sideways = perpendicular to the line toward the player
        Vector2 sideways = new Vector2(-toPlayer.y, toPlayer.x) * (_strafeDirection * _strafeAmount);

        Vector2 move = toPlayer * radial + sideways;
        if (move.sqrMagnitude > 1f) move.Normalize(); // diagonals shouldn't be faster

        _rb.linearVelocity = move * _speed;
    }

    private IEnumerator FireBurst()
    {
        _isBursting = true;

        for (int i = 0; i < _burstCount; i++)
        {
            if (_player == null) break;
            Shoot();
            yield return new WaitForSeconds(_burstInterval);
        }

        _isBursting = false;
    }

    private void Shoot()
    {
        Vector2 origin = _firePos != null ? (Vector2)_firePos.position : (Vector2)transform.position;
        Vector2 dir = (Vector2)_player.transform.position - origin;

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg
                      + Random.Range(-_spread * 0.5f, _spread * 0.5f);

        GameObject bullet = Instantiate(_bullet, origin, Quaternion.Euler(0f, 0f, angle));
        SoundManager.Play(_shootSound); // SFX

        if (bullet.TryGetComponent<Damage>(out var damage))
            damage.Initialization(_damage);

        if (bullet.TryGetComponent<Move_Forward>(out var move))
            move.Initialization(_bulletSpeed);
    }
}