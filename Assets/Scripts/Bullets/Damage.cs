using System.Collections.Generic;
using UnityEngine;

public class Damage : MonoBehaviour
{
    [SerializeField] private LayerMask _toDamage;
    [SerializeField] private float _lifetime = 5f;

    [Tooltip("ON: the bullet also stops when it touches things that aren't targets (walls etc). " +
             "OFF: it flies through them and only stops on a target or when its lifetime runs out. " +
             "Turn this OFF on enemy bullets.")]
    [SerializeField] private bool _destroyOnNonTargets = true;

    [Header("Knockback")]
    [Tooltip("Push on a target that survives the hit = damage x bullet speed x this. 0 = no knockback. " +
             "Only targets with a KnockbackReceiver component get pushed.")]
    [SerializeField] private float _knockbackScale = 0.3f;

    // SFX
    [Header("Sounds")]
    [Tooltip("Plays when the bullet hits something it doesn't damage (walls etc). Hits on targets use the target's Health hit sound instead.")]
    [SerializeField] private SoundEffect _impactSound = new SoundEffect();

    private float _damage;
    private float _speed;      // bullet speed, used for knockback
    private int _pierceLeft;   // how many more targets it can pass through
    private bool _finished;

    // Targets this bullet has already hurt, so one enemy (or its several colliders) is only hit once
    private readonly HashSet<Health> _alreadyHit = new HashSet<Health>();

    /// <param name="pierceCount">How many targets the bullet passes through before it's destroyed. 0 = normal bullet.</param>
    /// <param name="bulletSpeed">The bullet's speed. Together with damage it decides the knockback. Leave 0 for none.</param>
    public void Initialization(float damage, int pierceCount = 0, float bulletSpeed = 0f)
    {
        _damage = damage;
        _pierceLeft = Mathf.Max(0, pierceCount);
        _speed = bulletSpeed;
    }

    private void Start()
    {
        Destroy(gameObject, _lifetime); // stray bullets don't live forever offscreen
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_finished) return; // already used up, ignore overlaps on the same frame

        // A LayerMask is a bitmask, so test the layer's bit instead of comparing numbers
        bool isTarget = (_toDamage.value & (1 << other.gameObject.layer)) != 0;

        // Not a target and we're set to ignore those: keep flying
        if (!isTarget && !_destroyOnNonTargets) return;

        bool damagedSomething = false; // SFX

        if (isTarget)
        {
            // InParent, because the collider is often on a child while Health sits on the root
            Health health = other.GetComponentInParent<Health>();
            if (health != null)
            {
                // Same enemy again (another collider on it, or still overlapping it): don't double hit
                if (_alreadyHit.Contains(health)) return;
                _alreadyHit.Add(health);

                health.Damage(_damage);
                damagedSomething = true; // SFX

                // Only shove it if it survived. A dying enemy doesn't need to fly anywhere
                if (!health.IsDead)
                    ApplyKnockback(health);

                // Still has pierce left: spend one and keep flying
                if (_pierceLeft > 0)
                {
                    _pierceLeft--;
                    return;
                }
            }
        }

        _finished = true;

        if (!damagedSomething)
            SoundManager.Play(_impactSound); // SFX

        Destroy(gameObject);
    }

    private void ApplyKnockback(Health health)
    {
        if (_knockbackScale <= 0f || _speed <= 0f) return;
        if (!health.TryGetComponent(out KnockbackReceiver receiver)) return;

        // Momentum = "mass" x speed, with damage standing in for mass.
        // A sniper round (high damage, high speed) hits far harder than a pistol bullet.
        float momentum = _damage * _speed;

        // Bullets travel along their right axis, so that's the way the target gets pushed
        Vector2 direction = transform.right;

        receiver.Push(direction * (momentum * _knockbackScale));
    }
}