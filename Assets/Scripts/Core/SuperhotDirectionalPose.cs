using UnityEngine;

/// <summary>Turn the legs into the travel direction while keeping the torso aimed forward.</summary>
public sealed class SuperhotDirectionalPose
{
    private readonly Transform root, hips, spine;
    private float yaw;
    public bool Backwards { get; private set; }
    public SuperhotDirectionalPose(Animator animator, Transform facing)
    {
        root = facing;
        if (animator == null || !animator.isHuman) return;
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        spine = animator.GetBoneTransform(HumanBodyBones.Spine);
    }
    public void UpdateDirection(Vector3 velocity, float deltaTime)
    {
        Vector3 local = root.InverseTransformDirection(velocity);
        float target = 0f;
        if (local.sqrMagnitude > 0.01f)
        {
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            Backwards = Mathf.Abs(angle) > (Backwards ? 80f : 100f);
            target = Backwards ? Mathf.DeltaAngle(180f, angle) : angle;
        }
        yaw = Mathf.MoveTowardsAngle(yaw, target, deltaTime * 240f);
    }
    public void Apply(float amount = 1f)
    {
        if (hips == null || spine == null) return;
        Quaternion upper = spine.rotation;
        hips.rotation = Quaternion.AngleAxis(yaw * amount, root.up) * hips.rotation;
        spine.rotation = upper;
    }
}
