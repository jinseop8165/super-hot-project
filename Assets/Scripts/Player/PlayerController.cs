using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 1인칭 기본 조작: 이동 / 마우스 시점 / 점프 / 달리기 + 카메라 FOV 연동.
/// 애니메이션은 아직 연결하지 않고, Animator에서 쓸 값(Speed01, IsGrounded 등)만 공개해 둔다.
/// Unity 6 Project-wide Input Actions (Assets/InputSystem_Actions)의 Player 맵을 그대로 사용.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Y Bot 자식으로 만든 빈 오브젝트 (눈 높이). 상하 회전(pitch) 담당")]
    [SerializeField] private Transform cameraPivot;
    [Tooltip("비워두면 Camera.main 사용")]
    [SerializeField] private Camera playerCamera;

    [Header("Move")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float sprintSpeed = 7f;
    [SerializeField] private float acceleration = 15f;   // 가속/감속 속도
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float minPitch = -85f;
    [SerializeField] private float maxPitch = 85f;

    [Header("FOV")]
    [SerializeField] private float baseFov = 75f;
    [SerializeField] private float sprintFov = 85f;
    [SerializeField] private float fovLerpSpeed = 8f;

    [Header("Time")]
    [Tooltip("SUPERHOT식 시간 감속(Time.timeScale)을 넣어도 플레이어는 정상 속도로 움직이게 함")]
    [SerializeField] private bool useUnscaledTime = true;

    private CharacterController cc;
    private InputAction moveAction, lookAction, jumpAction, sprintAction;

    private Vector3 horizontalVelocity;
    private float verticalVelocity;
    private float pitch;

    // ===== 애니메이션/다른 시스템에서 읽을 값 =====
    public Vector2 MoveInput { get; private set; }       // -1~1 입력 (블렌드트리 X/Y용)
    public float Speed01 { get; private set; }           // 0(정지)~1(최대 달리기)
    public bool IsGrounded => cc.isGrounded;
    public bool IsSprinting { get; private set; }
    public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;

    private void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (playerCamera == null) playerCamera = Camera.main;

        // InputSystem_Actions의 Player 맵 액션 이름 그대로
        moveAction   = InputSystem.actions.FindAction("Player/Move");
        lookAction   = InputSystem.actions.FindAction("Player/Look");
        jumpAction   = InputSystem.actions.FindAction("Player/Jump");
        sprintAction = InputSystem.actions.FindAction("Player/Sprint");

        if (playerCamera != null) playerCamera.fieldOfView = baseFov;
    }

    private void OnEnable()  => LockCursor(true);
    private void OnDisable() => LockCursor(false);

    private void Update()
    {
        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

        HandleCursor();
        if (Cursor.lockState == CursorLockMode.Locked) Look();
        Move(dt);
        UpdateFov(dt);
    }

    private void Look()
    {
        // 마우스 delta는 이미 "프레임당 이동량"이라 dt를 곱하지 않음
        Vector2 delta = lookAction.ReadValue<Vector2>() * mouseSensitivity;

        transform.Rotate(0f, delta.x, 0f);                      // 좌우: 몸 전체
        pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f); // 상하: 카메라만
    }

    private void Move(float dt)
    {
        MoveInput = moveAction.ReadValue<Vector2>();
        IsSprinting = sprintAction.IsPressed() && MoveInput.y > 0.1f;

        float targetSpeed = IsSprinting ? sprintSpeed : walkSpeed;
        Vector3 wishDir = transform.right * MoveInput.x + transform.forward * MoveInput.y;
        wishDir = Vector3.ClampMagnitude(wishDir, 1f);

        horizontalVelocity = Vector3.MoveTowards(
            horizontalVelocity, wishDir * targetSpeed, acceleration * dt);

        // 중력 & 점프
        if (cc.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f; // 바닥에 붙여두기

        if (jumpAction.WasPressedThisFrame() && cc.isGrounded)
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity += gravity * dt;

        cc.Move(Velocity * dt);

        Speed01 = horizontalVelocity.magnitude / sprintSpeed;
    }

    private void UpdateFov(float dt)
    {
        if (playerCamera == null) return;

        bool actuallySprinting = IsSprinting && horizontalVelocity.magnitude > walkSpeed * 0.9f;
        float targetFov = actuallySprinting ? sprintFov : baseFov;

        // 프레임레이트와 무관한 부드러운 보간
        float t = 1f - Mathf.Exp(-fovLerpSpeed * dt);
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, t);
    }

    private void HandleCursor()
    {
        // ESC: 커서 풀기 / 클릭: 다시 잠금 (에디터 테스트용)
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            LockCursor(false);
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame
                 && Cursor.lockState != CursorLockMode.Locked)
            LockCursor(true);
    }

    private static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
