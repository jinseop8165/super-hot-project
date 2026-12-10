using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Camera entrance followed by first-person movement. Uses real time while the world is paused.</summary>
[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public sealed class SuperhotPlayerIntro : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private SuperhotTimeController worldTime;
    [Header("Opening")]
    [SerializeField, Min(0.1f)] private float introDuration = 3f;
    [SerializeField] private float fallbackEyeHeight = 1.65f;
    [Tooltip("Place the camera in front of the face while keeping the body and arms visible.")]
    [SerializeField, Range(0.05f, 0.3f)] private float eyeForwardOffset = 0.22f;
    [Header("Movement")]
    [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.12f;
    [SerializeField, Min(0.05f)] private float accelerationTime = 0.14f;
    [SerializeField, Min(0.05f)] private float stoppingTime = 0.28f;
    [SerializeField, Min(0.1f)] private float sprintTransitionTime = 0.55f;
    [SerializeField, Min(0.1f)] private float jumpHeight = 1.2f;
    [SerializeField, Min(0.1f)] private float sprintReferenceSpeed = 2.84f;
    [SerializeField, Min(0.1f)] private float walkReferenceSpeed = 1.31f;
    [SerializeField, Min(0.1f)] private float jumpClipDuration = 1.2f;
    [Header("Animation")]
    [SerializeField, Min(0.01f)] private float animationBlendDuration = 0.15f;
    [Tooltip("Changes the footstep cadence and the distance travelled together.")]
    [SerializeField, Range(0.5f, 2.5f)] private float walkPlaybackRate = 1f;
    // [Punch] Speed boost while punching. Legs speed up with it, so the feet do not slide.
    [Tooltip("Movement speed multiplier while punching (1 = unchanged).")]
    [SerializeField, Range(1f, 2f)] private float punchMoveSpeedMultiplier = 1.4f;
    // [Punch] Melee timing. Match these to the punch clip.
    [Tooltip("Length of one punch in seconds (clip length / state speed).")]
    [SerializeField, Min(0.1f)] private float meleeDuration = 0.75f;
    [Tooltip("When the hit lands, as a fraction of the punch (0 = start, 1 = end).")]
    [SerializeField, Range(0f, 1f)] private float meleeHitPoint = 0.35f;
    // [Sprint] Holding Shift plays every movement clip faster (walk/run, strafe, backward).
    [Tooltip("Playback and movement speed multiplier while Shift is held (1 = unchanged).")]
    [SerializeField, Range(1f, 2f)] private float sprintPlaybackMultiplier = 1.5f;

    private CharacterController motor;
    private Animator animator;
    private SuperhotPistol pistol;
    private SuperhotWeaponGrip meleeGrip;
    private SuperhotDirectionalPose directionalPose;
    private static readonly int BackwardWalkState = Animator.StringToHash("Base Layer.BackwardWalk");
    private bool animatorWasEnabled;
    private bool originalRootMotion;
    private float originalAnimatorSpeed;
    private AnimatorUpdateMode originalAnimatorUpdateMode;
    private AnimatorCullingMode originalAnimatorCullingMode;
    private bool hasLocomotion;
    private bool walking;
    private bool sprinting;
    private bool hasMovementInput;
    private float sprintBlend;
    private float jumpAnimationRate = 1f;
    private static readonly int SprintBlend = Animator.StringToHash("SprintBlend");
    private bool airborne;
    private float movementAmount;
    private float worldMotionSpeed;
    private float lastGroundedTime = float.NegativeInfinity;
    private float jumpPressedTime = float.NegativeInfinity;
    private Vector3 airVelocity;
    private int locomotionState;
    private static readonly int JumpState = Animator.StringToHash("Base Layer.Jump");
    private static readonly int JumpPlaybackSpeed = Animator.StringToHash("JumpPlaybackSpeed");
    private bool attacking;
    private bool meleeHitChecked;
    private float attackElapsed;
    private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
    private static readonly int WalkState = Animator.StringToHash("Base Layer.Walk");
    private static readonly int WalkPlaybackSpeed = Animator.StringToHash("WalkPlaybackSpeed");
    // [Strafe] Optional sideways states. If the controller lacks them, nothing changes.
    private static readonly int StrafeLeftState = Animator.StringToHash("Base Layer.StrafeLeft");
    private static readonly int StrafeRightState = Animator.StringToHash("Base Layer.StrafeRight");
    private bool hasStrafe;
    private float lastStrideSpeed;
    // [Punch] Optional animated punch on an "UpperBody" layer with PunchLeft / PunchRight states.
    // If the controller lacks them, the original code-driven punch is used.
    private static readonly int PunchLeftState = Animator.StringToHash("UpperBody.PunchLeft");
    private static readonly int PunchRightState = Animator.StringToHash("UpperBody.PunchRight");
    private const float PunchLayerFadeTime = 0.08f;
    private int punchLayer = -1;
    private bool nextPunchLeft = true;
    private float punchLayerWeight;
    private float punchBoostWeight;
    private float MoveBoost => Mathf.Lerp(1f, punchMoveSpeedMultiplier, punchBoostWeight);
    private float SprintBoost => Mathf.Lerp(1f, sprintPlaybackMultiplier, Mathf.SmoothStep(0f, 1f, sprintBlend));
    public bool UsesAnimatedPunch => punchLayer >= 0;
    private Collider[] modelColliders;
    private bool[] colliderStates;
    private SkinnedMeshRenderer[] bodyRenderers;
    private bool[] originalOffscreenUpdates;
    private Vector3 eyeOffset;
    private Vector3 cameraStart;
    private Quaternion cameraStartRotation;
    private float originalNearClip;
    private float elapsed;
    private float pitch;
    private float verticalSpeed;
    private Vector3 strideDirection;
    private bool playing;
    private bool initialized;
    private bool combatEnded;
    internal bool InputBlockedByIntro { get; set; }
    internal float CameraArrivalProgress => Mathf.Clamp01(elapsed / Mathf.Max(.01f, introDuration));

    public bool IsCameraReady => initialized && playing && !combatEnded &&
        playerCamera != null && playerCamera.isActiveAndEnabled &&
        motor != null && motor.enabled;
    public Camera PlayerCamera => playerCamera;
    public bool IsMeleeAttacking => attacking;
    public float MeleeProgress => Mathf.Clamp01(attackElapsed / meleeDuration);
    public SuperhotWeaponGrip FirstPersonArms => meleeGrip;
    private CursorLockMode originalCursorLock;
    private bool originalCursorVisible;

    private void Start()
    {
        if (playerCamera == null || worldTime == null)
        {
            Debug.LogError("Assign Player Camera and World Time to SuperhotPlayerIntro.", this);
            enabled = false;
            return;
        }

        cameraStart = playerCamera.transform.position;
        cameraStartRotation = playerCamera.transform.rotation;
        originalNearClip = playerCamera.nearClipPlane;
        originalCursorLock = Cursor.lockState;
        originalCursorVisible = Cursor.visible;
        animator = GetComponentInChildren<Animator>();
        pistol = GetComponent<SuperhotPistol>();
        eyeOffset = Vector3.up * fallbackEyeHeight;
        if (animator != null)
        {
            animatorWasEnabled = animator.enabled;
            originalRootMotion = animator.applyRootMotion;
            originalAnimatorSpeed = animator.speed;
            originalAnimatorUpdateMode = animator.updateMode;
            originalAnimatorCullingMode = animator.cullingMode;
            animator.enabled = true;
            animator.applyRootMotion = true;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            hasLocomotion = animator.HasState(0, IdleState) && animator.HasState(0, WalkState);
            if (hasLocomotion)
            {
                locomotionState = IdleState;
                animator.Play(IdleState, 0, 0f);
                animator.Update(0f);
            }
            else
                Debug.LogWarning("Player Animator needs the SuperhotPlayerLocomotion controller.", this);
            if (animator.isHuman)
            {
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (head != null)
                {
                    eyeOffset = transform.InverseTransformPoint(head.position);
                    eyeOffset.y += 0.08f;
                }
            }
            // Hold the idle pose during the opening camera movement.
            animator.speed = 0f;
        }
        if (animator != null) meleeGrip = new SuperhotWeaponGrip(animator);
        directionalPose = new SuperhotDirectionalPose(animator, transform);
        // [Strafe] Use strafe clips only when both states exist in the Base Layer.
        hasStrafe = animator != null && animator.HasState(0, StrafeLeftState) && animator.HasState(0, StrafeRightState);
        directionalPose.UseStrafeClips = hasStrafe;
        // [Punch] Use the animated punch only when the layer and both states exist.
        if (animator != null)
        {
            int layer = animator.GetLayerIndex("UpperBody");
            if (layer > 0 && animator.HasState(layer, PunchLeftState) && animator.HasState(layer, PunchRightState))
            {
                punchLayer = layer;
                animator.SetLayerWeight(punchLayer, 0f);
            }
        }
        eyeOffset.z += eyeForwardOffset;

        modelColliders = GetComponentsInChildren<Collider>();
        colliderStates = new bool[modelColliders.Length];
        for (int i = 0; i < modelColliders.Length; i++)
        {
            colliderStates[i] = modelColliders[i].enabled;
            modelColliders[i].enabled = false;
        }
        motor = gameObject.AddComponent<CharacterController>();
        motor.height = Mathf.Max(1f, eyeOffset.y + 0.15f);
        motor.radius = 0.3f;
        motor.center = Vector3.up * motor.height * 0.5f;
        motor.stepOffset = 0.25f;
        motor.skinWidth = 0.03f;
        motor.minMoveDistance = 0f;

        bodyRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
        originalOffscreenUpdates = new bool[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            originalOffscreenUpdates[i] = bodyRenderers[i].updateWhenOffscreen;
            bodyRenderers[i].updateWhenOffscreen = true;
        }
        initialized = true;
        playerCamera.nearClipPlane = 0.05f;
        worldTime.SetGameplayPaused(true);
        LockCursor();
    }

    private void Update()
    {
        meleeGrip?.RestoreArmAnchors();
        if (!initialized || combatEnded) return;
        if (!playing)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / introDuration));
            Vector3 destination = transform.TransformPoint(eyeOffset);
            playerCamera.transform.SetPositionAndRotation(
                Vector3.Lerp(cameraStart, destination, t),
                Quaternion.Slerp(cameraStartRotation, transform.rotation, t));
            if (elapsed >= introDuration)
            {
                playing = true;
                if (animator != null) animator.speed = 1f;
                worldTime.SetGameplayPaused(false);
            }
            return;
        }

        if (InputBlockedByIntro) return;

        UpdateAttack();
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            strideDirection = Vector3.zero;
            movementAmount = 0f;
            hasMovementInput = false;
            sprintBlend = 0f;
            airVelocity = Vector3.zero;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) LockCursor();
            worldTime.ReportPlayerActivity(attacking ? 1f : 0f);
            UpdateLocomotion(false);
            return;
        }

        Vector2 look = mouse == null ? Vector2.zero : mouse.delta.ReadValue() * mouseSensitivity;
        bool leftClick = mouse != null && mouse.leftButton.wasPressedThisFrame;
        // [Throw] Armed = holding the pistol (including mid-throw). Punches only come out bare-handed.
        bool armed = pistol != null && pistol.isActiveAndEnabled && pistol.HasWeapon;
        if (leftClick && armed && !attacking) pistol.RequestFire();
        bool meleeRequested = keyboard != null && keyboard.fKey.wasPressedThisFrame;
        // [Throw] Bare-handed click on a dropped gun picks it up instead of punching.
        bool pickedUp = leftClick && !armed && !attacking && pistol != null && pistol.isActiveAndEnabled && pistol.TryPickup();
        if ((meleeRequested || (leftClick && !pickedUp)) && !armed && !attacking && animator != null)
        {
            attacking = true;
            meleeHitChecked = false;
            attackElapsed = 0f;
            // [Punch] Alternate left and right punches, restarting the clip each time.
            if (punchLayer >= 0)
            {
                animator.CrossFadeInFixedTime(nextPunchLeft ? PunchLeftState : PunchRightState, 0.05f, punchLayer, 0f);
                nextPunchLeft = !nextPunchLeft;
            }
        }
        transform.Rotate(0f, look.x, 0f);
        pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
        Vector2 input = Vector2.zero;
        if (keyboard != null)
        {
            input.x = ((keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) ? 1f : 0f)
                    - ((keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) ? 1f : 0f);
            input.y = ((keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) ? 1f : 0f)
                    - ((keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) ? 1f : 0f);
        }
        input = Vector2.ClampMagnitude(input, 1f);
        bool wantsMove = input.sqrMagnitude > 0.001f;
        hasMovementInput = wantsMove;
        if (wantsMove)
        {
            strideDirection = (transform.right * input.x + transform.forward * input.y).normalized;
            sprinting = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        sprintBlend = Mathf.MoveTowards(sprintBlend, sprinting && movementAmount > 0.01f ? 1f : 0f,
            dt / sprintTransitionTime);
        movementAmount = Mathf.MoveTowards(movementAmount, wantsMove ? 1f : 0f,
            dt / (wantsMove ? accelerationTime : stoppingTime));
        if (motor.isGrounded && verticalSpeed <= 0f) lastGroundedTime = Time.unscaledTime;
        if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            jumpPressedTime = Time.unscaledTime;
        if (!airborne && Time.unscaledTime - lastGroundedTime <= 0.1f &&
            Time.unscaledTime - jumpPressedTime <= 0.12f)
        {
            airborne = true;
            jumpPressedTime = float.NegativeInfinity;
            verticalSpeed = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * jumpHeight);
            airVelocity = strideDirection * movementAmount * Mathf.Lerp(walkReferenceSpeed, sprintReferenceSpeed, Mathf.SmoothStep(0f, 1f, sprintBlend));
            motor.stepOffset = 0f;
            jumpAnimationRate = jumpClipDuration / (2f * verticalSpeed / Mathf.Abs(Physics.gravity.y));
        }
        if (airborne)
        {
            animator.SetFloat(JumpPlaybackSpeed, jumpAnimationRate * Time.timeScale);
            Vector3 desired = strideDirection * movementAmount * MoveBoost * Mathf.Lerp(walkReferenceSpeed, sprintReferenceSpeed, Mathf.SmoothStep(0f, 1f, sprintBlend));
            airVelocity = Vector3.MoveTowards(airVelocity, desired, 5f * dt);
        }
        directionalPose.UpdateDirection(strideDirection * movementAmount, dt);
        UpdateLocomotion(movementAmount > 0.015f);
        // Report the latest measured speed on every Update, including frames where
        // Unity does not evaluate a new animation pose.
        float motionActivity = airborne ? (hasMovementInput ? 1f : 0f) : worldMotionSpeed / sprintReferenceSpeed;
        float lookActivity = airborne ? 0f : 0.2f * Mathf.Clamp01(look.magnitude / 5f);
        worldTime.ReportPlayerActivity(attacking ? 1f : Mathf.Max(motionActivity, lookActivity));
    }

    // Unity calls this after evaluating the pose. Use that same frame's authored
    // stride, rather than moving independently at a guessed metres-per-second speed.
    private void OnAnimatorMove()
    {
        if (!initialized || !playing || combatEnded || motor == null || animator == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float physicsDt = airborne ? dt * Time.timeScale : dt;
        if (motor.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += Physics.gravity.y * physicsDt;
        Vector3 rootDelta = animator.deltaPosition;
        rootDelta.y = 0f;
        // [Strafe] Strafe clips travel sideways, so their forward component is ~0.
        // Use the full horizontal stride for them; keep the original rule otherwise.
        bool strafing = locomotionState == StrafeLeftState || locomotionState == StrafeRightState;
        float stride = strafing ? rootDelta.magnitude : Mathf.Abs(Vector3.Dot(rootDelta, transform.forward));
        // [Strafe] Cross-fading between perpendicular clips (walk <-> strafe) blends two strides
        // and briefly shortens the step, which felt like a hitch on diagonals. Hold the speed
        // through fades between moving states.
        float frameTime = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        float strideSpeed = stride / frameTime;
        bool movingState = strafing || locomotionState == WalkState || locomotionState == BackwardWalkState;
        if (!airborne && movingState && hasMovementInput && animator.IsInTransition(0))
            strideSpeed = Mathf.Max(strideSpeed, lastStrideSpeed);
        lastStrideSpeed = strideSpeed;
        stride = strideSpeed * frameTime;
        Vector3 displacement = airborne ? airVelocity * physicsDt : strideDirection * stride;
        if (Cursor.lockState != CursorLockMode.Locked) displacement = Vector3.zero;
        Vector3 before = transform.position;
        CollisionFlags collisions = motor.Move(displacement + Vector3.up * verticalSpeed * physicsDt);
        if ((collisions & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
        if ((collisions & CollisionFlags.Below) != 0 && verticalSpeed <= 0f)
        {
            verticalSpeed = -2f;
            airborne = false;
            motor.stepOffset = 0.25f;
            lastGroundedTime = Time.unscaledTime;
        }
        Vector3 moved = transform.position - before;
        moved.y = 0f;
        // Absolute speed, not requested/actual distance ratio: walking advances the
        // world less than sprinting, and braking slows bullets progressively too.
        float horizontalSpeed = moved.magnitude / Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        worldMotionSpeed = Mathf.Lerp(worldMotionSpeed, horizontalSpeed,
            1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.12f));
        worldTime.ReportPlayerActivity(airborne ? (hasMovementInput ? 1f : 0f) :
            Mathf.Clamp01(worldMotionSpeed / sprintReferenceSpeed));
        // Intentionally ignore deltaRotation: mouse yaw owns facing direction.
    }

    private void UpdateAttack()
    {
        // [Punch] Ease the punch speed boost in and out.
        punchBoostWeight = Mathf.MoveTowards(punchBoostWeight, attacking ? 1f : 0f,
            Time.unscaledDeltaTime / PunchLayerFadeTime);
        // [Punch] The punch layer is only switched on while a punch is playing.
        if (punchLayer >= 0)
        {
            punchLayerWeight = Mathf.MoveTowards(punchLayerWeight, attacking ? 1f : 0f,
                Time.unscaledDeltaTime / PunchLayerFadeTime);
            animator.SetLayerWeight(punchLayer, punchLayerWeight);
        }
        if (!attacking) return;
        attackElapsed += Time.unscaledDeltaTime;
        if (MeleeProgress >= meleeHitPoint && !meleeHitChecked)
        {
            meleeHitChecked = true;
            RaycastHit closest = default;
            bool found = false;
            foreach (RaycastHit hit in Physics.SphereCastAll(playerCamera.transform.position, 0.22f,
                         playerCamera.transform.forward, 1.7f, Physics.DefaultRaycastLayers,
                         QueryTriggerInteraction.Ignore))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                if (found && hit.distance >= closest.distance) continue;
                closest = hit;
                found = true;
            }
            if (found)
                closest.collider.GetComponentInParent<SuperhotHealth>()?.ApplyDamage(1, GetComponent<SuperhotHealth>(), closest.point, playerCamera.transform.forward);
        }
        if (MeleeProgress < 1f) return;
        attacking = false;
    }

    public void EndCombat()
    {
        combatEnded = true;
        strideDirection = Vector3.zero;
        movementAmount = 0f;
        airVelocity = Vector3.zero;
        if (animator != null) animator.speed = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void UpdateLocomotion(bool shouldWalk)
    {
        if (!hasLocomotion || animator == null) return;
        animator.SetFloat(WalkPlaybackSpeed, walkPlaybackRate * movementAmount * MoveBoost * SprintBoost);
        animator.SetFloat(SprintBlend, Mathf.SmoothStep(0f, 1f, sprintBlend));
        walking = shouldWalk;
        int desired = airborne ? JumpState : shouldWalk ? WalkDirectionState() : IdleState;
        if (desired == locomotionState) return;
        locomotionState = desired;
        animator.CrossFadeInFixedTime(desired, desired == JumpState ? 0.08f : animationBlendDuration, 0);
    }

    // [Strafe] Choose the walk clip that matches the travel direction.
    private int WalkDirectionState()
    {
        if (directionalPose.Backwards) return BackwardWalkState;
        if (hasStrafe && directionalPose.Strafe > 0) return StrafeRightState;
        if (hasStrafe && directionalPose.Strafe < 0) return StrafeLeftState;
        return WalkState;
    }

    private void LateUpdate()
    {
        if (!initialized || !playing) return;
        directionalPose?.Apply(airborne ? 0.3f : 1f);
        playerCamera.transform.SetPositionAndRotation(transform.TransformPoint(eyeOffset),
            transform.rotation * Quaternion.Euler(pitch, 0f, 0f));
        // [Punch] Bring the animated punching arms into the first-person view.
        if (punchLayer >= 0 && punchLayerWeight > 0f)
            meleeGrip?.ApplyAnimatedArmsToView(playerCamera.transform, transform, punchLayerWeight);
        if (attacking && animator != null && (pistol == null || !pistol.isActiveAndEnabled || !pistol.HasWeapon) && punchLayer < 0)
            meleeGrip?.ApplyPunch(playerCamera.transform, MeleeProgress);
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && initialized)
        {
            strideDirection = Vector3.zero;
            movementAmount = 0f;
            hasMovementInput = false;
            sprintBlend = 0f;
            airVelocity = Vector3.zero;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void OnDisable()
    {
        if (!initialized) return;
        meleeGrip?.RestoreArmAnchors();
        if (worldTime != null && worldTime.isActiveAndEnabled) worldTime.SetGameplayPaused(false);
        if (playerCamera != null)
        {
            playerCamera.nearClipPlane = originalNearClip;
            playerCamera.transform.SetPositionAndRotation(cameraStart, cameraStartRotation);
        }
        if (animator != null)
        {
            animator.speed = originalAnimatorSpeed;
            animator.applyRootMotion = originalRootMotion;
            animator.updateMode = originalAnimatorUpdateMode;
            animator.cullingMode = originalAnimatorCullingMode;
            animator.enabled = animatorWasEnabled;
        }
        if (motor != null) { motor.enabled = false; Destroy(motor); }
        for (int i = 0; i < modelColliders.Length; i++)
            if (modelColliders[i] != null) modelColliders[i].enabled = colliderStates[i];
        for (int i = 0; i < bodyRenderers.Length; i++)
            if (bodyRenderers[i] != null) bodyRenderers[i].updateWhenOffscreen = originalOffscreenUpdates[i];
        Cursor.lockState = originalCursorLock;
        Cursor.visible = originalCursorVisible;
        initialized = false;
    }
}
