using System.Collections.Generic;
using UnityEngine;

/// <summary>Late-frame arm IK: solve after the camera and weapon move, avoiding a one-frame hand lag.</summary>
public sealed class SuperhotWeaponGrip
{
    private readonly Animator animator;
    private readonly Arm right;
    private readonly Arm left;
    private readonly List<Transform> fingers = new List<Transform>();
    private readonly List<Quaternion> fingerRotations = new List<Quaternion>();
    private float weight;

    private sealed class Arm
    {
        public Transform upper, lower, hand;
        public Quaternion gripBasis;
    }

    public SuperhotWeaponGrip(Animator humanoid)
    {
        animator = humanoid;
        if (animator == null || !animator.isHuman || animator.avatar == null) return;
        right = CreateArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightIndexProximal,
            HumanBodyBones.RightLittleProximal);
        left = CreateArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
            HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftIndexProximal,
            HumanBodyBones.LeftLittleProximal);
        CacheFingerPose();
    }

    private void CacheFingerPose()
    {
        // HumanPoseHandler writes the entire skeleton, including the body position.
        // Sample once and restore every transform; never round-trip the moving body.
        Transform[] bones = animator.GetComponentsInChildren<Transform>(true);
        var positions = new Vector3[bones.Length];
        var rotations = new Quaternion[bones.Length];
        var scales = new Vector3[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            positions[i] = bones[i].localPosition;
            rotations[i] = bones[i].localRotation;
            scales[i] = bones[i].localScale;
        }
        using (var handler = new HumanPoseHandler(animator.avatar, animator.transform))
        {
            try
            {
                var pose = new HumanPose();
                handler.GetHumanPose(ref pose);
                string[] names = HumanTrait.MuscleName;
                for (int i = 0; i < names.Length; i++)
                {
                    string name = names[i];
                    if (!name.Contains("Stretched") ||
                        !(name.Contains("Thumb") || name.Contains("Index") || name.Contains("Middle") || name.Contains("Ring") || name.Contains("Little"))) continue;
                    pose.muscles[i] = name.Contains("Thumb") ? -0.1f : name.StartsWith("Right") && name.Contains("Index") ? -0.3f : -0.65f;
                }
                handler.SetHumanPose(ref pose);
                foreach (HumanBodyBones bone in System.Enum.GetValues(typeof(HumanBodyBones)))
                {
                    string name = bone.ToString();
                    if (!(name.Contains("Thumb") || name.Contains("Index") || name.Contains("Middle") || name.Contains("Ring") || name.Contains("Little"))) continue;
                    Transform finger = animator.GetBoneTransform(bone);
                    if (finger == null) continue;
                    fingers.Add(finger);
                    fingerRotations.Add(finger.localRotation);
                }
            }
            finally
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    bones[i].localPosition = positions[i];
                    bones[i].localRotation = rotations[i];
                    bones[i].localScale = scales[i];
                }
            }
        }
    }

    private Arm CreateArm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand,
        HumanBodyBones middle, HumanBodyBones index, HumanBodyBones little)
    {
        var arm = new Arm { upper = animator.GetBoneTransform(upper), lower = animator.GetBoneTransform(lower), hand = animator.GetBoneTransform(hand) };
        if (arm.upper == null || arm.lower == null || arm.hand == null) return null;
        Transform middleBone = animator.GetBoneTransform(middle);
        Transform indexBone = animator.GetBoneTransform(index);
        Transform littleBone = animator.GetBoneTransform(little);
        Vector3 fingers = middleBone != null ? arm.hand.InverseTransformDirection(middleBone.position - arm.hand.position).normalized : Vector3.up;
        Vector3 across = indexBone != null && littleBone != null
            ? arm.hand.InverseTransformDirection(indexBone.position - littleBone.position).normalized : Vector3.right;
        arm.gripBasis = Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(across, fingers), fingers));
        return arm;
    }

    public void Apply(Transform weapon, Vector3 rightGrip, Vector3 leftGrip, bool holding, float deltaTime)
    {
        if (right == null || left == null) return;
        weight = Mathf.MoveTowards(weight, holding ? 1f : 0f, deltaTime * 8f);
        if (weight <= 0f) return;

        for (int i = 0; i < fingers.Count; i++)
            fingers[i].localRotation = Quaternion.Slerp(fingers[i].localRotation, fingerRotations[i], weight);

        // Pull the camera-mounted weapon into reach at steep aim angles. Move it as
        // one object so the muzzle, fingers and firing origin remain aligned.
        if (holding)
        {
            for (int i = 0; i < 3; i++)
            {
                KeepWithinReach(right, weapon, rightGrip);
                KeepWithinReach(left, weapon, leftGrip);
            }
        }
        Quaternion palm = Quaternion.LookRotation(weapon.right, weapon.forward);
        Solve(right, weapon.TransformPoint(rightGrip), palm * right.gripBasis,
            animator.transform.right * 0.65f - Vector3.up);
        Solve(left, weapon.TransformPoint(leftGrip), palm * left.gripBasis,
            -animator.transform.right * 0.65f - Vector3.up);
    }

    private static void KeepWithinReach(Arm arm, Transform weapon, Vector3 socket)
    {
        float reach = (Vector3.Distance(arm.upper.position, arm.lower.position) +
            Vector3.Distance(arm.lower.position, arm.hand.position)) * 0.97f;
        Vector3 offset = weapon.TransformPoint(socket) - arm.upper.position;
        if (offset.magnitude > reach) weapon.position -= offset.normalized * (offset.magnitude - reach);
    }

    private void Solve(Arm arm, Vector3 target, Quaternion rotation, Vector3 elbowHint)
    {
        Vector3 shoulder = arm.upper.position;
        float upperLength = Vector3.Distance(shoulder, arm.lower.position);
        float lowerLength = Vector3.Distance(arm.lower.position, arm.hand.position);
        Vector3 direction = target - shoulder;
        float distance = Mathf.Clamp(direction.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f,
            upperLength + lowerLength - 0.001f);
        direction.Normalize();
        Vector3 bend = Vector3.ProjectOnPlane(elbowHint, direction).normalized;
        if (bend.sqrMagnitude < 0.01f) bend = Vector3.ProjectOnPlane(animator.transform.forward, direction).normalized;
        float along = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2f * distance);
        Vector3 elbow = shoulder + direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        Quaternion upperRotation = Quaternion.FromToRotation(arm.lower.position - shoulder, elbow - shoulder) * arm.upper.rotation;
        arm.upper.rotation = Quaternion.Slerp(arm.upper.rotation, upperRotation, weight);
        Quaternion lowerRotation = Quaternion.FromToRotation(arm.hand.position - arm.lower.position, target - arm.lower.position) * arm.lower.rotation;
        arm.lower.rotation = Quaternion.Slerp(arm.lower.rotation, lowerRotation, weight);
        arm.hand.rotation = Quaternion.Slerp(arm.hand.rotation, rotation, weight);
    }

}
