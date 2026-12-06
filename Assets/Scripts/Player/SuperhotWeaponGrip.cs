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
    private readonly List<Quaternion> fistRotations = new List<Quaternion>();
    private float weight;

    // [Grip] Finger curl while holding the pistol (-1 = fully curled, 0 = straight).
    private const float GripFingerCurl = -1f;
    private const float GripTriggerCurl = -0.45f;  // right index rests on the trigger
    private const float GripThumbCurl = -0.35f;
    // [Grip] Finger curl for the melee fist (original values).
    private const float FistFingerCurl = -0.85f;
    private const float FistThumbCurl = -0.3f;
    // [Grip] Side-to-side spread of the four fingers (0 = closed together, neutral).
    private const float FingerSpread = 0f;

    private sealed class Arm
    {
        public Transform upper, lower, hand;
        public Quaternion gripBasis;
        public Vector3 upperLocalPosition;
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
                    if (!IsFingerMuscle(name)) continue;
                    // [Grip] Close the fingers together so they wrap the grip as one.
                    if (name.Contains("Spread"))
                    {
                        if (!name.Contains("Thumb")) pose.muscles[i] = FingerSpread;
                        continue;
                    }
                    if (!name.Contains("Stretched")) continue;
                    pose.muscles[i] = name.Contains("Thumb") ? GripThumbCurl
                        : name.StartsWith("Right") && name.Contains("Index") ? GripTriggerCurl
                        : GripFingerCurl;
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
                for (int i = 0; i < names.Length; i++)
                {
                    string name = names[i];
                    if (name.Contains("Stretched") && IsFingerMuscle(name))
                        pose.muscles[i] = name.Contains("Thumb") ? FistThumbCurl : FistFingerCurl;
                }
                handler.SetHumanPose(ref pose);
                foreach (Transform finger in fingers) fistRotations.Add(finger.localRotation);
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

    private static bool IsFingerMuscle(string name) =>
        name.Contains("Thumb") || name.Contains("Index") || name.Contains("Middle") ||
        name.Contains("Ring") || name.Contains("Little");

    private Arm CreateArm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand,
        HumanBodyBones middle, HumanBodyBones index, HumanBodyBones little)
    {
        var arm = new Arm { upper = animator.GetBoneTransform(upper), lower = animator.GetBoneTransform(lower), hand = animator.GetBoneTransform(hand) };
        if (arm.upper == null || arm.lower == null || arm.hand == null) return null;
        arm.upperLocalPosition = arm.upper.localPosition;
        Transform middleBone = animator.GetBoneTransform(middle);
        Transform indexBone = animator.GetBoneTransform(index);
        Transform littleBone = animator.GetBoneTransform(little);
        Vector3 fingers = middleBone != null ? arm.hand.InverseTransformDirection(middleBone.position - arm.hand.position).normalized : Vector3.up;
        Vector3 across = indexBone != null && littleBone != null
            ? arm.hand.InverseTransformDirection(indexBone.position - littleBone.position).normalized : Vector3.right;
        arm.gripBasis = Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(across, fingers), fingers));
        return arm;
    }

    public void Apply(Transform weapon, Vector3 rightGrip, Vector3 leftGrip, bool holding, float deltaTime, Transform view = null, bool constrainWeapon = true)
    {
        if (right == null || left == null) return;
        weight = Mathf.MoveTowards(weight, holding ? 1f : 0f, deltaTime * 8f);
        // [Punch] When the hands let go, leave the arms entirely to the animation.
        if (weight <= 0f) return;
        if (view != null) PlaceFirstPersonShoulders(view, weight);

        for (int i = 0; i < fingers.Count; i++)
            fingers[i].localRotation = Quaternion.Slerp(fingers[i].localRotation, fingerRotations[i], weight);

        // Pull the camera-mounted weapon into reach at steep aim angles. Move it as
        // one object so the muzzle, fingers and firing origin remain aligned.
        if (holding && constrainWeapon)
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

    public void RestoreArmAnchors()
    {
        if (right != null) right.upper.localPosition = right.upperLocalPosition;
        if (left != null) left.upper.localPosition = left.upperLocalPosition;
    }

    private void PlaceFirstPersonShoulders(Transform view, float blend = 1f)
    {
        // Only the player's arms follow the view. Keep the body, head and camera
        // untouched, and leave enough reach for both hands inside the view frustum.
        right.upper.position = Vector3.Lerp(right.upper.position, view.TransformPoint(new Vector3(0.18f, -0.22f, -0.08f)), blend);
        left.upper.position = Vector3.Lerp(left.upper.position, view.TransformPoint(new Vector3(-0.18f, -0.22f, -0.08f)), blend);
    }

    public void ApplyPunch(Transform camera, float progress, float blend = 1f)
    {
        if (right == null || left == null) return;
        PlaceFirstPersonShoulders(camera);
        float gripWeight = weight;
        weight = Mathf.Clamp01(blend);
        for (int i = 0; i < fingers.Count; i++) fingers[i].localRotation = Quaternion.Slerp(fingers[i].localRotation, fistRotations[i], weight);
        // The fist reaches the crosshair at the same 35% point as the melee hit.
        float extension = progress < 0.35f
            ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.35f, progress))
            : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.75f, progress));
        Vector3 target = Vector3.Lerp(new Vector3(0.19f, -0.12f, 0.24f),
            new Vector3(0.025f, -0.035f, 0.48f), extension);
        Quaternion palm = Quaternion.LookRotation(camera.right, camera.forward);
        Solve(right, camera.TransformPoint(target), palm * right.gripBasis, camera.right - camera.up);
        Solve(left, camera.TransformPoint(new Vector3(-0.17f, -0.12f, 0.27f)),
            palm * left.gripBasis, -camera.right - camera.up);
        weight = gripWeight;
    }

    // [Punch] Keep the animated arm motion (bend, extension, timing), but hang the arms from
    // view-relative shoulders and swing each arm so it points at the crosshair. The punch clip
    // was authored with a torso twist; without the twist its arms would point sideways.
    private static readonly Vector3 PunchShoulderRight = new Vector3(0.18f, -0.22f, -0.08f);
    private static readonly Vector3 PunchShoulderLeft = new Vector3(-0.18f, -0.22f, -0.08f);
    // [Punch] Where each fist aims, relative to the camera (slightly below and inside the crosshair).
    private static readonly Vector3 PunchAimRight = new Vector3(0.04f, -0.06f, 0.55f);
    private static readonly Vector3 PunchAimLeft = new Vector3(-0.04f, -0.06f, 0.55f);

    public void ApplyAnimatedArmsToView(Transform view, Transform body, float blend)
    {
        if (right == null || left == null || blend <= 0f) return;
        AimArm(right, view.TransformPoint(PunchShoulderRight), view.TransformPoint(PunchAimRight), blend);
        AimArm(left, view.TransformPoint(PunchShoulderLeft), view.TransformPoint(PunchAimLeft), blend);
    }

    private static void AimArm(Arm arm, Vector3 shoulder, Vector3 aim, float blend)
    {
        arm.upper.position = Vector3.Lerp(arm.upper.position, shoulder, blend);
        Vector3 current = arm.hand.position - arm.upper.position;
        Vector3 desired = aim - arm.upper.position;
        if (current.sqrMagnitude < 0.000001f || desired.sqrMagnitude < 0.000001f) return;
        Quaternion swing = Quaternion.FromToRotation(current, desired);
        arm.upper.rotation = Quaternion.Slerp(Quaternion.identity, swing, blend) * arm.upper.rotation;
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
