using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class SuperhotIntroSequence : MonoBehaviour
{
    [Header("Game Scene")]
    [SerializeField] private string gameplaySceneName = "GameMapScene";

    [Header("Typography")]
    [SerializeField] private Font customFont;
    [SerializeField] private Font koreanFont;

    [Header("Timing")]
    [SerializeField] [Min(.1f)] private float minimumLoadingDuration = 2.2f;
    [SerializeField] [Min(.2f)] private float titleInterval = .53f;
    [SerializeField] private float transitionDuration = 1.0f;

    [Header("Smooth Title Transitions (No Overlap)")]
    [SerializeField, Range(.04f, .2f)] private float titleCrossfadeDuration = .10f;
    [SerializeField, Range(0f, 0.5f)] private float titleGapDuration = .055f;

    [Header("Gameplay Camera Handoff")]
    [SerializeField, Min(1f)] private float cameraArrivalTimeout = 12.0f;

    [SerializeField] private IntroCrtDisplay crtDisplay;

    private enum IntroPhase
    {
        Waiting,
        TextSequence,
        Loading,
        Switching,
        Reveal,
        Error,
        Finished
    }

    internal static bool GameplayCovered { get; private set; }

    private IntroPhase phase = IntroPhase.Waiting;
    private Font activeFont;
    private Font activeKoreanFont;
    private bool createdFont;
    private bool createdKoreanFont;
    private Camera introCamera;
    private SuperhotPlayerIntro gameplayPlayer;
    private CanvasGroup blackTransitionOverlay;

    private string centerText = string.Empty;
    private float centerAlpha;
    private float loadProgress;
    private float blackOverlayAlpha;
    private float elapsedWaiting;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        activeFont = GetFont();
        activeKoreanFont = GetKoreanFont();
        introCamera = GetComponentInChildren<Camera>(true);
        crtDisplay.Initialize(activeFont, activeKoreanFont);
    }

    private void Start()
    {
        StartCoroutine(PlaySequence());
    }

    private void Update()
    {
        if (blackTransitionOverlay != null)
        {
            blackTransitionOverlay.alpha = blackOverlayAlpha;
        }

        if (phase == IntroPhase.Waiting)
        {
            elapsedWaiting += Time.unscaledDeltaTime;
        }
    }

    private void LateUpdate()
    {
        bool waiting = phase == IntroPhase.Waiting;
        bool loading = phase == IntroPhase.Loading;
        bool error = phase == IntroPhase.Error;
        bool visible = phase != IntroPhase.Reveal && phase != IntroPhase.Finished;
        float pulse = .91f + .09f * Mathf.Sin(elapsedWaiting * 2.1f);
        string supporting = waiting ? "아무 키나 누르면 게임이 시작됩니다" :
            loading ? $"{Mathf.FloorToInt(loadProgress * 100f)}%" :
            error ? "씬 전환에 실패했습니다. Console을 확인하세요." : string.Empty;
        crtDisplay.Present(visible, waiting ? "PRESS ANY KEY" : loading ? "LOADING" : centerText,
            waiting ? 49 : loading ? 40 : currentFontSize,
            loading ? .61f : waiting || error ? .562f : .5f,
            waiting ? pulse : loading ? 1f : centerAlpha, supporting, loading ? loadProgress : -1f,
            blackOverlayAlpha);
    }

    private IEnumerator PlaySequence()
    {
        phase = IntroPhase.Waiting;
        while (!IsAnyStartKeyPressed())
        {
            yield return null;
        }
        yield return PlayAfterStart();
    }

    private IEnumerator PlayAfterStart()
    {
        if (string.IsNullOrWhiteSpace(gameplaySceneName) ||
            !Application.CanStreamedLevelBeLoaded(gameplaySceneName))
        {
            ShowLoadError("The gameplay scene is missing from the build scene list.");
            yield break;
        }

        phase = IntroPhase.Loading;
        loadProgress = 0f;
        AsyncOperation load = SceneManager.LoadSceneAsync(gameplaySceneName, LoadSceneMode.Single);
        if (load == null)
        {
            ShowLoadError("Could not begin loading the gameplay scene.");
            yield break;
        }

        GameplayCovered = true;
        SceneManager.sceneLoaded += PrepareLoadedGameplayScene;
        if (introCamera != null && introCamera.TryGetComponent(out AudioListener introListener))
            introListener.enabled = false;
        // Keep the persistent CRT opaque while the map loads and its camera moves into position.
        yield return null;
        float speed = 1f / Mathf.Max(.1f, minimumLoadingDuration);
        while (!load.isDone)
        {
            AdvanceLoading(.85f * Mathf.Clamp01(load.progress / .9f), speed);
            yield return null;
        }

        float cameraDeadline = Time.unscaledTime + cameraArrivalTimeout;
        Camera playerCamera = null;
        while (Time.unscaledTime < cameraDeadline)
        {
            if (gameplayPlayer == null)
            {
                GameObject player = FindPlayerObject();
                if (player != null)
                {
                    gameplayPlayer = player.GetComponent<SuperhotPlayerIntro>();
                    if (gameplayPlayer != null) gameplayPlayer.InputBlockedByIntro = true;
                }
            }

            if (gameplayPlayer != null && gameplayPlayer.IsCameraReady)
            {
                playerCamera = FindActiveGameplayCamera();
                if (playerCamera != null) break;
            }

            float cameraProgress = gameplayPlayer == null ? 0f : gameplayPlayer.CameraArrivalProgress;
            AdvanceLoading(.85f + .14f * cameraProgress, speed);
            yield return null;
        }

        if (playerCamera == null)
        {
            ShowLoadError("The player camera or movement controller did not become ready in time.");
            yield break;
        }

        while (loadProgress < 1f)
        {
            AdvanceLoading(1f, speed);
            yield return null;
        }
        yield return new WaitForSecondsRealtime(.19f);

        phase = IntroPhase.TextSequence;
        yield return ShowTitlesSmoothly();
        yield return FadeToBlack(.27f);
        yield return RevealGameplay(playerCamera);
    }

    private void AdvanceLoading(float target, float speed)
    {
        loadProgress = Mathf.MoveTowards(loadProgress, Mathf.Max(loadProgress, target),
            Time.unscaledDeltaTime * speed);
    }

    private struct TitleCard
    {
        public readonly string Text;
        public readonly float Duration;
        public readonly int FontSize;

        public TitleCard(string text, float duration, int fontSize)
        {
            Text = text;
            Duration = duration;
            FontSize = fontSize;
        }
    }

    private IEnumerator ShowTitlesSmoothly()
    {
        TitleCard[] cards =
        {
            new TitleCard("SUPERHOT", titleInterval, 86),
            new TitleCard("MISSION", titleInterval, 86),
            new TitleCard("START", titleInterval + .13f, 94)
        };

        float fadeDuration = Mathf.Max(0.01f, titleCrossfadeDuration);

        for (int i = 0; i < cards.Length; i++)
        {
            centerText = cards[i].Text;
            currentFontSize = cards[i].FontSize;
            centerAlpha = 0f;

            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeDuration);
                centerAlpha = Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }

            centerAlpha = 1f;
            float holdDuration = Mathf.Max(0f, cards[i].Duration - 2f * fadeDuration);
            if (holdDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(holdDuration);
            }

            elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeDuration);
                centerAlpha = 1f - Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }

            centerAlpha = 0f;
            centerText = string.Empty;

            if (i < cards.Length - 1 && titleGapDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(titleGapDuration);
            }
        }
    }

    private IEnumerator FadeToBlack(float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            blackOverlayAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        blackOverlayAlpha = 1f;
    }

    private IEnumerator RevealGameplay(Camera playerCamera)
    {
        phase = IntroPhase.Switching;
        CreateBlackTransitionOverlay();
        // Only the camera assigned to Y Bot may render the gameplay display.
        UseAssignedGameplayCameraOnly(playerCamera);

        // The persistent fullscreen overlay remains black during this switch.
        yield return null;
        if (introCamera != null)
        {
            introCamera.enabled = false;
        }

        yield return null;

        phase = IntroPhase.Reveal;
        float elapsed = 0f;

        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(
                elapsed / Mathf.Max(transitionDuration, 0.01f));
            blackOverlayAlpha = 1f - Mathf.SmoothStep(0f, 1f, progress);
            yield return null;
        }

        blackOverlayAlpha = 0f;
        phase = IntroPhase.Finished;
        ReleasePlayerInput();
        Destroy(gameObject);
    }

    private void CreateBlackTransitionOverlay()
    {
        if (blackTransitionOverlay != null)
        {
            return;
        }

        GameObject canvasObject = new GameObject(
            "Intro_BlackTransitionCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = short.MaxValue;

        blackTransitionOverlay = canvasObject.GetComponent<CanvasGroup>();
        blackTransitionOverlay.alpha = 1f;
        blackTransitionOverlay.interactable = false;
        blackTransitionOverlay.blocksRaycasts = false;

        GameObject background = new GameObject(
            "BlackBackground", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(canvasObject.transform, false);

        RectTransform rect = background.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = background.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
    }

    private void PrepareLoadedGameplayScene(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != gameplaySceneName) return;
        SceneManager.sceneLoaded -= PrepareLoadedGameplayScene;
        Camera playerCamera = FindAssignedPlayerCamera();
        if (playerCamera != null) UseAssignedGameplayCameraOnly(playerCamera);
    }

    private static void UseAssignedGameplayCameraOnly(Camera playerCamera)
    {
        Scene gameScene = SceneManager.GetActiveScene();
        Camera[] allCameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);

        foreach (Camera camera in allCameras)
        {
            if (camera == null || camera == playerCamera ||
                camera.gameObject.scene != gameScene ||
                camera.targetTexture != null ||
                camera.targetDisplay != playerCamera.targetDisplay)
            {
                continue;
            }

            if (camera.isActiveAndEnabled)
            {
                Debug.Log("[SUPERHOT Camera Handoff] Disabled unused gameplay camera: " +
                    camera.name, camera);
                camera.enabled = false;
            if (camera.TryGetComponent(out AudioListener listener)) listener.enabled = false;
            }

            if (camera.CompareTag("MainCamera"))
            {
                camera.tag = "Untagged";
            }
        }

        playerCamera.tag = "MainCamera";

        GameObject player = FindPlayerObject();
        if (player != null)
        {
            float relativeHeight = playerCamera.transform.position.y -
                player.transform.position.y;
            Debug.Log(string.Format(
                "[SUPERHOT Camera Handoff] YBot={0}, Camera={1}, HeightAboveRoot={2:F2}m, " +
                "CameraPosition={3}",
                player.transform.position, playerCamera.name, relativeHeight,
                playerCamera.transform.position), playerCamera);

            if (relativeHeight < 1.0f)
            {
                Debug.LogWarning(
                    "[SUPERHOT Camera Handoff] The actual assigned camera is below " +
                    "1m relative to YBot. Inspect the player eye offset/Animator; " +
                    "this is not caused by another camera rendering.", playerCamera);
            }
        }
    }

    private Camera FindActiveGameplayCamera()
    {
        Camera assignedCamera = FindAssignedPlayerCamera();
        Scene activeScene = SceneManager.GetActiveScene();

        return IsUsableGameplayCamera(assignedCamera, activeScene)
            ? assignedCamera
            : null;
    }

    private Camera FindAssignedPlayerCamera()
    {
        GameObject player = FindPlayerObject();
        if (player == null)
        {
            return null;
        }

        const BindingFlags flags = BindingFlags.Instance |
            BindingFlags.Public | BindingFlags.NonPublic;

        foreach (MonoBehaviour component in player.GetComponents<MonoBehaviour>())
        {
            if (component == null || component.GetType().Name != "SuperhotPlayerIntro")
            {
                continue;
            }

            foreach (FieldInfo field in component.GetType().GetFields(flags))
            {
                if (typeof(Camera).IsAssignableFrom(field.FieldType))
                {
                    return field.GetValue(component) as Camera;
                }
            }
        }

        return null;
    }

    private bool IsUsableGameplayCamera(Camera camera, Scene activeScene)
    {
        return camera != null && camera != introCamera &&
            camera.gameObject.scene == activeScene &&
            camera.isActiveAndEnabled &&
            camera.targetDisplay == 0 && camera.targetTexture == null;
    }

    private static GameObject FindPlayerObject()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        string[] playerNames = { "Y Bot", "YBot", "Player" };
        Transform[] sceneObjects = FindObjectsByType<Transform>(
            FindObjectsSortMode.None);

        foreach (string playerName in playerNames)
        {
            foreach (Transform candidate in sceneObjects)
            {
                if (candidate.gameObject.scene != activeScene)
                {
                    continue;
                }

                if (candidate.name == playerName ||
                    candidate.name.StartsWith(playerName + "(",
                        StringComparison.Ordinal))
                {
                    return candidate.gameObject;
                }
            }
        }

        try
        {
            GameObject taggedPlayer = GameObject.FindWithTag("Player");
            if (taggedPlayer != null && taggedPlayer.scene == activeScene)
            {
                return taggedPlayer;
            }
        }
        catch (UnityException)
        {
        }

        return null;
    }

    private void ShowLoadError(string reason)
    {
        if (blackTransitionOverlay != null)
        {
            blackTransitionOverlay.gameObject.SetActive(false);
        }

        phase = IntroPhase.Error;
        blackOverlayAlpha = 0f;
        centerText = "SCENE LOAD FAILED";
        centerAlpha = 1f;
        currentFontSize = 48;
        Debug.LogError(reason + " Target: " + gameplaySceneName, this);
    }

    private static bool IsAnyStartKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
        {
            return true;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }

        if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.anyKeyDown)
        {
            return true;
        }
