using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// SUPERHOT prototype clock: the world nearly stops until the player moves.
/// For now WASD / arrow keys simulate movement; later call ReportPlayerActivity
/// from the real player controller and disable keyboardPreview in Inspector.
/// </summary>
[DisallowMultipleComponent]
public sealed class SuperhotTimeController : MonoBehaviour
{
    public static SuperhotTimeController Instance { get; private set; }

    [Header("World Time")]
    [SerializeField, Range(0.01f, 1f)] private float stoppedTimeScale = 0.03f;
    [SerializeField, Range(0.01f, 1f)] private float movingTimeScale = 1f;
    [SerializeField, Min(0.01f)] private float speedUpPerSecond = 6f;
    [SerializeField, Min(0.01f)] private float slowDownPerSecond = 4f;

    [Header("Temporary Test Controls")]
    [Tooltip("WASD/arrow keys control world time until the real player exists.")]
    [SerializeField] private bool keyboardPreview = true;
    [SerializeField] private bool showDebugOverlay = true;

    private float originalTimeScale;
    private float originalFixedDeltaTime;
    private float reportedPlayerActivity;
    private bool initialized;
    private float currentActivity;
    private bool gameplayPaused;

    public float CurrentTimeScale => Time.timeScale;
    public float CurrentActivity => currentActivity;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("Only one SuperhotTimeController may exist in a Scene.", this);
            enabled = false;
            return;
        }

        Instance = this;
        originalTimeScale = Time.timeScale;
        originalFixedDeltaTime = Time.fixedDeltaTime;
        initialized = true;
    }

    private void Start()
    {
        if (initialized && !gameplayPaused)
            ApplyTimeScale(stoppedTimeScale);
    }

    private void Update()
    {
        if (!initialized)
            return;

        if (gameplayPaused)
        {
            Time.timeScale = 0f;
            currentActivity = reportedPlayerActivity = 0f;
            return;
        }

        float previewActivity = keyboardPreview ? ReadPreviewKeys() : 0f;
        currentActivity = Mathf.Clamp01(Mathf.Max(previewActivity, reportedPlayerActivity));
        reportedPlayerActivity = 0f; // Real player must report its movement each frame.

        float target = Mathf.Lerp(stoppedTimeScale, movingTimeScale, currentActivity);
        float rate = target > Time.timeScale ? speedUpPerSecond : slowDownPerSecond;
        float next = Mathf.MoveTowards(Time.timeScale, target, rate * Time.unscaledDeltaTime);
        ApplyTimeScale(next);
    }

    /// <summary>
    /// Report a normalized movement magnitude (0 = idle, 1 = full movement).
    /// Call from the player controller's Update() every frame, with 0 when idle.
    /// </summary>
    public void ReportPlayerActivity(float movementMagnitude)
    {
        reportedPlayerActivity = Mathf.Max(reportedPlayerActivity, Mathf.Clamp01(movementMagnitude));
    }

    public void SetGameplayPaused(bool paused)
    {
        gameplayPaused = paused;
        currentActivity = reportedPlayerActivity = 0f;
        if (!initialized) return;
        if (paused) Time.timeScale = 0f;
        else ApplyTimeScale(stoppedTimeScale);
    }

    private float ReadPreviewKeys()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return 0f;

        bool held = keyboard.wKey.isPressed || keyboard.aKey.isPressed ||
                    keyboard.sKey.isPressed || keyboard.dKey.isPressed ||
                    keyboard.upArrowKey.isPressed || keyboard.downArrowKey.isPressed ||
                    keyboard.leftArrowKey.isPressed || keyboard.rightArrowKey.isPressed;
        return held ? 1f : 0f;
#elif ENABLE_LEGACY_INPUT_MANAGER
        bool held = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) ||
                    Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D) ||
                    Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) ||
                    Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow);
        return held ? 1f : 0f;
#else
        return 0f;
#endif
    }

    private void ApplyTimeScale(float value)
    {
        // Keep physics updates responsive in real time while the simulated
        // amount of game time per physics step gets smaller.
        float clamped = Mathf.Clamp(value, 0.01f, 1f);
        Time.timeScale = clamped;
        Time.fixedDeltaTime = originalFixedDeltaTime * clamped;
    }

    private void OnDisable()
    {
        if (Instance != this || !initialized)
            return;

        Time.timeScale = originalTimeScale;
        Time.fixedDeltaTime = originalFixedDeltaTime;
        Instance = null;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnGUI()
    {
        if (!showDebugOverlay || !Application.isPlaying || !initialized || SuperhotIntroSequence.GameplayCovered)
            return;

        GUI.Box(new Rect(12, 12, 272, 79), "SUPERHOT - Time System");
        GUI.Label(new Rect(24, 37, 244, 22),
            "World Time: " + Time.timeScale.ToString("0.00") + "x" +
            (currentActivity > 0.01f ? "  MOVING" : "  IDLE"));
        GUI.Label(new Rect(24, 59, 244, 22),
            keyboardPreview ? "Hold WASD / Arrow keys to move time" : "Controlled by player movement");
    }
}
