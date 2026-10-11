using UnityEngine;

public abstract class Pickup : MonoBehaviour
{
    [Header("Pickup lifetime")]
    [SerializeField] private float _lifetime = 10f; //Set to 0 for infinite lifetime

    [Header("Sounds")]
    [SerializeField] private SoundEffect _pickupSound = new SoundEffect();

    private bool _collected;

    protected virtual void Start() 
    {
        if (_lifetime > 0f)
            Destroy(gameObject, _lifetime);
    }

    private void OnTriggerEnter2D(Collider2D other) => TryCollect(other);

    // Stay lets a refused pickup (e.g. heal at full HP) be grabbed later without stepping off and back on
    private void OnTriggerStay2D(Collider2D other) => TryCollect(other);

    private void TryCollect(Collider2D other)
    {
        if (_collected) return;
        if (!other.gameObject.CompareTag("Player")) return;
        if (!TryApply(other.gameObject)) return;

        _collected = true;
        SoundManager.Play(_pickupSound);
        Destroy(gameObject);
    }
    
    protected abstract bool TryApply(GameObject player);
}