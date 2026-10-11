using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public enum BossAttack
{
    SwingCombo,   // walks up and swings: quick, quick, then a slow heavy one
    SlamRing,     // slow overhead slam, then a ring of bullets bursts out
    DashChain,    // long charge-up, then 1+ dashes that re-aim between each
    DashFan,      // one dash, then a fan of bullets right after
    AimedBurst,   // keeps its distance and fires a quick burst at you
    Fan,          // two fans of bullets, the second one fills the gaps of the first
    RingWaves,    // rings of bullets with the gaps alternating each wave
    Spiral,       // spinning stream of bullets for a few seconds
    StrafeFire    // circles you and chips away with single shots
}

[Serializable]
public class BossPhase
{
    [Tooltip("The boss enters this phase once its health fraction drops to this or below. First phase = 1.")]
    [Range(0f, 1f)] public float healthThreshold = 1f;

    [Tooltip("Attacks run in exactly this order, then loop. A fixed order is what makes the fight learnable.")]
    public List<BossAttack> sequence = new List<BossAttack>();

    [Tooltip("Scales every windup and recovery. Lower = faster, harder. Telegraphs never drop below Min Telegraph.")]
    public float tempo = 1f;
    public float moveSpeedMultiplier = 1f;

    [Min(1)] public int comboSwings = 2;
    [Min(1)] public int dashesPerCharge = 1;
    [Min(1)] public int burstShots = 3;
    [Min(1)] public int fanBullets = 5;
    [Min(3)] public int ringBullets = 10;
    [Min(1)] public int spiralArms = 2;
}

/// <summary>
/// Boss that mixes the three regular enemy types: melee swings, dash charges and ranged attacks.
/// It runs through a fixed list of attacks per phase, every attack is telegraphed, and heavy attacks
/// end in a recovery window where it just stands there, so the fight is about learning the patterns.
/// </summary>
public class ChungusBoss : Enemy
{
    private enum MoveMode { Hold, Chase, Dash, Strafe }

    [Header("Phases")]
    [SerializeField] private List<BossPhase> _phases = DefaultPhases();
    [Tooltip("Pause before the first attack so the player can read the boss.")]
    [SerializeField] private float _introDelay = 1.5f;
    [Tooltip("Breather between attacks. The boss slowly walks toward you.")]
    [SerializeField] private float _gapBetweenAttacks = 0.6f;
    [Tooltip("No telegraph is ever shorter than this, however high the tempo, so every attack stays reactable.")]
    [SerializeField] private float _minTelegraph = 0.3f;
    [Tooltip("Boss stands still and roars when it enters a new phase. Free hits for you.")]
    [SerializeField] private float _phaseTransitionTime = 1.5f;

    [Header("Melee")]
    [Tooltip("Stops and swings when this close.")]
    [SerializeField] private float _swingRange = 2.2f;
    [Tooltip("The swing hits if you're within this when it lands. Never smaller than Swing Range + Hit Reach Margin.")]
    [SerializeField] private float _swingReach = 2.8f;
    [SerializeField] private float _hitReachMargin = 0.4f;
    [SerializeField] private float _swingWindup = 0.6f;
    [SerializeField] private float _swingDamage = 2f;
    [Tooltip("The last swing of a combo does this much more damage and takes longer to wind up.")]
    [SerializeField] private float _heavyMultiplier = 1.5f;
    [SerializeField] private float _slamWindup = 1f;
    [SerializeField] private float _slamReach = 3.5f;
    [SerializeField] private float _slamDamage = 3f;
    [Tooltip("How long it will chase you to get in swing range before giving up and swinging anyway.")]
    [SerializeField] private float _approachTimeout = 3f;
    [SerializeField] private float _comboRecovery = 1f;
    [SerializeField] private float _slamRecovery = 1.4f;

    [Header("Dash")]
    [Tooltip("The long charge-up. It follows you, then locks its aim for the last Aim Lock Time.")]
    [SerializeField] private float _dashCharge = 1f;
    [SerializeField] private float _aimLockTime = 0.3f;
    [Tooltip("Short re-aim between chained dashes.")]
    [SerializeField] private float _dashChainPause = 0.45f;
    [SerializeField] private float _dashSpeed = 16f;
    [SerializeField] private float _dashDuration = 0.35f;
    [SerializeField] private float _dashHitRadius = 1.8f;
    [SerializeField] private float _dashDamage = 2f;
    [Tooltip("The punish window after a dash chain.")]
    [SerializeField] private float _dashRecovery = 1.6f;
    [Tooltip("Optional. A LineRenderer that shows the dash direction. Yellow while aiming, red once locked.")]
    [SerializeField] private LineRenderer _aimLine;
    [SerializeField] private Color _aimingLineColor = new Color(1f, 0.9f, 0.2f, 0.6f);
    [SerializeField] private Color _lockedLineColor = new Color(1f, 0.2f, 0.1f, 0.8f);

