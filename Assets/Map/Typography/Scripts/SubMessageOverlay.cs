using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SubMessageOverlay : MonoBehaviour
{
    [System.Serializable]
    public sealed class Message
    {
        [TextArea] public string text;
        [Min(0)] public float delay;
        [Min(0.05f)] public float displayDuration = 4;
        public bool persistent;
        public int priority;
        [Tooltip("Wait behind an active message of equal or higher priority. Higher priority always interrupts.")]
        public bool queue = true;
    }

    [Header("Message")]
    [SerializeField] TMP_FontAsset fontAsset;
    [SerializeField] Font sourceFont;
    [SerializeField, Min(12)] float fontSize = 50;
    [SerializeField] Color textColor = new(0.9412f, 0.9804f, 1);
    [SerializeField] TextAlignmentOptions alignment = TextAlignmentOptions.Center;
    [SerializeField] float characterSpacing = 5, lineSpacing;

    [SerializeField] Color glowColor = new(0.68f, 0.89f, 1, 0.34f);
    [SerializeField, Range(0, 0.2f)] float edgeSoftness = 0.07f;

    [Header("Overlay")]
    [SerializeField] bool enableScreenDim = true;
    [SerializeField] Color dimColor = new(0.2588f, 0.4039f, 0.4745f);
    [SerializeField, Range(0, 1)] float dimOpacity = 0.16f;
    [SerializeField, Min(0)] float fadeInDuration = 0.18f, fadeOutDuration = 0.25f;

    [Header("Layout")]
    [SerializeField, Range(0.3f, 0.96f)] float panelWidth = 0.86f;
    [SerializeField, Min(48)] float panelHeight = 112;
    [SerializeField, Range(0.03f, 0.25f)] float bottomPosition = 0.07f;

    [Header("Glitch")]
    [SerializeField] bool enableGlitch = true;
    [SerializeField, Range(0, 1)] float glitchIntensity = 0.85f;
    [SerializeField, Min(0)] float glitchUpdateRate = 11;
    [SerializeField, Range(0, 1)] float characterDropoutProbability = 0.10f;
    [SerializeField, Range(0, 1)] float blockSubstitutionProbability = 0.08f;
    [SerializeField, Range(0, 1)] float glyphFragmentationProbability = 0.07f;
    [SerializeField] Vector2 blockLifetime = new(0.04f, 0.12f);
    [SerializeField, Min(0.1f)] float glitchQuietDuration = 3;
    [SerializeField] Vector2 glitchBurstDuration = new(0.32f, 0.46f);
    [SerializeField] Vector2 horizontalOffset = new(1, 4);
    [SerializeField] Color blockColor = new(0.898f, 0.9765f, 1);
    [SerializeField] bool autoRandomize = true;
    [SerializeField] int randomSeed = 217;

    [Header("Playback")]
    [SerializeField] bool playOnSceneStart;
    [SerializeField] bool triggerOnce;
    [SerializeField] bool allowManualHide = true;
    [SerializeField] Message message = new();

    readonly List<(Message message, double readyAt)> pending = new();
    readonly List<int> visibleGlyphs = new();
    System.Random random;
    Message active;
    const int MaxInterference = 8;
    enum Effect { Dropout, Block, Fragment }
    struct GlyphInterference
    {
        public int index;
        public Effect effect;
        public float expiresAt, lower, upper, offset, width, height, verticalOffset;
    }

    readonly List<GlyphInterference> effects = new(MaxInterference);
    readonly List<(TMP_CharacterInfo glyph, GlyphInterference effect)> visibleBlocks = new(MaxInterference);
    readonly Image[] blockPool = new Image[MaxInterference];
    readonly Image[] blockGlowPool = new Image[MaxInterference];
    bool playedDefault, ending, blocksDirty;
    float remaining, glitchTime, nextTick, nextBurst, burstUntil;
    GameObject canvasObject;
    CanvasGroup visibility;
    TextMeshProUGUI label;
    TMP_FontAsset generatedFont;
    Material textMaterial;

    void Start()
    {
        if (playOnSceneStart) PlayMessage();
    }

    [ContextMenu("Play Message")]
    public void PlayMessage()
    {
        if (triggerOnce && playedDefault) return;
        if (Submit(message, message.text)) playedDefault = true;
    }

    public void ShowMessage(string value) => Submit(message, value);

    public bool Play(Message request) => Submit(request, request?.text);

    bool Submit(Message request, string value)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || request == null ||
            string.IsNullOrWhiteSpace(value)) return false;

        // Each request keeps its own settings, even if the caller edits its preset later.
        var snapshot = new Message
        {
            text = value, delay = request.delay, displayDuration = request.displayDuration,
            persistent = request.persistent, priority = request.priority, queue = request.queue
        };
        pending.Add((snapshot, Time.unscaledTimeAsDouble + Mathf.Max(0, snapshot.delay)));
        return true;
    }

    [ContextMenu("Hide Message")]
    public void HideMessage()
    {
        if (allowManualHide && active != null) ending = true;
    }

    public void ClearMessages()
    {
        if (!allowManualHide) return;
        pending.Clear();
        HideMessage();
    }

    void Update()
    {
        SelectReadyMessage();
        if (active == null) return;

        float dt = Time.unscaledDeltaTime;
        float fadeDuration = ending ? fadeOutDuration : fadeInDuration;
        float target = ending ? 0 : 1;
        visibility.alpha = fadeDuration <= 0 ? target :
            Mathf.MoveTowards(visibility.alpha, target, dt / fadeDuration);

        if (ending && visibility.alpha <= 0)
        {
            active = null;
            canvasObject.SetActive(false);
            return;
        }

        if (!ending && visibility.alpha >= 1 && !active.persistent)
        {
            remaining -= dt;
            if (remaining <= 0) ending = true;
        }
        UpdateInterference(dt);
    }

    void SelectReadyMessage()
    {
        int selected = -1;
        double now = Time.unscaledTimeAsDouble;
        for (int i = 0; i < pending.Count; i++)
        {
            var entry = pending[i];
            if (entry.readyAt > now) continue;
            if (active != null && entry.message.priority <= active.priority)
            {
                if (!entry.message.queue) pending.RemoveAt(i--);
                continue;
            }
            if (selected < 0 || entry.message.priority > pending[selected].message.priority)
                selected = i;
        }
        if (selected < 0) return;
        Begin(pending[selected].message);
        pending.RemoveAt(selected);
    }

    void Begin(Message request)
    {
        if (canvasObject == null) BuildCanvas();
        active = request;
        remaining = Mathf.Max(0.05f, request.displayDuration);
        ending = false;
        effects.Clear();
        visibleGlyphs.Clear();
        HideBlocks();
        glitchTime = burstUntil = 0;
        nextTick = nextBurst = Mathf.Max(0.1f, glitchQuietDuration);
        label.text = request.text;
        canvasObject.SetActive(true);
        label.havePropertiesChanged = true;
        label.SetVerticesDirty();
    }

    void BuildCanvas()
    {
        random = new System.Random(autoRandomize ? System.Environment.TickCount : randomSeed);
        // Screen Space Overlay canvases need a root object. The controller owns its lifetime.
        canvasObject = new GameObject("Sub Message Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(CanvasGroup));
        SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 290;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        visibility = canvasObject.GetComponent<CanvasGroup>();
        visibility.alpha = 0;
        visibility.interactable = visibility.blocksRaycasts = false;

        var root = (RectTransform)canvasObject.transform;
        if (enableScreenDim)
        {
            var tint = dimColor;
            tint.a = dimOpacity;
            AddImage("FullScreenBlueTint", root, Vector2.zero, Vector2.one, Vector2.zero, tint);
        }

        float margin = (1 - panelWidth) * 0.5f;
        var container = AddRect("MessageContainer", root, new Vector2(margin, bottomPosition),
            new Vector2(1 - margin, bottomPosition), new Vector2(0, panelHeight));
        var textRect = AddRect("SubMessageText", container, Vector2.zero, Vector2.one, Vector2.zero);
        label = textRect.gameObject.AddComponent<TextMeshProUGUI>();
        label.raycastTarget = false;
        label.richText = false;
        if (fontAsset == null && sourceFont != null)
            generatedFont = TMP_FontAsset.CreateFontAsset(sourceFont, 64, 7, GlyphRenderMode.SDFAA,
                1024, 1024, AtlasPopulationMode.Dynamic, true);
        label.font = fontAsset != null ? fontAsset : generatedFont ?? TMP_Settings.defaultFontAsset;
        label.color = textColor;
        if (label.font != null)
        {
            textMaterial = new Material(label.fontSharedMaterial);
            textMaterial.DisableKeyword("UNDERLAY_ON");
            textMaterial.DisableKeyword("UNDERLAY_INNER");
            if (textMaterial.HasProperty(ShaderUtilities.ID_OutlineColor))
            {
                textMaterial.SetColor(ShaderUtilities.ID_OutlineColor, glowColor);
                textMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.085f);
                textMaterial.SetFloat(ShaderUtilities.ID_OutlineSoftness, edgeSoftness);
                textMaterial.EnableKeyword("OUTLINE_ON");
            }
            label.fontSharedMaterial = textMaterial;
        }
        label.fontSize = label.fontSizeMax = fontSize;
        label.fontSizeMin = fontSize * 0.8f;
        label.enableAutoSizing = true;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.alignment = alignment;
        label.characterSpacing = characterSpacing;
        label.lineSpacing = lineSpacing;
        label.OnPreRenderText += ApplyGlyphInterference;

        var interference = AddRect("GlitchInterference", textRect, Vector2.zero, Vector2.one, Vector2.zero);
        Vector2 center = Vector2.one * 0.5f;
        for (int i = 0; i < MaxInterference; i++)
        {
            blockGlowPool[i] = AddImage("Block Glow", interference, center, center, Vector2.zero, glowColor);
            blockPool[i] = AddImage("Block", interference, center, center, Vector2.zero, blockColor);
        }
        HideBlocks();
    }

    void HideBlocks()
    {
        for (int i = 0; i < MaxInterference; i++)
        {
            blockPool[i].enabled = false;
            blockGlowPool[i].enabled = false;
        }
    }

    void UpdateInterference(float dt)
    {
        if (!enableGlitch || glitchIntensity <= 0 || glitchUpdateRate <= 0)
        {
            if (effects.Count == 0) return;
            effects.Clear();
            label.ForceMeshUpdate();
            return;
        }

        glitchTime += dt;
        bool dirty = false;
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            if (effects[i].expiresAt > glitchTime) continue;
            effects.RemoveAt(i);
            dirty = true;
        }
        if (glitchTime >= nextBurst)
        {
            burstUntil = glitchTime + Mathf.Max(0.01f, Range(glitchBurstDuration));
            nextBurst = burstUntil + Mathf.Max(0.1f, glitchQuietDuration);
            nextTick = glitchTime;
        }
        if (glitchTime < burstUntil && glitchTime >= nextTick)
        {
            nextTick = glitchTime + Range(0.65f, 1.35f) / glitchUpdateRate;
            dirty |= RollInterference();
        }
        if (dirty) label.ForceMeshUpdate();
    }

    bool RollInterference()
    {
        int count = visibleGlyphs.Count;
        if (count == 0) return false;
        int limit = Mathf.Min(MaxInterference, count / 2);
        // Preserve a readable core even when several independently timed effects overlap.
        limit = Mathf.Min(count - 1, Mathf.Max(1, limit));
        if (effects.Count >= limit) return false;

        int before = effects.Count;
        int start = random.Next(count);
        float strength = glitchIntensity * 1.65f;
        float dropout = characterDropoutProbability * strength;
        float substitution = blockSubstitutionProbability * strength;
        float fragment = glyphFragmentationProbability * strength;
        for (int i = 0; i < count && effects.Count < limit; i++)
        {
            int index = visibleGlyphs[(start + i) % count];
            if (HasEffect(index)) continue;
            float roll = Range(0, 1);
            if (roll >= dropout + substitution + fragment) continue;
            Effect type = roll < dropout ? Effect.Dropout :
                roll < dropout + substitution ? Effect.Block : Effect.Fragment;
            float lower = Range(0, 0.62f);
            float lifetime = type == Effect.Block ?
                Mathf.Max(0.01f, Range(blockLifetime)) : Range(0.035f, 0.085f);
            // Leave a clean frame between pulses and restore every glyph when the burst ends.
            float pulseEnd = glitchTime + (nextTick - glitchTime) * 0.7f;
            effects.Add(new GlyphInterference
            {
                index = index,
                effect = type,
                expiresAt = Mathf.Min(glitchTime + lifetime, pulseEnd, burstUntil),
                lower = lower,
                upper = lower + Range(0.16f, 0.34f),
                offset = Range(horizontalOffset) * (random.Next(2) == 0 ? -1 : 1),
                width = Range(0.26f, 0.88f),
                height = Range(0.48f, 1.02f),
                verticalOffset = Range(-0.22f, 0.22f)
            });
        }
        return effects.Count != before;
    }

    bool HasEffect(int index)
    {
        foreach (var effect in effects)
            if (effect.index == index) return true;
        return false;
    }

    void ApplyGlyphInterference(TMP_TextInfo info)
    {
        visibleGlyphs.Clear();
        for (int i = 0; i < info.characterCount; i++)
            if (info.characterInfo[i].isVisible) visibleGlyphs.Add(i);

        visibleBlocks.Clear();
        foreach (var effect in effects)
        {
            if (effect.index >= info.characterCount) continue;
            var glyph = info.characterInfo[effect.index];
            if (!glyph.isVisible) continue;

            if (effect.effect == Effect.Fragment)
            {
                SliceGlyph(info, effect.index, effect.lower, effect.upper, effect.offset);
                continue;
            }

            if (effect.effect == Effect.Block)
                visibleBlocks.Add((glyph, effect));
            var colors = info.meshInfo[glyph.materialReferenceIndex].colors32;
            for (int i = 0; i < 4; i++)
                colors[glyph.vertexIndex + i].a = 0;
        }
        blocksDirty = true;
    }

    void LateUpdate()
    {
        if (active == null || !blocksDirty) return;
        blocksDirty = false;
        for (int i = 0; i < visibleBlocks.Count; i++)
            PlaceBlock(i, visibleBlocks[i].glyph, visibleBlocks[i].effect);
        for (int i = visibleBlocks.Count; i < MaxInterference; i++)
        {
            blockPool[i].enabled = false;
            blockGlowPool[i].enabled = false;
        }
    }

    void PlaceBlock(int index, TMP_CharacterInfo glyph, GlyphInterference effect)
    {
        Vector2 bottom = glyph.bottomLeft;
        Vector2 top = glyph.topRight;
        Vector2 size = top - bottom;
        Vector2 center = (bottom + top) * 0.5f;
        center.y += size.y * effect.verticalOffset;
        size = new Vector2(Mathf.Max(2, size.x * effect.width), Mathf.Max(2, size.y * effect.height));
        var block = blockPool[index];
        var glow = blockGlowPool[index];
        block.rectTransform.anchoredPosition = glow.rectTransform.anchoredPosition = center;
        block.rectTransform.sizeDelta = size;
        glow.rectTransform.sizeDelta = size + new Vector2(2, 2);
        block.enabled = glow.enabled = true;
    }

    static void SliceGlyph(TMP_TextInfo info, int character, float lower, float upper, float offset)
    {
        var glyph = info.characterInfo[character];
        var mesh = info.meshInfo[glyph.materialReferenceIndex];
        int vertex = glyph.vertexIndex;
        // Trim geometry and atlas coordinates together so the remaining strokes keep their size.
        for (int side = 0; side < 2; side++)
        {
            int bottom = vertex + (side == 0 ? 0 : 3);
            int top = vertex + (side == 0 ? 1 : 2);
            Vector3 bottomPosition = mesh.vertices[bottom], topPosition = mesh.vertices[top];
            var bottomUv = mesh.uvs0[bottom];
            var topUv = mesh.uvs0[top];
            mesh.vertices[bottom] = Vector3.Lerp(bottomPosition, topPosition, lower) + Vector3.right * offset;
            mesh.vertices[top] = Vector3.Lerp(bottomPosition, topPosition, upper) + Vector3.right * offset;
            mesh.uvs0[bottom] = Vector4.Lerp(bottomUv, topUv, lower);
            mesh.uvs0[top] = Vector4.Lerp(bottomUv, topUv, upper);
        }
    }

    float Range(Vector2 range) => Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));
    float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    static RectTransform AddRect(string objectName, RectTransform parent, Vector2 min, Vector2 max, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(objectName, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;
        return rect;
    }

    static Image AddImage(string objectName, RectTransform parent, Vector2 min, Vector2 max, Vector2 size, Color color)
    {
        var image = AddRect(objectName, parent, min, max, size).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    void OnDisable()
    {
        pending.Clear();
        active = null;
        if (visibility == null) return;
        visibility.alpha = 0;
        canvasObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (canvasObject != null) Destroy(canvasObject);
        if (textMaterial != null) Destroy(textMaterial);
        if (generatedFont == null) return;
        foreach (var atlas in generatedFont.atlasTextures)
            if (atlas != null) Destroy(atlas);
        Destroy(generatedFont.material);
        Destroy(generatedFont);
    }
}
