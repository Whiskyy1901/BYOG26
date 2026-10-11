using UnityEngine;

/// <summary>
/// Add this to any enemy (next to its Rigidbody2D) to let bullets push it back.
/// Enemies reset their own velocity every physics tick, so a plain impulse would vanish instantly.
/// This runs AFTER the enemy's movement each tick and adds the push on top, then fades it out.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[DefaultExecutionOrder(100)] // later than the enemy scripts (default 0), so the enemy can't overwrite the push
public class KnockbackReceiver : MonoBehaviour
{
    [Tooltip("Heavier = pushed less. Give tanky enemies a higher number.")]
    [SerializeField] private float _weight = 1f;
    [Tooltip("Caps the push speed so a shotgun blast or sniper hit can't launch an enemy across the map.")]
    [SerializeField] private float _maxKnockbackSpeed = 14f;
    [Tooltip("How quickly the push fades, in units/sec per second. Higher = a short, sharp shove. Lower = a long slide.")]
    [SerializeField] private float _recovery = 40f;

    private Rigidbody2D _rb;
    private Vector2 _knockbackVelocity;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    /// <summary>Adds a push. Several hits in a row stack, up to the max speed.</summary>
    public void Push(Vector2 impulse)
    {
        Vector2 added = impulse / Mathf.Max(0.01f, _weight);
        _knockbackVelocity = Vector2.ClampMagnitude(_knockbackVelocity + added, _maxKnockbackSpeed);
    }

    private void FixedUpdate()
    {
        if (_knockbackVelocity == Vector2.zero) return;

        _rb.linearVelocity += _knockbackVelocity;
        _knockbackVelocity = Vector2.MoveTowards(_knockbackVelocity, Vector2.zero, _recovery * Time.fixedDeltaTime);
    }
}