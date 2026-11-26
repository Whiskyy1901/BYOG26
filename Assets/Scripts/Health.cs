using System;
using System.Collections;
using UnityEngine;

public class Health : MonoBehaviour
{
    [SerializeField] private float _maxHealth = 5;
    private float _currentHealth;
    private bool _isDead;
    private bool _isPlayer;

    [Header("For Player")]
    [SerializeField] Health_Bar _healthBar;
    [SerializeField] private float _shakeAmount = 0.25f;
    [SerializeField] private float _vignetteStrength = 0.4f;
    [SerializeField] private Color _playerFlashColor = new Color(1f, 0.92f, 0.2f, 1f);

    [Header("Passive Regen (Player only)")]
    [SerializeField] private bool _passiveRegen = true;
    [SerializeField] private float _regenDelay = 3f;
    [SerializeField] private float _regenPerSecond = 0.5f;

    [Header("Hit Flash")]
    [SerializeField] private SpriteRenderer[] _renderers;
    [SerializeField] private Color _flashColor = new Color(1f, 0.25f, 0.25f, 1f);
    [SerializeField] private float _flashDuration = 0.1f;

    // SFX
    [Header("Sounds")]
    [SerializeField] private SoundEffect _hitSound = new SoundEffect();
    [SerializeField] private SoundEffect _deathSound = new SoundEffect();
    [SerializeField] private SoundEffect _healSound = new SoundEffect();

    [Header("Regen Sounds (Player only)")]
    [SerializeField] private SoundEffect _regenStartSound = new SoundEffect();
    [SerializeField] private float _regenTickAmount = 1f;
    [SerializeField] private SoundEffect _regenTickSound = new SoundEffect();
    [SerializeField] private SoundEffect _regenFullSound = new SoundEffect();

    private Color[] _originalColors;
    private Coroutine _flashRoutine;

    private float _timeSinceDamage;
    private bool _isRegenerating;
    private float _regenTickProgress;

    public float CurrentHealth => _currentHealth;
    public float MaxHealth => _maxHealth;
    public bool IsDead => _isDead;
    public bool IsRegenerating => _isRegenerating;

    public event Action<float> OnDamaged;
    public event Action<Health> OnDeath;

    private void Awake()
    {
        _currentHealth = _maxHealth;
        _isPlayer = gameObject.CompareTag("Player");

        if (_isPlayer)
        {
            _healthBar.SetMaxHealth(_maxHealth);
        }

        if (_renderers == null || _renderers.Length == 0)
            _renderers = GetComponentsInChildren<SpriteRenderer>();

        _originalColors = new Color[_renderers.Length];
        for (int i = 0; i < _renderers.Length; i++)
            _originalColors[i] = _renderers[i].color;
    }

    private void Update()
    {
        if (_isPlayer)
        {
            HandleRegen();
            _healthBar.SetHealth(_currentHealth);
        }
    }

    private void HandleRegen()
    {
        if (!_passiveRegen || _isDead) return;

        _timeSinceDamage += Time.deltaTime;

        if (_currentHealth >= _maxHealth)
        {
            _isRegenerating = false;
            return;
        }

        if (_timeSinceDamage < _regenDelay) return;

        if (!_isRegenerating)
        {
            _isRegenerating = true;
            _regenTickProgress = 0f;
            SoundManager.Play(_regenStartSound);
        }

        float amount = Mathf.Min(_regenPerSecond * Time.deltaTime, _maxHealth - _currentHealth);
        _currentHealth += amount;

        if (_currentHealth >= _maxHealth)
        {
            _currentHealth = _maxHealth;
            _isRegenerating = false;
            SoundManager.Play(_regenFullSound);
            return;
        }

        if (_regenTickAmount > 0f)
        {
            _regenTickProgress += amount;
            if (_regenTickProgress >= _regenTickAmount)
            {
                _regenTickProgress -= _regenTickAmount;
                SoundManager.Play(_regenTickSound);
            }
        }
    }

    public void Damage(float damage)
    {
        if (_isDead) return;

        _currentHealth = Mathf.Max(0f, _currentHealth - damage);
        OnDamaged?.Invoke(damage);

        _timeSinceDamage = 0f;
        _isRegenerating = false;

        PlayHitFeedback();

        if (_currentHealth > 0f)
            SoundManager.Play(_hitSound);

        if (_currentHealth <= 0f)
            DeathSequence();
    }

    public void Heal(float heal)
    {
        if (_isDead) return;
        _currentHealth = Mathf.Min(_maxHealth, _currentHealth + heal);
        SoundManager.Play(_healSound); // SFX
    }

    private void PlayHitFeedback()
    {
        if (_flashRoutine != null) StopCoroutine(_flashRoutine);
        _flashRoutine = StartCoroutine(Flash());

        if (!_isPlayer) return;

        CameraFollow.Shake(_shakeAmount);

        if (DamageVignette.Instance != null)
            DamageVignette.Instance.Pulse(_vignetteStrength);
    }

    private IEnumerator Flash()
    {
        Color flashColor = _isPlayer ? _playerFlashColor : _flashColor;

        for (int i = 0; i < _renderers.Length; i++)
            if (_renderers[i] != null) _renderers[i].color = flashColor;

        yield return new WaitForSeconds(_flashDuration);

        for (int i = 0; i < _renderers.Length; i++)
            if (_renderers[i] != null) _renderers[i].color = _originalColors[i];

        _flashRoutine = null;
    }

    private void DeathSequence()
    {
        _isDead = true;
        OnDeath?.Invoke(this);
        SoundManager.Play(_deathSound);
        if (this.gameObject.CompareTag("Player"))
        {
            FindAnyObjectByType<GameOverScreen>().Show();
        }
        Destroy(gameObject);
    }

    public void MaxHealthIncrease(int increaseAmount)
    {
        _maxHealth += increaseAmount;
    }   
    public void RegenIncrease(float increaseAmount)
    {
        _regenPerSecond += increaseAmount;
    }
}