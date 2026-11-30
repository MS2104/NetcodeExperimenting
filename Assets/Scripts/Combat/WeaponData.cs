using UnityEngine;

[CreateAssetMenu(fileName = "New Weapon", menuName = "Weapons/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [Header("Weapon Stats")]
    public string weaponName;
    public float damage = 20f;
    [Tooltip("Shots per second")]
    public float fireRate = 8f;
    public int maxAmmo = 30;
    public float reloadTime = 1.5f;
    [Tooltip("Damage multiplier when the hit collider has a Head Hitbox")]
    public float headshotMultiplier = 2f;

    [Header("Weapon Components")]
    [Tooltip("Optional visual model. If empty, an invisible weapon object is created.")]
    public GameObject weaponPrefab;
    public GameObject projectilePrefab;

    [Header("Raycast Settings")]
    public float range = 100f;
    public LayerMask hitLayers = Physics.DefaultRaycastLayers;

    [Header("Effects (optional, cosmetic only)")]
    public GameObject muzzleFlashPrefab;
    public GameObject impactPrefab;

    [Header("Weapon Type")]
    public WeaponType weaponType;

    public enum WeaponType
    {
        Raycast,
        Projectile,
        Melee
    }
}
