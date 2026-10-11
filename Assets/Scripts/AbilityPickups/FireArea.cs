using System.Collections.Generic;
using UnityEngine;

public class FireArea : MonoBehaviour
{
    [Header("Area")]
    [SerializeField] private float _radius = 2f;
    [SerializeField] private float _duration = 4f;

    [Header("Damage")]
    [SerializeField] private float _damagePerTick = 1f;
    [SerializeField] private float _tickInterval = 0.5f;
    [SerializeField] private LayerMask _hitLayers = ~0;
    [SerializeField] private bool _hurtsPlayer = false;

    [Header("Burn out")]
    [SerializeField] private float _fadeOutTime = 0.4f;

    // SFX
    [Header("Sounds")]
    [SerializeField] private SoundEffect _igniteSound = new SoundEffect();

    private float _age;
    private float _tickTimer;
    private Vector3 _startScale;
    private readonly HashSet<Health> _hitThisTick = new HashSet<Health>();

    private void Start()
    {
        _startScale = transform.localScale;
        _tickTimer = _tickInterval; // first tick happens immediately
        SoundManager.Play(_igniteSound); // SFX
    }

    private void Update()
    {
        _age += Time.deltaTime;

        float fadeStart = Mathf.Max(0f, _duration - _fadeOutTime);

        if (_age < fadeStart)
        {
            _tickTimer += Time.deltaTime;
            if (_tickTimer >= _tickInterval)
            {
                _tickTimer -= _tickInterval;
                DealDamage();
            }
        }
        else if (_fadeOutTime > 0f)
        {
            // Shrink away over the last few moments
            float t = Mathf.Clamp01((_age - fadeStart) / _fadeOutTime);
            transform.localScale = Vector3.Lerp(_startScale, Vector3.zero, t);
        }

        if (_age >= _duration)
            Destroy(gameObject);
    }

    private void DealDamage()
    {
        _hitThisTick.Clear();
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, _radius, _hitLayers);

        foreach (Collider2D hit in hits)
        {
            Health health = hit.GetComponentInParent<Health>();
            if (health == null || health.IsDead) continue;
            if (!_hurtsPlayer && health.CompareTag("Player")) continue;
            if (!_hitThisTick.Add(health)) continue; // enemies with several colliders only take one hit

            health.Damage(_damagePerTick);
        }
    }

    // Shows the fire radius in the Scene view when selected
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, _radius);
    }
}