    [Header("Ranged")]
    [SerializeField] private GameObject _bullet;
    [Tooltip("Optional. Aimed shots come from here. Rings and slams come from the boss's centre.")]
    [SerializeField] private Transform _firePos;
    [SerializeField] private float _bulletSpeed = 9f;
    [SerializeField] private float _bulletDamage = 1f;
    [SerializeField] private float _shotWindup = 0.5f;
    [SerializeField] private float _burstInterval = 0.18f;
    [SerializeField] private float _aimedSpread = 4f;
    [SerializeField] private float _fanArc = 70f;
    [SerializeField] private float _fanWindup = 0.7f;
    [SerializeField] private float _fanVolleyGap = 0.5f;
    [SerializeField] private int _ringWaves = 3;
    [SerializeField] private float _ringWindup = 0.8f;
    [SerializeField] private float _ringWaveGap = 0.5f;
    [SerializeField] private float _spiralDuration = 2.5f;
    [SerializeField] private float _spiralInterval = 0.07f;
    [Tooltip("Degrees the spiral turns between shots.")]
    [SerializeField] private float _spiralStep = 13f;
    [SerializeField] private float _strafeDuration = 3f;
    [SerializeField] private float _strafeFireInterval = 0.9f;
    [Tooltip("The distance it holds from you while strafing and in bursts.")]
    [SerializeField] private float _strafeDistance = 6f;
    [SerializeField] private float _strafeTolerance = 2f;
    [SerializeField] private float _rangedRecovery = 0.8f;

    [Header("Telegraph Colours")]
    [SerializeField] private Color _meleeColor = Color.red;
    [SerializeField] private Color _slamColor = new Color(1f, 0.5f, 0f);
    [SerializeField] private Color _dashColor = Color.yellow;
    [SerializeField] private Color _rangedColor = Color.cyan;
    [SerializeField] private Color _phaseColor = Color.magenta;

    [Header("Camera Shake")]
    [SerializeField] private float _heavyShake = 0.25f;
    [SerializeField] private float _slamShake = 0.45f;

    // SFX (all optional)
    [Header("Sounds")]
    [SerializeField] private SoundEffect _telegraphSound = new SoundEffect();
    [SerializeField] private SoundEffect _swingSound = new SoundEffect();
    [SerializeField] private SoundEffect _slamSound = new SoundEffect();
    [SerializeField] private SoundEffect _dashSound = new SoundEffect();
    [SerializeField] private SoundEffect _shootSound = new SoundEffect();
    [SerializeField] private SoundEffect _phaseSound = new SoundEffect();

    private Health _health;
    private MoveMode _move = MoveMode.Hold;
    private float _chaseFactor = 1f;
    private Vector2 _dashDir = Vector2.right;
    private bool _dashHit;
    private float _strafeDir = 1f;
    private float _strafeTimer;
    private float _spiralDir = 1f;
    private int _phaseIndex;
    private int _seqIndex;

    private BossPhase Phase => _phases[Mathf.Clamp(_phaseIndex, 0, _phases.Count - 1)];
    private Vector2 Muzzle => _firePos != null ? (Vector2)_firePos.position : (Vector2)transform.position;

    // ---------------- Default fight ----------------

