using UnityEngine;

/// <summary>
/// A pistol thrown by the player. Flies with physics (so it slows down with world time),
/// kills the first enemy it hits in one blow, then lies on the floor for a few seconds.
/// </summary>
[DisallowMultipleComponent]
public sealed class SuperhotThrownWeapon : MonoBehaviour
{
    [Tooltip("Minimum impact speed that still counts as a hit (metres per second).")]
    [SerializeField, Min(0f)] private float minimumHitSpeed = 2f;
    [Tooltip("Damage dealt on impact. Large enough to knock down any enemy in one hit.")]
    [SerializeField, Min(1)] private int damage = 9999;
    [Tooltip("Seconds before the thrown pistol disappears.")]
    [SerializeField, Min(0.5f)] private float lifetime = 8f;

    private Transform owner;
    private SuperhotHealth ownerHealth;
    private bool spent;

    public void Initialize(Transform thrower, SuperhotHealth throwerHealth, Collider ignore,
        Vector3 velocity, Vector3 angularVelocity)
    {
        owner = thrower;
        ownerHealth = throwerHealth;

        // The visual copy came from the camera-mounted pistol: drop the muzzle flash and any colliders.
        Transform flash = FindChild(transform, "Muzzle Flash");
        if (flash != null) DestroyImmediate(flash.gameObject);
        foreach (Collider old in GetComponentsInChildren<Collider>(true)) DestroyImmediate(old);

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        Bounds bounds = LocalMeshBounds(transform);
        box.center = bounds.center;
        box.size = bounds.size;
        if (ignore != null) Physics.IgnoreCollision(box, ignore);

        Rigidbody body = gameObject.AddComponent<Rigidbody>();
        body.mass = 1f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity = velocity;
        body.angularVelocity = angularVelocity;

        Destroy(gameObject, lifetime);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (spent) return;
        if (owner != null && (collision.transform == owner || collision.transform.IsChildOf(owner))) return;
        spent = true; // only the first impact can hurt
        if (collision.relativeVelocity.magnitude < minimumHitSpeed) return;
        SuperhotHealth target = collision.collider.GetComponentInParent<SuperhotHealth>();
        if (target == null || target == ownerHealth) return;
        Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        target.ApplyDamage(damage, ownerHealth, point, -collision.relativeVelocity.normalized);
    }

    /// <summary>Bounds of every mesh under <paramref name="root"/>, in root space.</summary>
    internal static Bounds LocalMeshBounds(Transform root)
    {
        bool found = false;
        Bounds result = new Bounds(Vector3.zero, Vector3.one * 0.2f);
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds mesh = filter.sharedMesh.bounds;
            Matrix4x4 toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mesh.center + Vector3.Scale(mesh.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 point = toRoot.MultiplyPoint3x4(corner);
                if (!found)
                {
                    result = new Bounds(point, Vector3.zero);
                    found = true;
                }
                else result.Encapsulate(point);
            }
        }
        return result;
    }

    internal static Transform FindChild(Transform root, string name)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;
        return null;
    }
}
