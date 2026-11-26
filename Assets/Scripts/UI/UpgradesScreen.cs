using UnityEngine;
using UnityEngine.InputSystem;

public class UpgradesScreen : MonoBehaviour
{
    [SerializeField] private GameObject _upgradeScreen;
    [SerializeField] private WaveManager _waveManager;

    [SerializeField] private int _healthIncrease = 2;
    [SerializeField] private float _regenIncrease = 0.1f;
    [SerializeField] private float _distanceIncrease = 6; // Works by increasing dash speed
    [SerializeField] private float _cooldownDecrease = 0.1f;
    [SerializeField] private float _damageIncrease = 2;
    [SerializeField] private float _fireRateIncrease = 2;

    // Cached once instead of looked up on every click
    private PlayerMovement _movement;
    private Health _health;
    private LoadoutManager _loadout;

    public static bool IsActive { get; private set; }

    private void Start()
    {
        _movement = FindAnyObjectByType<PlayerMovement>();
        if (_movement == null)
        {
            Debug.LogError("UpgradesScreen: no PlayerMovement found in the scene.", this);
        }
        else
        {
            _health = _movement.GetComponent<Health>();
            _loadout = _movement.GetComponent<LoadoutManager>();
        }

        if(_waveManager == null)
            _waveManager = FindAnyObjectByType<WaveManager>();
        
        if(_waveManager != null)
            _waveManager.OnWaveCleared += HandleWaveCleared;

        EnableMenu(false);
    }
    private void HandleWaveCleared(int waveNumber)
    {
        if(IsActive) return;
        EnableMenu(true);
    }

    public void EnableMenu(bool isActive)
    {
        if (IsActive && !isActive) PauseMenu.NotifyMenuClosed();
        IsActive = isActive;
        if (_upgradeScreen != null) _upgradeScreen.SetActive(isActive);
        PauseMenu.UpdateTimeScale();
    }

    public void HealthIncrease()
    {
        if (_health != null) _health.MaxHealthIncrease(_healthIncrease);
        EnableMenu(false);
    }

    public void RegenIncrease()
    {
        if (_health != null) _health.RegenIncrease(_regenIncrease);
        EnableMenu(false);
    }

    public void DashDistanceIncrease()
    {
        if (_movement != null) _movement.DashSpeedIncrease(_distanceIncrease);
        EnableMenu(false);
    }

    public void DashCooldownDecrease()
    {
        if (_movement != null) _movement.DashCooldownDecrease(_cooldownDecrease);
        EnableMenu(false);
    }

    public void DamageIncrease()
    {
        Projectile_Weapon weapon = GetCurrentWeapon();
        if (weapon != null) weapon.IncreaseDamage(_damageIncrease);
        EnableMenu(false);
    }

    public void FirerateIncrease()
    {
        Projectile_Weapon weapon = GetCurrentWeapon();
        if (weapon != null) weapon.IncreaseFireRate(_fireRateIncrease);
        EnableMenu(false);
    }

    private Projectile_Weapon GetCurrentWeapon()
    {
        if (_loadout == null || _loadout.CurrentGun == null) return null;
        return _loadout.CurrentGun.GetComponent<Projectile_Weapon>();
    }

    private void OnDestroy()
    {
        if(_waveManager != null)
            _waveManager.OnWaveCleared -= HandleWaveCleared;
        IsActive = false;
    }
}