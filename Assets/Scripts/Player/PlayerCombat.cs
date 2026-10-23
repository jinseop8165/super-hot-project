using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 맨손 상태에서 좌클릭(Player/Attack)으로 왼손/오른손 펀치를 번갈아 낸다.
/// Animator에 필요한 파라미터:
///   Trigger "PunchLeft"
///   Trigger "PunchRight"
/// 나중에 무기를 들면 HasWeapon = true 로 바꿔 펀치를 막으면 된다.
/// </summary>
[DefaultExecutionOrder(100)]
public class PlayerCombat : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [Tooltip("펀치 사이 최소 간격 (초)")]
    [SerializeField] private float punchCooldown = 0.35f;
    [Tooltip("첫 펀치를 왼손으로 시작할지")]
    [SerializeField] private bool startWithLeft = true;
    [Tooltip("SUPERHOT식 시간 감속 중에도 정상 속도로 입력 받기")]
    [SerializeField] private bool useUnscaledTime = true;

    private static readonly int PunchLeftHash = Animator.StringToHash("PunchLeft");
    private static readonly int PunchRightHash = Animator.StringToHash("PunchRight");

    private InputAction attackAction;
    private float nextPunchTime;
    private bool nextIsLeft;

    /// <summary>무기를 들고 있으면 true (펀치 비활성)</summary>
    public bool HasWeapon { get; set; }

    /// <summary>펀치가 나간 순간 호출. 인자: 왼손이면 true. 나중에 타격 판정 연결용.</summary>
    public event Action<bool> Punched;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        attackAction = InputSystem.actions.FindAction("Player/Attack");
        nextIsLeft = startWithLeft;
    }

    private void Update()
    {
        if (HasWeapon || animator == null || attackAction == null) return;
        if (Cursor.lockState != CursorLockMode.Locked) return; // 커서 풀린 상태에선 무시

        float now = useUnscaledTime ? Time.unscaledTime : Time.time;

        if (attackAction.WasPressedThisFrame() && now >= nextPunchTime)
        {
            Punch(nextIsLeft);
            nextIsLeft = !nextIsLeft;
            nextPunchTime = now + punchCooldown;
        }
    }

    private void Punch(bool left)
    {
        // 반대 손 트리거가 남아 있으면 지워서 꼬이지 않게
        animator.ResetTrigger(left ? PunchRightHash : PunchLeftHash);
        animator.SetTrigger(left ? PunchLeftHash : PunchRightHash);

        Punched?.Invoke(left);
    }
}
