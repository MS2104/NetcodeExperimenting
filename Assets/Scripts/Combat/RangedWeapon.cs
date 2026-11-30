using Unity.Netcode;
using UnityEngine;

/// <summary>Hitscan weapon. ServerFire only ever runs on the server.</summary>
public class RangedWeapon : BaseWeapon
{
    private static readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    public override ShotResult ServerFire(Vector3 origin, Vector3 direction, NetworkObject shooter)
    {
        var result = new ShotResult { endPoint = origin + direction * weaponData.range };

        int count = Physics.RaycastNonAlloc(origin, direction, hitBuffer, weaponData.range,
            weaponData.hitLayers, QueryTriggerInteraction.Ignore);

        // Closest hit that isn't the shooter
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var owner = hitBuffer[i].collider.GetComponentInParent<NetworkObject>();
            if (owner != null && owner == shooter)
                continue;

            if (hitBuffer[i].distance < bestDistance)
            {
                bestDistance = hitBuffer[i].distance;
                best = i;
            }
        }

        if (best < 0)
            return result;

        RaycastHit hit = hitBuffer[best];
        result.hit = true;
        result.endPoint = hit.point;

        var hitbox = hit.collider.GetComponent<Hitbox>();
        result.headshot = hitbox != null && hitbox.hitboxType == Hitbox.HitboxType.Head;
        float finalDamage = weaponData.damage * (result.headshot ? weaponData.headshotMultiplier : 1f);

        var damageable = hit.collider.GetComponentInParent<IDamageable>();
        if (damageable == null)
            return result;

        var targetData = hit.collider.GetComponentInParent<PlayerData>();
        bool wasAlive = targetData != null && targetData.IsAlive.Value;

        damageable.TakeDamage(finalDamage);

        result.killed = wasAlive && !targetData.IsAlive.Value;
        return result;
    }
}
