using Unity.Netcode;
using UnityEngine;

public struct ShotResult
{
    public Vector3 endPoint;
    public bool hit;
    public bool headshot;
    public bool killed;
}

/// <summary>
/// Plain (non-networked) weapon object. Every peer builds the same weapons locally,
/// but only the server's copy of currentAmmo / cooldown is authoritative.
/// WeaponManager owns all networking.
/// </summary>
public abstract class BaseWeapon : MonoBehaviour
{
    // Allows a shot that arrives slightly early because of network jitter.
    private const float FireTimeSlack = 0.05f;

    public WeaponData weaponData { get; private set; }
    public Transform firePoint;

    // Server-authoritative runtime state
    [HideInInspector] public int currentAmmo;
    private float nextFireTime;

    public void Initialize(WeaponData data)
    {
        weaponData = data;
        currentAmmo = data.maxAmmo;
        if (firePoint == null)
            firePoint = transform;
    }

    /// <summary>Server only. Validates cooldown/ammo and consumes one shot.</summary>
    public bool TryConsumeShot(float time)
    {
        if (weaponData == null || currentAmmo <= 0 || weaponData.fireRate <= 0f)
            return false;
        if (time < nextFireTime - FireTimeSlack)
            return false;

        nextFireTime = time + 1f / weaponData.fireRate;
        currentAmmo--;
        return true;
    }

    /// <summary>Server only. Performs the shot and applies damage.</summary>
    public abstract ShotResult ServerFire(Vector3 origin, Vector3 direction, NetworkObject shooter);

    // ---------- Cosmetics (any peer) ----------
    public virtual void PlayMuzzleEffects()
    {
        if (weaponData == null || weaponData.muzzleFlashPrefab == null)
            return;

        var fx = Instantiate(weaponData.muzzleFlashPrefab, firePoint.position, firePoint.rotation);
        Destroy(fx, 2f);
    }

    public virtual void PlayShotVisual(Vector3 origin, Vector3 endPoint, bool hit)
    {
        Debug.DrawLine(origin, endPoint, hit ? Color.red : Color.green, 1f);

        if (hit && weaponData != null && weaponData.impactPrefab != null)
        {
            var fx = Instantiate(weaponData.impactPrefab, endPoint, Quaternion.identity);
            Destroy(fx, 2f);
        }
    }
}
