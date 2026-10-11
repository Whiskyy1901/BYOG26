using UnityEngine;

public class HealPickup : Pickup
{
    [Header("Heal settings")]
    [SerializeField] private float _healAmount = 2f; 
    [SerializeField] private bool _leaveIfFull = true;

    protected override bool TryApply(GameObject player)
    {
        Health health = player.GetComponentInParent<Health>();
        if (health == null || health.IsDead) return false;
        if (_leaveIfFull && health.CurrentHealth >= health.MaxHealth) return false;

        health.Heal(_healAmount);
        return true;
    }
}