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
    [Header("Animation")]
    [SerializeField, Min(0.01f)] private float animationBlendDuration = 0.15f;
    [Tooltip("Changes the footstep cadence and the distance travelled together.")]
    [SerializeField, Range(0.5f, 1.5f)] private float walkPlaybackRate = 1f;

    private CharacterController motor;
    private Animator animator;
    private SuperhotPistol pistol;
    private bool animatorWasEnabled;
    private bool originalRootMotion;
    private float originalAnimatorSpeed;
    private AnimatorUpdateMode originalAnimatorUpdateMode;
    private AnimatorCullingMode originalAnimatorCullingMode;
    private bool hasLocomotion;
    private bool walking;
    private bool attacking;
    private bool meleeHitChecked;
    private bool hasAttack;
    private static readonly int AttackState = Animator.StringToHash("Base Layer.Attack");
    private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
    private static readonly int WalkState = Animator.StringToHash("Base Layer.Walk");
    private static readonly int WalkPlaybackSpeed = Animator.StringToHash("WalkPlaybackSpeed");
    private Collider[] modelColliders;
    private bool[] colliderStates;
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

    public bool IsCameraReady => initialized && playing && !combatEnded &&
        playerCamera != null && playerCamera.isActiveAndEnabled;
    public Camera PlayerCamera => playerCamera;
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
            hasAttack = animator.HasState(0, AttackState);
            if (hasLocomotion)
            {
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

        initialized = true;
        playerCamera.nearClipPlane = 0.05f;
        worldTime.SetGameplayPaused(true);
        LockCursor();
    }

    private void Update()
    {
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
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) LockCursor();
            worldTime.ReportPlayerActivity(attacking ? 1f : 0f);
            UpdateLocomotion(false);
            return;
        }

        Vector2 look = mouse == null ? Vector2.zero : mouse.delta.ReadValue() * mouseSensitivity;
        bool leftClick = mouse != null && mouse.leftButton.wasPressedThisFrame;
        bool armed = pistol != null && pistol.isActiveAndEnabled;
        if (leftClick && armed && !attacking) pistol.RequestFire();
        bool meleeRequested = keyboard != null && keyboard.fKey.wasPressedThisFrame;
        if ((meleeRequested || (leftClick && !armed)) && !attacking && hasAttack)
        {
            attacking = true;
            meleeHitChecked = false;
            animator.CrossFadeInFixedTime(AttackState, 0.08f, 0, 0f);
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
        if (input.sqrMagnitude > 0.001f && !attacking)
            strideDirection = (transform.right * input.x + transform.forward * input.y).normalized;
        UpdateLocomotion(!attacking && input.sqrMagnitude > 0.001f);
        worldTime.ReportPlayerActivity(attacking ? 1f : Mathf.Clamp01(look.magnitude / 5f));
    }

    // Unity calls this after evaluating the pose. Use that same frame's authored
    // stride, rather than moving independently at a guessed metres-per-second speed.
    private void OnAnimatorMove()
    {
        if (!initialized || !playing || combatEnded || motor == null || animator == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (motor.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += Physics.gravity.y * dt;
        Vector3 rootDelta = animator.deltaPosition;
        rootDelta.y = 0f;
        Vector3 displacement = !attacking && Cursor.lockState == CursorLockMode.Locked
            ? strideDirection * Mathf.Max(0f, Vector3.Dot(rootDelta, transform.forward)) : Vector3.zero;
        Vector3 before = transform.position;
        CollisionFlags collisions = motor.Move(displacement + Vector3.up * verticalSpeed * dt);
        if ((collisions & CollisionFlags.Below) != 0) verticalSpeed = -2f;
        Vector3 moved = transform.position - before;
        moved.y = 0f;
        // Report actual travel, so a wall does not count as full-speed movement.
        if (displacement.sqrMagnitude > 0.00000001f)
            worldTime.ReportPlayerActivity(Mathf.Clamp01(moved.magnitude / displacement.magnitude));
        // Intentionally ignore deltaRotation: mouse yaw owns facing direction.
    }

    private void UpdateAttack()
    {
        if (!attacking || animator == null || animator.IsInTransition(0)) return;
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.fullPathHash == AttackState && state.normalizedTime >= 0.35f && !meleeHitChecked)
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
                closest.collider.GetComponentInParent<SuperhotHealth>()?.ApplyDamage(1, GetComponent<SuperhotHealth>());
        }
        if (state.fullPathHash != AttackState || state.normalizedTime < 1f) return;
        attacking = false;
        animator.CrossFadeInFixedTime(walking ? WalkState : IdleState,
            animationBlendDuration, 0);
    }

    public void EndCombat()
    {
        combatEnded = true;
        strideDirection = Vector3.zero;
        if (animator != null) animator.speed = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void UpdateLocomotion(bool shouldWalk)
    {
        if (!hasLocomotion || animator == null) return;
        animator.SetFloat(WalkPlaybackSpeed, walkPlaybackRate);
        if (attacking)
        {
            walking = shouldWalk;
            return;
        }
        if (walking == shouldWalk) return;
        walking = shouldWalk;
        animator.CrossFadeInFixedTime(walking ? WalkState : IdleState,
            animationBlendDuration, 0);
    }

    private void LateUpdate()
    {
        if (!initialized || !playing) return;
        playerCamera.transform.SetPositionAndRotation(transform.TransformPoint(eyeOffset),
            transform.rotation * Quaternion.Euler(pitch, 0f, 0f));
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
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void OnDisable()
    {
        if (!initialized) return;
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
        Cursor.lockState = originalCursorLock;
        Cursor.visible = originalCursorVisible;
        initialized = false;
    }
}
