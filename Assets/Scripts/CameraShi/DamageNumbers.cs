using TMPro;
using UnityEngine;

/// <summary>
/// Drop this on anything that has a Health component (enemy prefabs, the player)
/// and it pops up a floating number whenever that object takes damage.
/// Needs Health.OnDamaged and Health.OnDeath events.
/// </summary>
public class DamageNumbers : MonoBehaviour
{
    [Header("Look")]
    [SerializeField] private Color _color = Color.white;
    [Tooltip("World-space text, so 3 to 6 is typical.")]
    [SerializeField] private float _fontSize = 4f;
    [Tooltip("Where the number appears, relative to this object.")]
    [SerializeField] private Vector2 _offset = new Vector2(0f, 0.6f);
    [Tooltip("Draws above sprites. Raise it if numbers hide behind things.")]
    [SerializeField] private int _sortingOrder = 100;

    [Header("Motion")]
    [Tooltip("How long a number lives, in seconds.")]
    [SerializeField] private float _lifetime = 0.8f;
    [SerializeField] private float _riseSpeed = 2.5f;
    [Tooltip("Random sideways push, so stacked numbers don't sit on top of each other.")]
    [SerializeField] private float _sidewaysSpread = 0.8f;

    [Header("Big Hits")]
    [Tooltip("Hits at or above this damage get a bigger, different coloured number. 0 = off.")]
    [SerializeField] private float _bigHitThreshold = 5f;
    [SerializeField] private Color _bigHitColor = new Color(1f, 0.8f, 0.1f);
    [SerializeField] private float _bigHitScale = 1.5f;

    [Header("Filtering")]
    [Tooltip("Hits below this aren't shown.")]
    [SerializeField] private float _minDamageToShow = 0.01f;
    [Tooltip("Hits landing within this many seconds are added into ONE number. " +
             "Stops a shotgun spawning 8 numbers at once. 0 = every hit gets its own number.")]
    [SerializeField] private float _combineWindow = 0.08f;

    private Health _health;
    private float _pending;
    private float _flushTime;

    private void Awake()
    {
        _health = GetComponent<Health>();
        if (_health == null) _health = GetComponentInParent<Health>();

        if (_health == null)
            Debug.LogWarning($"{name}: DamageNumbers needs a Health component on this object or a parent.", this);
    }

    private void OnEnable()
    {
        if (_health == null) return;
        _health.OnDamaged += HandleDamaged;
        _health.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        if (_health == null) return;
        _health.OnDamaged -= HandleDamaged;
        _health.OnDeath -= HandleDeath;
    }

    private void Update()
    {
        if (_pending > 0f && Time.time >= _flushTime)
            Flush();
    }

    private void HandleDamaged(float amount)
    {
        if (amount < _minDamageToShow) return;

        if (_combineWindow <= 0f)
        {
            Show(amount);
            return;
        }

        if (_pending <= 0f) _flushTime = Time.time + _combineWindow;
        _pending += amount;
    }

    // The object is about to be destroyed, so show whatever is waiting right now.
    // (The number itself lives on its own object, so it survives this one being destroyed.)
    private void HandleDeath(Health health)
    {
        Flush();
    }

    private void Flush()
    {
        if (_pending <= 0f) return;
        Show(_pending);
        _pending = 0f;
    }

    private void Show(float amount)
    {
        bool big = _bigHitThreshold > 0f && amount >= _bigHitThreshold;

        Vector3 position = transform.position + (Vector3)_offset;
        Vector2 velocity = new Vector2(Random.Range(-_sidewaysSpread, _sidewaysSpread), _riseSpeed);

        FloatingDamageText.Spawn(
            position,
            amount.ToString("0.#"),
            big ? _bigHitColor : _color,
            _fontSize,
            big ? _bigHitScale : 1f,
            velocity,
            _lifetime,
            _sortingOrder);
    }
}

/// <summary>
/// The number itself. It lives on its own GameObject so it keeps playing after the thing that took damage is destroyed.
/// Created by DamageNumbers, so there's nothing to add by hand.
/// </summary>
[AddComponentMenu("")]
public class FloatingDamageText : MonoBehaviour
{
    private TextMeshPro _text;
    private Color _color;
    private Vector2 _velocity;
    private float _lifetime;
    private float _scale;
    private float _age;

    public static void Spawn(Vector3 position, string text, Color color, float fontSize,
                             float scale, Vector2 velocity, float lifetime, int sortingOrder)
    {
        GameObject obj = new GameObject("DamageNumber");
        obj.transform.position = position;

        TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.sortingOrder = sortingOrder;

        FloatingDamageText popup = obj.AddComponent<FloatingDamageText>();
        popup._text = tmp;
        popup._color = color;
        popup._velocity = velocity;
        popup._lifetime = Mathf.Max(0.05f, lifetime);
        popup._scale = scale;
    }

    private void Update()
    {
        _age += Time.deltaTime;
        float t = _age / _lifetime;

        // Drift upward and slow down as it goes
        transform.position += (Vector3)(_velocity * Time.deltaTime);
        _velocity = Vector2.Lerp(_velocity, Vector2.zero, 4f * Time.deltaTime);

        // Pop: small -> overshoot -> settle, over the first 30% of its life
        float pop;
        if (t < 0.15f) pop = Mathf.Lerp(0.5f, 1.25f, t / 0.15f);
        else pop = Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((t - 0.15f) / 0.15f));
        transform.localScale = Vector3.one * (_scale * pop);

        // Fully visible for 60% of its life, then fade out
        float alpha = t < 0.6f ? 1f : 1f - Mathf.Clamp01((t - 0.6f) / 0.4f);
        _text.color = new Color(_color.r, _color.g, _color.b, alpha);

        if (_age >= _lifetime)
            Destroy(gameObject);
    }
}