    private static List<BossPhase> DefaultPhases()
    {
        return new List<BossPhase>
        {
            new BossPhase
            {
                healthThreshold = 1f, tempo = 1f, moveSpeedMultiplier = 1f,
                comboSwings = 2, dashesPerCharge = 1, burstShots = 3, fanBullets = 5, ringBullets = 10, spiralArms = 2,
                sequence = new List<BossAttack>
                {
                    BossAttack.SwingCombo, BossAttack.Fan, BossAttack.DashChain, BossAttack.AimedBurst
                }
            },
            new BossPhase
            {
                healthThreshold = 0.66f, tempo = 0.9f, moveSpeedMultiplier = 1.15f,
                comboSwings = 3, dashesPerCharge = 2, burstShots = 4, fanBullets = 7, ringBullets = 14, spiralArms = 2,
                sequence = new List<BossAttack>
                {
                    BossAttack.SwingCombo, BossAttack.SlamRing, BossAttack.DashChain,
                    BossAttack.RingWaves, BossAttack.StrafeFire, BossAttack.DashFan
                }
            },
            new BossPhase
            {
                healthThreshold = 0.33f, tempo = 0.8f, moveSpeedMultiplier = 1.3f,
                comboSwings = 3, dashesPerCharge = 4, burstShots = 5, fanBullets = 9, ringBullets = 16, spiralArms = 3,
                sequence = new List<BossAttack>
                {
                    BossAttack.DashChain, BossAttack.Spiral, BossAttack.SlamRing, BossAttack.DashFan,
                    BossAttack.SwingCombo, BossAttack.RingWaves, BossAttack.AimedBurst
                }
            }
        };
    }

    // ---------------- Setup ----------------

    protected override void Awake()
    {
        base.Awake();
        _damageOnContact = false; // every hit comes from a telegraphed attack, never from just touching it

        _health = GetComponent<Health>();
        _strafeDir = Random.value < 0.5f ? -1f : 1f;
        _strafeTimer = Random.Range(1f, 2.2f);

        if (_aimLine != null)
        {
            _aimLine.useWorldSpace = true;
            _aimLine.positionCount = 2;
            _aimLine.enabled = false;
        }
    }

    // Start only runs once the Enemy component is enabled, so with the spawn pop the fight begins after it finishes
    protected override void Start()
    {
        base.Start();
        StartCoroutine(Brain());
    }

    // ---------------- Movement (runs every physics tick, driven by the attack coroutines) ----------------

    protected override void Behave()
    {
        switch (_move)
        {
            case MoveMode.Hold:
                Stop();
                break;

            case MoveMode.Chase:
                if (DistanceToPlayer > _swingRange * 0.8f)
                    _rb.linearVelocity = DirectionToPlayer * (_speed * Phase.moveSpeedMultiplier * _chaseFactor);
                else
                    Stop();
                break;

            case MoveMode.Dash:
                _rb.linearVelocity = _dashDir * _dashSpeed;
                if (!_dashHit && DistanceToPlayer <= _dashHitRadius)
                {
                    _dashHit = true; // one hit per dash
                    DamagePlayer(_dashDamage);
                }
                break;

            case MoveMode.Strafe:
                StrafeMove();
                break;
        }
    }

    private void StrafeMove()
    {
        Vector2 toPlayer = DirectionToPlayer;
        float radial = Mathf.Clamp((DistanceToPlayer - _strafeDistance) / Mathf.Max(0.01f, _strafeTolerance), -1f, 1f);

        _strafeTimer -= Time.fixedDeltaTime;
        if (_strafeTimer <= 0f)
        {
            _strafeDir = -_strafeDir;
            _strafeTimer = Random.Range(1f, 2.2f);
        }

        Vector2 sideways = new Vector2(-toPlayer.y, toPlayer.x) * (_strafeDir * 0.8f);
        Vector2 move = toPlayer * radial + sideways;
        if (move.sqrMagnitude > 1f) move.Normalize();

        _rb.linearVelocity = move * (_speed * Phase.moveSpeedMultiplier);
    }

    // ---------------- The brain ----------------

    private IEnumerator Brain()
    {
        yield return new WaitForSeconds(_introDelay);

        while (true)
        {
            if (_player == null || _phases == null || _phases.Count == 0)
            {
                _move = MoveMode.Hold;
                yield return null;
                continue;
            }

            // Phases only change between attacks, never in the middle of one
            int newPhase = CurrentPhaseIndex();
            if (newPhase != _phaseIndex)
            {
                _phaseIndex = newPhase;
                _seqIndex = 0;
                yield return StartCoroutine(PhaseTransition());
            }

            List<BossAttack> sequence = Phase.sequence;
            if (sequence == null || sequence.Count == 0)
            {
                yield return null;
                continue;
            }

            BossAttack attack = sequence[_seqIndex % sequence.Count];
            _seqIndex++;

            yield return StartCoroutine(RunAttack(attack));

            // Back to neutral, then a short breather while it walks toward you
            ResetTint();
            HideLine();
            yield return StartCoroutine(Reposition(_gapBetweenAttacks));
        }
    }

