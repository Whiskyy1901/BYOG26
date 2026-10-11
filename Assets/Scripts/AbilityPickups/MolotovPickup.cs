using UnityEngine;

public class MolotovPickup : Pickup
{
    [Header("Molotov settings")]
    [Tooltip("The fire zone to spawn. Needs the FireArea component.")]
    [SerializeField] private FireArea _firePrefab;
 
    protected override bool TryApply(GameObject player)
    {
        if (_firePrefab == null)
        {
            Debug.LogWarning($"{name}: no Fire Prefab assigned on MolotovPickup.", this);
            return false;
        }
 
        Instantiate(_firePrefab, transform.position, Quaternion.identity);
        return true;
    }

}
