using UnityEngine;

public class PickupItem : Pickup
{
    [Header("Weapon settings")]
    [Tooltip("Index into LoadoutManager's gun list. -1 picks a random gun when the pickup spawns.")]
    [SerializeField] private int _gunIndex = -1;
    [SerializeField] private float _weaponDuration = 15f;

    private LoadoutManager _loadoutManager;

    public void SetGunIndex(int gunIndex)
    {
        _gunIndex = gunIndex;
    }

    protected override void Start()
    {
        _loadoutManager = FindAnyObjectByType<LoadoutManager>();

        if (_gunIndex < 0 && _loadoutManager != null)
        {
            _gunIndex = _loadoutManager.GetRandomUnownedGunIndex();

            // Player already holds every gun, so there is nothing new to drop
            if (_gunIndex < 0)
            {
                Destroy(gameObject);
                return;
            }
        }

        base.Start(); // starts the lifetime timer
    }

    protected override bool TryApply(GameObject player)
    {
        if (_loadoutManager == null) return false;

        _loadoutManager.AddGun(_gunIndex, _weaponDuration);
        return true;
    }
}