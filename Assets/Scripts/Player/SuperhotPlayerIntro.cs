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
    [SerializeField, Min(0.1f)] private float startTextDuration = 1f;
    [SerializeField] private float fallbackEyeHeight = 1.65f;
    [Tooltip("Place the camera in front of the face while keeping the body and arms visible.")]
    [SerializeField, Range(0.05f, 0.3f)] private float eyeForwardOffset = 0.22f;
    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float moveSpeed = 4f;
    [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.12f;

    private CharacterController motor;
    private Animator animator;
    private bool animatorWasEnabled;
    private Collider[] modelColliders;
    private bool[] colliderStates;
    private Vector3 eyeOffset;
    private Vector3 cameraStart;
    private Quaternion cameraStartRotation;
    private float originalNearClip;
    private float elapsed;
    private float startTextRemaining;
    private float pitch;
    private float verticalSpeed;
    private bool playing;
    private bool initialized;
    private CursorLockMode originalCursorLock;
    private bool originalCursorVisible;
    private GUIStyle startStyle;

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
        eyeOffset = Vector3.up * fallbackEyeHeight;
        if (animator != null)
        {
            animatorWasEnabled = animator.enabled;
            if (animator.isHuman)
            {
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (head != null)
                {
                    eyeOffset = transform.InverseTransformPoint(head.position);
                    eyeOffset.y += 0.08f;
                }
            }
            // Freeze the model; locomotion animation can be added separately.
            animator.enabled = false;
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
        if (!initialized) return;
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
                startTextRemaining = startTextDuration;
                worldTime.SetGameplayPaused(false);
            }
            return;
        }

        startTextRemaining = Mathf.Max(0f, startTextRemaining - Time.unscaledDeltaTime);
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) LockCursor();
            worldTime.ReportPlayerActivity(0f);
            return;
        }

        Vector2 look = mouse == null ? Vector2.zero : mouse.delta.ReadValue() * mouseSensitivity;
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
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (motor.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += Physics.gravity.y * dt;
        Vector3 before = transform.position;
        Vector3 velocity = (transform.right * input.x + transform.forward * input.y) * moveSpeed;
        CollisionFlags collisions = motor.Move((velocity + Vector3.up * verticalSpeed) * dt);
        if ((collisions & CollisionFlags.Below) != 0) verticalSpeed = -2f;
        Vector3 moved = transform.position - before;
        moved.y = 0f;
        float movement = moved.magnitude / Mathf.Max(0.0001f, moveSpeed * dt);
        worldTime.ReportPlayerActivity(Mathf.Max(movement, Mathf.Clamp01(look.magnitude / 5f)));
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
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void OnGUI()
    {
        if (!playing || startTextRemaining <= 0f) return;
        if (startStyle == null)
        {
            startStyle = new GUIStyle(GUI.skin.label);
            startStyle.alignment = TextAnchor.MiddleCenter;
            startStyle.fontStyle = FontStyle.Bold;
            startStyle.normal.textColor = Color.red;
        }
        startStyle.fontSize = Mathf.RoundToInt(Screen.height * 0.09f);
        GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), "START", startStyle);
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
        if (animator != null) animator.enabled = animatorWasEnabled;
        if (motor != null) { motor.enabled = false; Destroy(motor); }
        for (int i = 0; i < modelColliders.Length; i++)
            if (modelColliders[i] != null) modelColliders[i].enabled = colliderStates[i];
        Cursor.lockState = originalCursorLock;
        Cursor.visible = originalCursorVisible;
        initialized = false;
    }
}