    private int CurrentPhaseIndex()
    {
        float fraction = _health != null ? _health.CurrentHealth / Mathf.Max(0.01f, _health.MaxHealth) : 1f;

        int index = 0;
        for (int i = 0; i < _phases.Count; i++)
            if (fraction <= _phases[i].healthThreshold) index = i;
        return index;
    }

    private IEnumerator PhaseTransition()
    {
        _move = MoveMode.Hold;
        Tint(_phaseColor);
        SoundManager.Play(_phaseSound);
        Shake(_slamShake);

        yield return new WaitForSeconds(_phaseTransitionTime);
        ResetTint();
    }

    private IEnumerator RunAttack(BossAttack attack)
    {
        switch (attack)
        {
            case BossAttack.SwingCombo: yield return StartCoroutine(SwingCombo()); break;
            case BossAttack.SlamRing:   yield return StartCoroutine(SlamRing()); break;
            case BossAttack.DashChain:  yield return StartCoroutine(DashChain()); break;
            case BossAttack.DashFan:    yield return StartCoroutine(DashFan()); break;
            case BossAttack.AimedBurst: yield return StartCoroutine(AimedBurst()); break;
            case BossAttack.Fan:        yield return StartCoroutine(FanAttack()); break;
            case BossAttack.RingWaves:  yield return StartCoroutine(RingWaves()); break;
            case BossAttack.Spiral:     yield return StartCoroutine(Spiral()); break;
            case BossAttack.StrafeFire: yield return StartCoroutine(StrafeFire()); break;
        }
    }

    // ---------------- Melee attacks ----------------

    private IEnumerator SwingCombo()
    {
        int swings = Phase.comboSwings;

        for (int i = 0; i < swings; i++)
        {
            yield return StartCoroutine(Approach(_swingRange, _approachTimeout));

            // Rhythm: quick, quick ... then a slower, harder finisher
            bool finisher = i == swings - 1 && swings > 1;
            yield return StartCoroutine(Swing(finisher ? _heavyMultiplier : 1f, finisher ? 1.5f : 0.8f));

            if (i < swings - 1)
                yield return new WaitForSeconds(Rec(0.2f));
        }

        yield return StartCoroutine(Recover(_comboRecovery));
    }

    private IEnumerator Swing(float damageMultiplier, float windupMultiplier)
    {
        _move = MoveMode.Hold;
        Tint(_meleeColor);
        SoundManager.Play(_telegraphSound);

        yield return new WaitForSeconds(Tel(_swingWindup * windupMultiplier));

        SoundManager.Play(_swingSound);
        if (PlayerDistance() <= Mathf.Max(_swingReach, _swingRange + _hitReachMargin))
            DamagePlayer(_swingDamage * damageMultiplier);

        Shake(damageMultiplier > 1f ? _heavyShake : 0.1f);
        ResetTint();
    }

    private IEnumerator SlamRing()
    {
        yield return StartCoroutine(Approach(_swingRange, _approachTimeout));

        _move = MoveMode.Hold;
        Tint(_slamColor);
        SoundManager.Play(_telegraphSound);

        yield return new WaitForSeconds(Tel(_slamWindup));

        SoundManager.Play(_slamSound);
        if (PlayerDistance() <= _slamReach)
            DamagePlayer(_slamDamage);

        Shake(_slamShake);
        FireRing(Phase.ringBullets, 0f);
        ResetTint();

        yield return StartCoroutine(Recover(_slamRecovery));
    }

    // ---------------- Dash attacks ----------------

    private IEnumerator DashChain()
    {
        yield return StartCoroutine(DashSequence(Phase.dashesPerCharge));
        yield return StartCoroutine(Recover(_dashRecovery));
    }

    private IEnumerator DashFan()
    {
        yield return StartCoroutine(DashSequence(1));

        // A beat after the dash, then a fan at wherever you ended up
        yield return new WaitForSeconds(Rec(0.3f));
        Tint(_rangedColor);
        FireFan(Phase.fanBullets, 0f);

        yield return StartCoroutine(Recover(_dashRecovery * 0.7f));
    }

