using UnityEngine;

/// <summary>
/// Put on a collider under a damageable object (e.g. a player's head/body colliders)
/// so weapons can apply location-based damage multipliers.
/// </summary>
public class Hitbox : MonoBehaviour
{
    public enum HitboxType { Head, Body }
    public HitboxType hitboxType;
}
