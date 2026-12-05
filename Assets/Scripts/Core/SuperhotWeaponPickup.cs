using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A gun lying on the floor (dropped by a defeated enemy). The player picks it up with E
/// while unarmed, which refills the pistol.
/// </summary>
[DisallowMultipleComponent]
public sealed class SuperhotWeaponPickup : MonoBehaviour
{
    private static readonly List<SuperhotWeaponPickup> Active = new List<SuperhotWeaponPickup>();
    private const int IgnoreRaycastLayer = 2; // bullets and melee checks pass through dropped guns

    /// <summary>Detach <paramref name="weapon"/> from its owner and let it fall as a pick-up.</summary>
    public static SuperhotWeaponPickup Drop(Transform weapon, Vector3 velocity)
    {
        weapon.SetParent(null, true);
        foreach (Renderer renderer in weapon.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
        Transform flash = SuperhotThrownWeapon.FindChild(weapon, "Muzzle Flash");
        if (flash != null) flash.gameObject.SetActive(false);
        foreach (Collider old in weapon.GetComponentsInChildren<Collider>(true)) Destroy(old);
        foreach (Transform part in weapon.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycastLayer;

        BoxCollider box = weapon.gameObject.AddComponent<BoxCollider>();
        Bounds bounds = SuperhotThrownWeapon.LocalMeshBounds(weapon);
        box.center = bounds.center;
        box.size = bounds.size;

        Rigidbody body = weapon.gameObject.AddComponent<Rigidbody>();
        body.mass = 1f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.linearVelocity = velocity + Vector3.up * 1.5f;
        body.angularVelocity = Random.insideUnitSphere * 4f;

        return weapon.gameObject.AddComponent<SuperhotWeaponPickup>();
    }

    public static SuperhotWeaponPickup FindNearest(Vector3 position, float range)
    {
        SuperhotWeaponPickup nearest = null;
        float best = range * range;
        foreach (SuperhotWeaponPickup pickup in Active)
        {
            if (pickup == null) continue;
            float distance = (pickup.transform.position - position).sqrMagnitude;
            if (distance > best) continue;
            best = distance;
            nearest = pickup;
        }
        return nearest;
    }

    /// <summary>
    /// The pick-up closest to the centre of the view, within <paramref name="range"/> of the camera
    /// and not hidden behind a wall.
    /// </summary>
    public static SuperhotWeaponPickup FindLookedAt(Transform view, float range, float radius)
    {
        SuperhotWeaponPickup best = null;
        float bestOffset = float.MaxValue;
        foreach (SuperhotWeaponPickup pickup in Active)
        {
            if (pickup == null) continue;
            Collider shape = pickup.GetComponent<Collider>();
            Vector3 center = shape != null ? shape.bounds.center : pickup.transform.position;
            Vector3 toPickup = center - view.position;
            float along = Vector3.Dot(toPickup, view.forward);
            if (along < 0f || along > range) continue;
            // Allow a little more slack the further away the gun is.
            float offset = (toPickup - view.forward * along).magnitude;
            if (offset > radius + along * 0.08f || offset >= bestOffset) continue;
            if (Physics.Raycast(view.position, toPickup.normalized, toPickup.magnitude - 0.05f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            bestOffset = offset;
            best = pickup;
        }
        return best;
    }

    public void Collect() => Destroy(gameObject);

    private void OnEnable() => Active.Add(this);
    private void OnDisable() => Active.Remove(this);
}
