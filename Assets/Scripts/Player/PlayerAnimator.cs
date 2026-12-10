using UnityEngine;

/// <summary>
/// PlayerController의 이동 값을 Animator 파라미터로 넘겨준다.
/// Animator에 필요한 파라미터:
///   Float   "Speed"      (0 = 정지, 1 = 최대 달리기)
///   Bool    "IsGrounded" (땅에 닿아 있는지)
///   Trigger "Jump"       (점프한 순간)
/// </summary>
[DefaultExecutionOrder(100)] // PlayerController가 이동을 끝낸 뒤에 실행되도록
[RequireComponent(typeof(PlayerController))]
public class PlayerAnimator : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [Tooltip("Speed 값이 바뀔 때 부드럽게 따라가는 시간 (초)")]
    [SerializeField] private float dampTime = 0.1f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int JumpHash = Animator.StringToHash("Jump");

    private PlayerController controller;
    private bool wasGrounded = true;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    private void Update()
    {
        if (animator == null) return;

        bool grounded = controller.IsGrounded;

        animator.SetFloat(SpeedHash, controller.Speed01, dampTime, Time.unscaledDeltaTime);
        animator.SetBool(IsGroundedHash, grounded);

        // 땅에 있다가 위로 튀어오른 순간 = 점프
        if (wasGrounded && !grounded && controller.Velocity.y > 0f)
            animator.SetTrigger(JumpHash);

        wasGrounded = grounded;
    }
}
