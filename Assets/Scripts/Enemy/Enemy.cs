using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public abstract class Enemy : MonoBehaviour
{
    [Header("Stats")]
    [SerializeField] protected float _speed = 3f;
    [SerializeField] protected float _damage = 1f;

    [Header("Contact Attack")]
    [SerializeField] protected bool _damageOnContact = true;
    [SerializeField] protected float _timeBetweenAttacks = 1f;

    [Header("Sounds")]
    [Tooltip("Only used if Damage On Contact is on")]
    [SerializeField] protected SoundEffect _contactAttackSound = new SoundEffect();

    protected GameObject _player;
    protected Rigidbody2D _rb;
    protected SpriteRenderer _sprite;

    private Color _baseColor = Color.white;
    private float _attackTimer;

    public virtual void Initialization(GameObject player) => _player = player;

    protected virtual void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _sprite = GetComponentInChildren<SpriteRenderer>();
        if (_sprite != null) _baseColor = _sprite.color;
        _attackTimer = _timeBetweenAttacks;
    }
    
    protected virtual void Update() => _attackTimer += Time.deltaTime;

    private void FixedUpdate()
    {
        if (_player == null)
        {
            _rb.linearVelocity = Vector2.zero;
            return;
        }

        Behave();
    }

    protected abstract void Behave();

    protected virtual void OnContactAttack() { }

    protected Vector2 DirectionToPlayer =>
        ((Vector2)_player.transform.position - (Vector2)transform.position).normalized;

    protected float DistanceToPlayer =>
        Vector2.Distance(_player.transform.position, transform.position);

    protected void DamagePlayer(float amount)
    {
        if (_player != null && _player.transform.root.TryGetComponent<Health>(out Health health))
            health.Damage(amount);
    }

    protected void Tint(Color color)
    {
        if (_sprite != null) _sprite.color = color;
    }

    protected void ResetTint()
    {
        if (_sprite != null) _sprite.color = _baseColor;
    }

    protected void Stop() => _rb.linearVelocity = Vector2.zero;

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!_damageOnContact || _attackTimer < _timeBetweenAttacks) return;
        if (!other.CompareTag("Player")) return;

        if (other.transform.root.TryGetComponent<Health>(out Health health))
        {
            health.Damage(_damage);
            _attackTimer = 0f;
            SoundManager.Play(_contactAttackSound);
            OnContactAttack();
        }
    }
}