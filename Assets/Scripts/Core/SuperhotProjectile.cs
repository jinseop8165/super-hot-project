using UnityEngine;
using System.Collections.Generic;

/// <summary>A visible, swept projectile driven exclusively by scaled world time.</summary>
public sealed class SuperhotProjectile : MonoBehaviour
{
    public static readonly HashSet<SuperhotProjectile> Active = new HashSet<SuperhotProjectile>();
    public Vector3 Velocity => velocity;
    public Transform Owner => owner;
    private void OnEnable() => Active.Add(this);
    private void OnDisable() => Active.Remove(this);
    private Transform owner;
    private Vector3 velocity;
    private float remainingLifetime = 6f;
    private float radius = 0.025f;
    private LineRenderer trail;
    private Vector3 spawnPosition;
    private Material ownedMaterial;
    private bool hit;

    public void Initialize(Transform shooter, Vector3 direction, float speed, Material material)
    {
        owner = shooter;
        velocity = direction.normalized * speed;
        spawnPosition = transform.position;
        ownedMaterial = material;
        trail = gameObject.AddComponent<LineRenderer>();
        trail.sharedMaterial = material;
        trail.positionCount = 2;
        trail.startWidth = 0.035f;
        trail.endWidth = 0.006f;
        trail.SetPosition(0, spawnPosition);
        trail.SetPosition(1, spawnPosition);
    }

    private void Update() => Step(Time.deltaTime);

    private void Step(float deltaTime)
    {
        if (hit || deltaTime <= 0f) return;
        // A muzzle placed against a surface must not spawn a bullet through it.
        foreach (Collider overlap in Physics.OverlapSphere(transform.position, radius,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (IsOwner(overlap)) continue;
            Impact(transform.position, -velocity.normalized, overlap);
            return;
        }

        Vector3 delta = velocity * deltaTime;
        RaycastHit closest = default;
        bool found = false;
        foreach (RaycastHit candidate in Physics.SphereCastAll(transform.position, radius,
                     velocity.normalized, delta.magnitude, Physics.DefaultRaycastLayers,
                     QueryTriggerInteraction.Ignore))
        {
            if (IsOwner(candidate.collider) || (found && candidate.distance >= closest.distance)) continue;
            closest = candidate;
            found = true;
        }
        if (found)
        {
            Impact(closest.point, closest.normal, closest.collider);
            return;
        }

        transform.position += delta;
        if (trail != null)
        {
            float length = Mathf.Min(0.65f, Vector3.Distance(spawnPosition, transform.position));
            trail.SetPosition(0, transform.position);
            trail.SetPosition(1, transform.position - velocity.normalized * length);
        }
        remainingLifetime -= deltaTime;
        if (remainingLifetime <= 0f) Destroy(gameObject);
    }

    private bool IsOwner(Collider collider)
    {
        if (owner == null) return false;
        if (collider.transform == owner || collider.transform.IsChildOf(owner)) return true;
        SuperhotHealth shooter = owner.GetComponentInParent<SuperhotHealth>();
        SuperhotHealth target = collider.GetComponentInParent<SuperhotHealth>();
        return shooter != null && target != null && shooter.IsPlayer == target.IsPlayer;
    }

    private void Impact(Vector3 point, Vector3 normal, Collider collider)
    {
        hit = true;
        Active.Remove(this);
        SuperhotHealth target = collider.GetComponentInParent<SuperhotHealth>();
        if (target != null)
            target.ApplyDamage(1, owner != null ? owner.GetComponentInParent<SuperhotHealth>() : null, point, velocity.normalized);
        Rigidbody body = collider.attachedRigidbody;
        transform.position = point + normal * radius;
        if (body != null && !body.isKinematic)
            body.AddForceAtPosition(velocity.normalized * 2f, point, ForceMode.Impulse);
        // Reuse this bullet as a short impact spark; no colliders or persistent debris.
        transform.localScale = Vector3.one * 0.09f;
        if (trail != null) trail.enabled = false;
        Destroy(gameObject, 0.08f);
    }

    private void OnDestroy()
    {
        if (ownedMaterial != null) Destroy(ownedMaterial);
    }
}
