using UnityEngine;

/// <summary>Turn the legs into the travel direction while keeping the torso aimed forward.</summary>
public sealed class SuperhotDirectionalPose
{
    private readonly Transform root, hips, spine;
    private float yaw;
    public bool Backwards { get; private set; }

    // [Strafe] -1 = left strafe clip, 0 = no strafe, 1 = right strafe clip.
    public int Strafe { get; private set; }

    // [Strafe] When true, sideways movement plays dedicated strafe clips and the
    // legs only twist by the angle left over from the nearest clip direction.
    // When false, behaviour is identical to the original (walk clip + leg twist).
    public bool UseStrafeClips { get; set; }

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

            // [Strafe] Pick a strafe clip when travel is mostly sideways.
            // Hysteresis (enter above 70 deg, leave below 60 deg) stops the
            // walk/strafe clips from flickering around the diagonal.
            int previousStrafe = Strafe;
            Strafe = 0;
            if (UseStrafeClips && !Backwards)
            {
                float threshold = previousStrafe != 0 ? 60f : 70f;
                if (Mathf.Abs(angle) > threshold) Strafe = angle > 0f ? 1 : -1;
            }

            if (Backwards) target = Mathf.DeltaAngle(180f, angle);
            else if (Strafe != 0) target = Mathf.DeltaAngle(Strafe * 90f, angle);
            else target = angle;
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