#endif
        return false;
    }

    private int currentFontSize = 60;

    private Font GetFont()
    {
        if (customFont != null)
        {
            return customFont;
        }

        string[] preferredFonts =
        {
            "Malgun Gothic",
            "Noto Sans CJK KR",
            "Apple SD Gothic Neo",
            "Arial Unicode MS"
        };

        string[] installedFonts = Font.GetOSInstalledFontNames();

        foreach (string preferred in preferredFonts)
        {
            foreach (string installed in installedFonts)
            {
                if (!string.Equals(installed, preferred, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Font font = Font.CreateDynamicFontFromOSFont(preferred, 72);

                if (font != null)
                {
                    createdFont = true;
                    return font;
                }
            }
        }

        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (fallback == null)
        {
            fallback = Font.CreateDynamicFontFromOSFont("Arial", 72);
            createdFont = fallback != null;
        }

        return fallback;
    }

    private Font GetKoreanFont()
    {
        if (koreanFont != null)
        {
            return koreanFont;
        }

        if (customFont == null)
        {
            return activeFont;
        }

        string[] preferredFonts =
        {
            "Malgun Gothic",
            "Noto Sans CJK KR",
            "Apple SD Gothic Neo"
        };

        string[] installedFonts = Font.GetOSInstalledFontNames();

        foreach (string preferred in preferredFonts)
        {
            foreach (string installed in installedFonts)
            {
                if (!string.Equals(installed, preferred, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Font fallback = Font.CreateDynamicFontFromOSFont(preferred, 72);

                if (fallback != null)
                {
                    createdKoreanFont = true;
                    return fallback;
                }
            }
        }

        Debug.LogWarning("Assign a Korean font (such as Noto Sans KR) to Korean Font for reliable Korean text rendering.", this);
        return activeFont;
    }

    private void ReleasePlayerInput()
    {
        GameplayCovered = false;
        if (gameplayPlayer != null) gameplayPlayer.InputBlockedByIntro = false;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= PrepareLoadedGameplayScene;
        ReleasePlayerInput();
        if (createdFont && activeFont != null)
        {
            Destroy(activeFont);
        }

        if (createdKoreanFont && activeKoreanFont != null && activeKoreanFont != activeFont)
        {
            Destroy(activeKoreanFont);
        }
    }
}
