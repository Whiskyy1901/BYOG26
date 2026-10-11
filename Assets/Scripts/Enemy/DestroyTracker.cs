using UnityEngine;

public class DestroyTracker : MonoBehaviour
{
    [HideInInspector] public WaveManager manager;

    [HideInInspector] public DropTable dropTable;

    private bool _quitting;

    private void OnApplicationQuit()
    {
        _quitting = true;
    }

    private void OnDestroy()
    {
        if (manager != null)
            manager.NotifyDestroyed(gameObject);

        TryDrop();
    }

    private void TryDrop()
    {
        // Don't spawn while the game is closing or the scene is unloading
        if (_quitting || !gameObject.scene.isLoaded) return;
        if (dropTable == null) return;

        DropTable.Entry entry = dropTable.Roll();
        if (entry == null) return;

        switch (entry.kind)
        {
            case DropTable.DropKind.Weapon:
                DropWeapon();
                break;

            case DropTable.DropKind.PowerUps:
                if (entry.PowerUps != null)
                    Instantiate(entry.PowerUps, transform.position, Quaternion.identity);
                break;

            // DropKind.Nothing: no drop
        }
    }

    private void DropWeapon()
    {
        LoadoutManager loadout = FindAnyObjectByType<LoadoutManager>();
        if (loadout == null) return;

        // Pick a gun the player doesn't hold, then drop that gun's own pickup prefab
        int gunIndex = loadout.GetRandomUnownedGunIndex();
        if (gunIndex < 0) return; // player owns every gun, so this roll drops nothing

        GameObject prefab = loadout.GetPickupPrefab(gunIndex);
        if (prefab == null) return;

        GameObject drop = Instantiate(prefab, transform.position, Quaternion.identity);

        if (drop.TryGetComponent(out PickupItem pickup))
            pickup.SetGunIndex(gunIndex);
    }
}