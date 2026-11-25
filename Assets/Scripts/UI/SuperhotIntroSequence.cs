using System;
using System.Collections;
using System.Collections.Generic;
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
    [SerializeField] private string gameplaySceneName = "Stage_Gyeongbin_Detailed";

    [Header("Typography")]
    [SerializeField] private Font customFont;
    [SerializeField] private Font koreanFont;

    [Header("Timing")]
    [SerializeField] private float countdownInterval = 0.9f;
    [SerializeField] private float titleInterval = 1.15f;
    [SerializeField] private float transitionDuration = 1.0f;

    [Header("Smooth Title Transitions (No Overlap)")]
    [SerializeField, Range(0.15f, 0.8f)] private float titleCrossfadeDuration = 0.42f;
    [SerializeField, Range(0f, 0.5f)] private float titleGapDuration = 0.12f;

    [Header("Gameplay Camera Handoff")]
    [SerializeField, Min(1f)] private float cameraArrivalTimeout = 12.0f;

    [Header("CRT Effect")]
    [SerializeField, Range(0f, 1f)] private float glowIntensity = 0.58f;
    [SerializeField, Range(0f, 1f)] private float subtleNoiseOpacity = 0.025f;
    [SerializeField, Range(0f, 1f)] private float subtleScanlineOpacity = 0.04f;
    [SerializeField, Range(0f, 0.4f)] private float reflectionOpacity = 0.09f;
    [SerializeField, Range(0f, 0.4f)] private float chromaticFringeOpacity = 0.10f;
    [SerializeField, Range(0f, 2f)] private float scanlineDriftSpeed = 0.14f;

    [Header("Phosphor Text Glow")]
    [SerializeField, Range(0f, 1f)] private float textGlowIntensity = 0.4f;
    [SerializeField, Range(0f, 10f)] private float textGlowRadius = 4f;
    [SerializeField, Range(0f, 0.3f)] private float textAfterimageOpacity = 0.07f;
    [SerializeField, Range(0f, 8f)] private float textAfterimageOffset = 2.5f;

    private enum IntroPhase
    {
        Waiting,
        SignalOff,
        TextSequence,
        Loading,
        Reveal,
        Error,
        Finished
    }

    private IntroPhase phase = IntroPhase.Waiting;
    private Texture2D glowTexture;
    private Texture2D noiseTexture;
    private Texture2D scanlineTexture;
    private Texture2D vignetteTexture;
    private Texture2D reflectionTexture;
    private readonly Dictionary<int, GUIStyle> latinStyles = new Dictionary<int, GUIStyle>();
    private readonly Dictionary<int, GUIStyle> koreanStyles = new Dictionary<int, GUIStyle>();
    private Color32[] noisePixels;
    private Font activeFont;
    private Font activeKoreanFont;
    private bool createdFont;
    private bool createdKoreanFont;
    private Camera introCamera;
    private CanvasGroup blackTransitionOverlay;

    private string centerText = string.Empty;
    private Color centerColor = Color.white;
    private float centerAlpha;
    private float signalStrength = 1f;
    private float blackOverlayAlpha;
    private float nextNoiseUpdate;
    private float elapsedWaiting;

    private const int NoiseWidth = 160;
    private const int NoiseHeight = 90;
    private static readonly Color BackgroundBlue = new Color(0.004f, 0.009f, 0.018f, 1f);
    private static readonly Color AccentBlue = new Color(0.60f, 0.81f, 0.98f, 1f);
    private static readonly Vector2[] GlowDirections =
    {
        new Vector2(1f, 0f),
        new Vector2(-1f, 0f),
        new Vector2(0f, 1f),
        new Vector2(0f, -1f),
        new Vector2(0.7071f, 0.7071f),
        new Vector2(-0.7071f, 0.7071f),
        new Vector2(0.7071f, -0.7071f),
        new Vector2(-0.7071f, -0.7071f)
    };

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        activeFont = GetFont();
        activeKoreanFont = GetKoreanFont();
        CreateGlowTexture();
        CreateNoiseTexture();
        CreateScanlineTexture();
        CreateVignetteTexture();
        CreateReflectionTexture();
        PrewarmFontGlyphs(activeFont);
        if (activeKoreanFont != activeFont)
        {
            PrewarmFontGlyphs(activeKoreanFont);
        }
        introCamera = GetComponentInChildren<Camera>(true);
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

        bool crtPhase = phase == IntroPhase.Waiting ||
            phase == IntroPhase.SignalOff ||
            phase == IntroPhase.TextSequence ||
            phase == IntroPhase.Error;

        if (!crtPhase)
        {
            return;
        }

        if (phase == IntroPhase.Waiting)
        {
            elapsedWaiting += Time.unscaledDeltaTime;
        }

        if (Time.unscaledTime >= nextNoiseUpdate)
        {
            UpdateNoise();
            nextNoiseUpdate = Time.unscaledTime + 0.075f;
        }
    }

    private IEnumerator PlaySequence()
    {
        phase = IntroPhase.Waiting;

        while (!IsAnyStartKeyPressed())
        {
            yield return null;
        }

        phase = IntroPhase.SignalOff;
        float duration = 0.55f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            signalStrength = 1f - Mathf.SmoothStep(0f, 1f, elapsed / duration);
            yield return null;
        }

        signalStrength = 0f;
        phase = IntroPhase.TextSequence;

        float crtReturnDuration = 0.22f;
        elapsed = 0f;
        while (elapsed < crtReturnDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            signalStrength = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(elapsed / crtReturnDuration));
            yield return null;
        }
        signalStrength = 1f;

        yield return ShowText("3", countdownInterval, 174, Color.white);
        yield return ShowText("2", countdownInterval, 174, Color.white);
        yield return ShowText("1", countdownInterval, 174, Color.white);

        yield return ShowTitlesSmoothly();

        yield return FadeToBlack(0.4f);
        yield return LoadGameplayScene();
    }

    private struct TitleCard
    {
        public readonly string Text;
        public readonly float Duration;
        public readonly int FontSize;
        public readonly Color Color;

        public TitleCard(string text, float duration, int fontSize, Color color)
        {
            Text = text;
            Duration = duration;
            FontSize = fontSize;
            Color = color;
        }
    }

    private IEnumerator ShowText(string value, float duration, int fontSize, Color color)
    {
        centerText = value;
        centerColor = color;
        currentFontSize = fontSize;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.19f));
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((progress - 0.75f) / 0.25f));

            centerAlpha = fadeIn * fadeOut;
            yield return null;
        }

        centerAlpha = 0f;
        centerText = string.Empty;
    }

    private IEnumerator ShowTitlesSmoothly()
    {
        TitleCard[] cards =
        {
            new TitleCard("SUPERHOT", titleInterval + 0.2f, 154,
                new Color(0.96f, 0.22f, 0.25f)),
            new TitleCard("MISSION", titleInterval, 154, Color.white),
            new TitleCard("START", titleInterval + 0.25f, 176, AccentBlue)
        };

        float fadeDuration = Mathf.Max(0.01f, titleCrossfadeDuration);

        for (int i = 0; i < cards.Length; i++)
        {
            centerText = cards[i].Text;
            centerColor = cards[i].Color;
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

    private IEnumerator LoadGameplayScene()
    {
        phase = IntroPhase.Loading;
        blackOverlayAlpha = 1f;

        if (string.IsNullOrWhiteSpace(gameplaySceneName) ||
            !Application.CanStreamedLevelBeLoaded(gameplaySceneName))
        {
            ShowLoadError("게임 Scene이 Build Profiles의 Scene List에 없습니다.");
            yield break;
        }

        CreateBlackTransitionOverlay();

        AsyncOperation loadOperation = SceneManager.LoadSceneAsync(
            gameplaySceneName, LoadSceneMode.Single);

        if (loadOperation == null)
        {
            ShowLoadError("게임 Scene 로드를 시작하지 못했습니다.");
            yield break;
        }

        loadOperation.allowSceneActivation = false;

        while (loadOperation.progress < 0.9f)
        {
            yield return null;
        }

        loadOperation.allowSceneActivation = true;

        while (!loadOperation.isDone)
        {
            yield return null;
        }

        float elapsedWait = 0f;
        bool gameplayReady = false;

        while (elapsedWait < cameraArrivalTimeout)
        {
            GameObject player = FindPlayerObject();
            SuperhotPlayerIntro playerIntro = player != null
                ? player.GetComponent<SuperhotPlayerIntro>()
                : null;
            Camera gameplayCamera = FindActiveGameplayCamera();

            if (playerIntro != null && playerIntro.IsCameraReady &&
                gameplayCamera != null)
            {
                gameplayReady = true;
                break;
            }

            elapsedWait += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!gameplayReady)
        {
            ShowLoadError(
                "Y Bot의 SuperhotPlayerIntro 카메라 시작 연출이 완료되지 않았습니다. " +
                "Player Camera, World Time 및 Console 오류를 확인하세요.");
            yield break;
        }

        // Allow the player camera controller to complete its LateUpdate.
        yield return null;

        Camera playerCamera = FindActiveGameplayCamera();
        if (playerCamera == null)
        {
            ShowLoadError("Y Bot에 연결된 게임 카메라가 비활성화되었습니다.");
            yield break;
        }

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
        centerColor = new Color(1f, 0.38f, 0.38f);
        centerAlpha = 1f;
        currentFontSize = 95;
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

    private int currentFontSize = 160;

    private void OnGUI()
    {
        if (phase == IntroPhase.Finished || Event.current.type != EventType.Repaint)
        {
            return;
        }

        GUI.depth = -1000;
        Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
        bool waiting = phase == IntroPhase.Waiting || phase == IntroPhase.SignalOff;
        bool titles = phase == IntroPhase.TextSequence || phase == IntroPhase.Error;
        bool crtPhase = waiting || titles;

        if (phase != IntroPhase.Reveal)
        {
            DrawSolidColor(screen, crtPhase
                ? Color.Lerp(Color.black, BackgroundBlue, signalStrength)
                : Color.black);

            if (crtPhase && signalStrength > 0f)
            {
                DrawCrtSurface(screen, signalStrength, true);
            }

            if (waiting)
            {
                DrawWaitingPrompt();
            }
            else if (titles)
            {
                DrawMainText(centerText, centerColor, centerAlpha, currentFontSize);

                if (phase == IntroPhase.Error)
                {
                    DrawLabel("게임 카메라가 Y Bot 위치에 도착하지 않았습니다. Console을 확인하세요.",
                        0.71f, 30, new Color(0.8f, 0.85f, 0.9f), 1f);
                }
            }
        }

        if (blackOverlayAlpha > 0f && blackTransitionOverlay == null)
        {
            DrawSolidColor(screen, new Color(0f, 0f, 0f, blackOverlayAlpha));
        }

        GUI.color = Color.white;
    }

    private void DrawCrtSurface(Rect screen, float strength, bool noiseEnabled)
    {
        GUI.color = new Color(1f, 1f, 1f, strength * glowIntensity);
        if (noiseEnabled)
        {
            GUI.DrawTexture(screen, glowTexture);
        }

        if (noiseEnabled && subtleNoiseOpacity > 0f)
        {
            GUI.color = new Color(1f, 1f, 1f, strength * subtleNoiseOpacity);
            GUI.DrawTexture(screen, noiseTexture);
        }

        if (subtleScanlineOpacity > 0f)
        {
            GUI.color = new Color(1f, 1f, 1f, strength * subtleScanlineOpacity);
            GUI.DrawTextureWithTexCoords(screen, scanlineTexture,
                new Rect(0f, Time.unscaledTime * scanlineDriftSpeed,
                    1f, Screen.height / 6f));
        }

        if (reflectionTexture != null && reflectionOpacity > 0f)
        {
            float shimmer = 0.96f + 0.04f * Mathf.Sin(Time.unscaledTime * 0.45f);
            GUI.color = new Color(1f, 1f, 1f,
                strength * reflectionOpacity * shimmer);
            GUI.DrawTexture(screen, reflectionTexture);
        }

        GUI.color = new Color(1f, 1f, 1f, strength);
        GUI.DrawTexture(screen, vignetteTexture);
        GUI.color = Color.white;
    }

    private void DrawWaitingPrompt()
    {
        float pulse = 0.78f + 0.22f * Mathf.Sin(elapsedWaiting * 2.7f);
        float alpha = signalStrength * pulse;
        DrawLabel("PRESS ANY KEY", 0.47f, 78, Color.white, alpha);
        DrawLabel("아무 키나 누르면 게임이 시작됩니다", 0.565f, 31,
            new Color(0.75f, 0.84f, 0.95f), signalStrength * 0.87f);
    }

    private void DrawMainText(string value, Color color, float alpha, int fontSize)
    {
        if (string.IsNullOrEmpty(value) || alpha <= 0f)
        {
            return;
        }

        int size = Mathf.Max(12, Mathf.RoundToInt(fontSize * GetUiScale()));
        Rect rect = new Rect(0f, Screen.height * 0.32f,
            Screen.width, Screen.height * 0.36f);
        DrawCrtText(value, rect, size, color, alpha, true);
    }

    private void DrawLabel(string value, float screenY, int fontSize, Color color, float alpha)
    {
        int size = Mathf.Max(12, Mathf.RoundToInt(fontSize * GetUiScale()));
        Rect rect = new Rect(0f, Screen.height * screenY - size * 1.5f,
            Screen.width, size * 3f);
        DrawCrtText(value, rect, size, color, alpha, false);
    }

    private void DrawCrtText(string value, Rect rect, int size,
        Color color, float alpha, bool allowChromaticFringe)
    {
        if (string.IsNullOrEmpty(value) || alpha <= 0f)
        {
            return;
        }

        GUIStyle style = GetTextStyle(size, value);
        float scale = GetUiScale();

        if (textAfterimageOpacity > 0f && textAfterimageOffset > 0f)
        {
            float offset = textAfterimageOffset * scale;
            Color afterimageColor = Color.Lerp(color, AccentBlue, 0.35f);
            DrawTextLayer(value, style, rect, offset, offset * 0.35f,
                afterimageColor, alpha * textAfterimageOpacity);
        }

        if (textGlowIntensity > 0f && textGlowRadius > 0f)
        {
            Color glowColor = Color.Lerp(color, AccentBlue, 0.25f);
            float radius = textGlowRadius * scale;
            float outerAlpha = alpha * textGlowIntensity * 0.035f;
            float innerAlpha = alpha * textGlowIntensity * 0.075f;

            for (int i = 0; i < GlowDirections.Length; i++)
            {
                Vector2 direction = GlowDirections[i];
                DrawTextLayer(value, style, rect,
                    direction.x * radius, direction.y * radius,
                    glowColor, outerAlpha);
            }

            for (int i = 0; i < GlowDirections.Length; i += 2)
            {
                Vector2 direction = GlowDirections[i];
                DrawTextLayer(value, style, rect,
                    direction.x * radius * 0.4f,
                    direction.y * radius * 0.4f,
                    glowColor, innerAlpha);
            }
        }

        if (allowChromaticFringe && chromaticFringeOpacity > 0f)
        {
            float shift = 1.2f * scale;
            float ghostAlpha = Mathf.Clamp01(alpha * chromaticFringeOpacity);
            DrawTextLayer(value, style, rect, -shift, 0f,
                new Color(1f, 0.15f, 0.25f), ghostAlpha);
            DrawTextLayer(value, style, rect, shift, 0f,
                new Color(0.12f, 0.50f, 1f), ghostAlpha);
        }

        DrawTextLayer(value, style, rect, 0f, 0f, color, alpha);
        GUI.color = Color.white;
    }

    private static void DrawTextLayer(string value, GUIStyle style, Rect rect,
        float offsetX, float offsetY, Color color, float alpha)
    {
        GUI.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));
        GUI.Label(new Rect(rect.x + offsetX, rect.y + offsetY,
            rect.width, rect.height), value, style);
    }

    private GUIStyle GetTextStyle(int fontSize, string value)
    {
        bool korean = ContainsHangul(value);
        Dictionary<int, GUIStyle> cache = korean ? koreanStyles : latinStyles;
        if (cache.TryGetValue(fontSize, out GUIStyle cached))
        {
            return cached;
        }

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.font = korean ? activeKoreanFont : activeFont;
        style.fontSize = fontSize;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = Color.white;
        style.wordWrap = false;
        style.clipping = TextClipping.Overflow;
        cache.Add(fontSize, style);
        return style;
    }

    private static bool ContainsHangul(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        foreach (char character in value)
        {
            if ((character >= '\uAC00' && character <= '\uD7A3') ||
                (character >= '\u3130' && character <= '\u318F') ||
                (character >= '\u1100' && character <= '\u11FF'))
            {
                return true;
            }
        }

        return false;
    }

    private static float GetUiScale()
    {
        return Mathf.Max(0.35f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
    }

    private static void DrawSolidColor(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void CreateGlowTexture()
    {
        const int width = 256;
        const int height = 144;
        Color32[] pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float nx = (x / (float)(width - 1) - 0.52f) * 2f;
                float ny = (y / (float)(height - 1) - 0.48f) * 2f;
                float distance = nx * nx / 0.75f + ny * ny / 0.62f;
                float light = Mathf.Exp(-distance * 2.6f);

                pixels[y * width + x] = new Color32(
                    16, 53, 114, (byte)Mathf.RoundToInt(light * 220f));
            }
        }

        glowTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        glowTexture.filterMode = FilterMode.Bilinear;
        glowTexture.wrapMode = TextureWrapMode.Clamp;
        glowTexture.SetPixels32(pixels);
        glowTexture.Apply(false, true);
    }

    private void CreateReflectionTexture()
    {
        const int width = 256;
        const int height = 144;
        Color32[] pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)(width - 1);
                float v = y / (float)(height - 1);

                float diagonal = (u - 0.12f) + (v - 0.78f) * 0.63f;
                float streak = Mathf.Exp(-diagonal * diagonal * 35f);
                float upper = Mathf.Exp(-Mathf.Pow((u - 0.24f) * 2.1f, 2f)
                    - Mathf.Pow((v - 0.78f) * 6f, 2f));
                float reflection = Mathf.Clamp01(streak * 0.42f + upper * 0.34f);
                byte alpha = (byte)Mathf.RoundToInt(reflection * 160f);

                pixels[y * width + x] = new Color32(67, 130, 193, alpha);
            }
        }

        reflectionTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        reflectionTexture.filterMode = FilterMode.Bilinear;
        reflectionTexture.wrapMode = TextureWrapMode.Clamp;
        reflectionTexture.SetPixels32(pixels);
        reflectionTexture.Apply(false, true);
    }

    private static void PrewarmFontGlyphs(Font font)
    {
        if (font == null || !font.dynamic)
        {
            return;
        }

        const string introGlyphs =
            "PRESS ANY KEY SUPERHOT MISSION START 321아무 키나 누르면 게임이 시작됩니다";
        int[] fontSizes = { 31, 78, 124, 154, 174, 176 };
        float scale = GetUiScale();

        foreach (int fontSize in fontSizes)
        {
            int scaledSize = Mathf.Max(12, Mathf.RoundToInt(fontSize * scale));
            font.RequestCharactersInTexture(introGlyphs, scaledSize, FontStyle.Bold);
        }
    }

    private void CreateNoiseTexture()
    {
        noiseTexture = new Texture2D(NoiseWidth, NoiseHeight, TextureFormat.RGBA32, false);
        noiseTexture.filterMode = FilterMode.Point;
        noiseTexture.wrapMode = TextureWrapMode.Clamp;
        noisePixels = new Color32[NoiseWidth * NoiseHeight];
        UpdateNoise();
    }

    private void UpdateNoise()
    {
        if (noiseTexture == null)
        {
            return;
        }

        for (int i = 0; i < noisePixels.Length; i++)
        {
            int n = UnityEngine.Random.Range(0, 100);
            noisePixels[i] = new Color32(
                (byte)(4 + n / 7),
                (byte)(18 + n / 4),
                (byte)(32 + n / 2),
                (byte)UnityEngine.Random.Range(35, 155));
        }

        noiseTexture.SetPixels32(noisePixels);
        noiseTexture.Apply(false, false);
    }

    private void CreateScanlineTexture()
    {
        scanlineTexture = new Texture2D(1, 6, TextureFormat.RGBA32, false);
        scanlineTexture.filterMode = FilterMode.Point;
        scanlineTexture.wrapMode = TextureWrapMode.Repeat;
        scanlineTexture.SetPixels32(new[]
        {
            new Color32(0, 0, 0, 160),
            new Color32(0, 0, 0, 70),
            new Color32(0, 0, 0, 15),
            new Color32(0, 0, 0, 0),
            new Color32(0, 0, 0, 0),
            new Color32(0, 0, 0, 50)
        });
        scanlineTexture.Apply(false, false);
    }

    private void CreateVignetteTexture()
    {
        const int width = 256;
        const int height = 144;
        Color32[] pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float nx = (x / (float)(width - 1) - 0.5f) * 2f;
                float ny = (y / (float)(height - 1) - 0.5f) * 2f;
                float distance = Mathf.Sqrt(nx * nx + ny * ny);
                float strength = Mathf.Pow(Mathf.Clamp01(distance / 1.25f), 2.3f);
                pixels[y * width + x] = new Color32(0, 0, 0,
                    (byte)Mathf.RoundToInt(strength * 205f));
            }
        }

        vignetteTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        vignetteTexture.filterMode = FilterMode.Bilinear;
        vignetteTexture.wrapMode = TextureWrapMode.Clamp;
        vignetteTexture.SetPixels32(pixels);
        vignetteTexture.Apply(false, true);
    }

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

    private void OnDestroy()
    {
        if (glowTexture != null)
        {
            Destroy(glowTexture);
        }

        if (noiseTexture != null)
        {
            Destroy(noiseTexture);
        }

        if (scanlineTexture != null)
        {
            Destroy(scanlineTexture);
        }

        if (vignetteTexture != null)
        {
            Destroy(vignetteTexture);
        }

        if (reflectionTexture != null)
        {
            Destroy(reflectionTexture);
        }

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