    private IEnumerator DashSequence(int dashes)
    {
        _move = MoveMode.Hold;
        Tint(_dashColor);
        SoundManager.Play(_telegraphSound);

        // The first charge-up is the long, readable one. The aim follows you, then locks
        yield return StartCoroutine(AimDash(Tel(_dashCharge)));

        for (int i = 0; i < dashes; i++)
        {
            yield return StartCoroutine(DashOnce());

            if (i < dashes - 1)
                yield return StartCoroutine(AimDash(Tel(_dashChainPause))); // short re-aim between dashes
        }

        HideLine();
        ResetTint();
    }

    private IEnumerator AimDash(float duration)
    {
        _move = MoveMode.Hold;

        float lockTime = Mathf.Min(_aimLockTime, duration * 0.5f);
        float t = 0f;

        while (t < duration)
        {
            bool locked = t >= duration - lockTime;
            if (!locked) _dashDir = ToPlayer(); // tracks you until the lock, so you can still sidestep after it

            ShowLine(_dashDir, locked);
            t += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator DashOnce()
    {
        HideLine();
        SoundManager.Play(_dashSound);

        _dashHit = false;
        _move = MoveMode.Dash;
        yield return new WaitForSeconds(_dashDuration);

        _move = MoveMode.Hold;
        Shake(0.12f);
    }

    // ---------------- Ranged attacks ----------------

    private IEnumerator AimedBurst()
    {
        _move = MoveMode.Hold;
        Tint(_rangedColor);
        SoundManager.Play(_telegraphSound);

        yield return new WaitForSeconds(Tel(_shotWindup));

        // Moves while it shoots, keeping its distance
        _move = MoveMode.Strafe;
        for (int i = 0; i < Phase.burstShots; i++)
        {
            FireAimed();
            yield return new WaitForSeconds(Rec(_burstInterval));
        }

        yield return StartCoroutine(Recover(_rangedRecovery));
    }

    private IEnumerator FanAttack()
    {
        _move = MoveMode.Hold;
        Tint(_rangedColor);
        SoundManager.Play(_telegraphSound);

        yield return new WaitForSeconds(Tel(_fanWindup));

        // The second volley is shifted half a step, so it fills the gaps the first one left
        FireFan(Phase.fanBullets, 0f);
        yield return new WaitForSeconds(Rec(_fanVolleyGap));
        FireFan(Phase.fanBullets, 0.5f);

        yield return StartCoroutine(Recover(_rangedRecovery));
    }

    private IEnumerator RingWaves()
    {
        _move = MoveMode.Hold;
        Tint(_rangedColor);
        SoundManager.Play(_telegraphSound);

        yield return new WaitForSeconds(Tel(_ringWindup));

        float halfStep = 360f / Phase.ringBullets * 0.5f;
        for (int wave = 0; wave < _ringWaves; wave++)
        {
            // Every other wave is rotated half a step, so the safe gaps alternate
            FireRing(Phase.ringBullets, (wave % 2) * halfStep);
            if (wave < _ringWaves - 1)
                yield return new WaitForSeconds(Rec(_ringWaveGap));
        }

        yield return StartCoroutine(Recover(_rangedRecovery));
    }

    private IEnumerator Spiral()
    {
        _move = MoveMode.Hold;
        Tint(_rangedColor);
        SoundManager.Play(_telegraphSound);

        yield return new WaitForSeconds(Tel(_ringWindup));

        float angle = 0f;               // always starts the same way, so it can be learned
        float direction = _spiralDir;
        _spiralDir = -_spiralDir;       // alternates clockwise / counter-clockwise each time

        int arms = Phase.spiralArms;
        float elapsed = 0f;
        float timer = 0f;
        int emitted = 0;

        while (elapsed < _spiralDuration)
        {
            elapsed += Time.deltaTime;
            timer += Time.deltaTime;

            if (timer >= _spiralInterval)
            {
                timer -= _spiralInterval;

                for (int arm = 0; arm < arms; arm++)
                    Fire(angle + arm * (360f / arms), _bulletSpeed, transform.position);

                if (emitted++ % 3 == 0) SoundManager.Play(_shootSound);
                angle += _spiralStep * direction;
            }

            yield return null;
        }

        yield return StartCoroutine(Recover(_rangedRecovery + 0.4f));
    }

    private IEnumerator StrafeFire()
    {
        Tint(_rangedColor);
        _move = MoveMode.Strafe;

        float elapsed = 0f;
        float timer = Rec(_strafeFireInterval) * 0.5f;

        while (elapsed < _strafeDuration)
        {
            elapsed += Time.deltaTime;
            timer -= Time.deltaTime;

            if (timer <= 0f)
            {
                FireAimed();
                timer = Rec(_strafeFireInterval);
            }

            yield return null;
        }

        yield return StartCoroutine(Recover(_rangedRecovery));
    }

    // ---------------- Shared pieces ----------------

    // Walks toward the player until in range. Gives up after the timeout so it can't be kited forever
    private IEnumerator Approach(float range, float timeout)
    {
        _chaseFactor = 1f;
        _move = MoveMode.Chase;

        float t = 0f;
        while (PlayerDistance() > range && t < timeout)
        {
            t += Time.deltaTime;
            yield return null;
        }

        _move = MoveMode.Hold;
    }

    // The punish window: it just stands there
    private IEnumerator Recover(float seconds)
    {
        _move = MoveMode.Hold;
        ResetTint();
        HideLine();
        yield return new WaitForSeconds(Rec(seconds));
    }

    private IEnumerator Reposition(float seconds)
    {
        _chaseFactor = 0.6f;
        _move = MoveMode.Chase;
        yield return new WaitForSeconds(Rec(seconds));

        _chaseFactor = 1f;
        _move = MoveMode.Hold;
    }

    // Windups scale with the phase's tempo but never go below the minimum, so every attack stays reactable
    private float Tel(float seconds) => Mathf.Max(_minTelegraph, seconds * Phase.tempo);
    private float Rec(float seconds) => Mathf.Max(0.2f, seconds * Phase.tempo);

    private float PlayerDistance() => _player != null ? DistanceToPlayer : float.MaxValue;
    private Vector2 ToPlayer() => _player != null ? DirectionToPlayer : Vector2.right;

    private float AimAngle()
    {
        if (_player == null) return 0f;
        Vector2 d = (Vector2)_player.transform.position - Muzzle;
        return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
    }

    // ---------------- Bullets ----------------

    private void Fire(float angle, float speed, Vector2 origin)
    {
        if (_bullet == null) return;

        GameObject bullet = Instantiate(_bullet, origin, Quaternion.Euler(0f, 0f, angle));

        if (bullet.TryGetComponent<Damage>(out var damage))
            damage.Initialization(_bulletDamage);

        if (bullet.TryGetComponent<Move_Forward>(out var move))
            move.Initialization(speed);
    }

    private void FireAimed()
    {
        float spread = Random.Range(-_aimedSpread * 0.5f, _aimedSpread * 0.5f);
        Fire(AimAngle() + spread, _bulletSpeed, Muzzle);
        SoundManager.Play(_shootSound);
    }

    // shift01: 0 = bullets centred on you, 0.5 = shifted half a step (fills the gaps of an unshifted fan)
    private void FireFan(int count, float shift01)
    {
        float center = AimAngle();
        float step = count > 1 ? _fanArc / (count - 1) : 0f;
        float start = center - _fanArc * 0.5f + step * shift01;

        for (int i = 0; i < count; i++)
            Fire(start + step * i, _bulletSpeed, Muzzle);

        SoundManager.Play(_shootSound);
    }

    private void FireRing(int count, float angleOffset)
    {
        for (int i = 0; i < count; i++)
            Fire(angleOffset + 360f * i / count, _bulletSpeed, transform.position);

        SoundManager.Play(_shootSound);
    }

    // ---------------- Dash telegraph line ----------------

    private void ShowLine(Vector2 direction, bool locked)
    {
        if (_aimLine == null) return;

        Vector3 start = transform.position;
        Vector3 end = start + (Vector3)(direction * (_dashSpeed * _dashDuration));

        _aimLine.enabled = true;
        _aimLine.SetPosition(0, start);
        _aimLine.SetPosition(1, end);

        Color c = locked ? _lockedLineColor : _aimingLineColor;
        _aimLine.startColor = c;
        _aimLine.endColor = c;
    }

    private void HideLine()
    {
        if (_aimLine != null) _aimLine.enabled = false;
    }

    private void Shake(float amount)
    {
        if (CameraFollow.Instance != null)
            CameraFollow.Instance.Shake(amount);
    }

    // Select the boss in the Scene view: yellow = swing range, red = swing reach, orange = slam, cyan = dash hit
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, _swingRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(_swingReach, _swingRange + _hitReachMargin));
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, _slamReach);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, _dashHitRadius);
    }
}