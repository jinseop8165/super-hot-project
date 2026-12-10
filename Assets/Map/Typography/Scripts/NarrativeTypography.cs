using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[Serializable]
public sealed class MapMessage
{
    [TextArea] public string[] lines;
    public int priority;
    public bool wordByWord;
    [Range(0,8)] public float jitterPixels;
    [Range(1,8)] public int repetitions = 1;
    public bool unscaled = true;
    [Min(0)] public float fadeIn = .2f, hold = 1.05f, fadeOut = .25f, gap = .08f;
    [Min(0)] public float delay;
    public AudioClip sound;
}

public sealed class NarrativeTypography : MonoBehaviour
{
    enum MotionEasing { SineOut, SmoothStep, CubicOut }

    [SerializeField] Canvas display;
    [SerializeField] TextMeshProUGUI face, edge;
    [SerializeField] RawImage aura;
    [SerializeField] AudioSource audioSource;
    [SerializeField] Font koreanFont;
    [Header("Presentation")]
    [SerializeField, Range(.65f,.9f)] float width = .83f;
    [SerializeField, Range(.5f,.90f)] float hangulWidth = .64f;
    [SerializeField, Range(.56f,.80f)] float hangulHeight = .72f;
    [SerializeField] Color textColor = new(.985f, .993f, 1f);
    [SerializeField] Color edgeTint = new(.64f, .88f, 1f);
    [SerializeField, Range(0,.5f)] float edgeOpacity = .32f;
    [SerializeField, Range(0,.06f)] float curvature = .044f;
    [SerializeField, Range(0,.12f)] float edgeSoftness = .028f;
    [Header("Text shadow")]
    [SerializeField] Color shadowTint = new(.12f, .20f, .29f, .55f);
    [SerializeField] Vector2 shadowOffset = new(.48f, -.70f);
    [SerializeField, Range(0,1)] float shadowSoftness = .68f;
    [Header("Ambient light")]
    [SerializeField] Color auraTint = new(.40f, .56f, .67f);
    [SerializeField] Color auraOuterTint = new(.63f, .83f, .95f);
    [SerializeField, Range(0,1)] float auraOpacity = .30f;
    [SerializeField, Range(0,1)] float auraSoftness = .9f;
    [SerializeField] bool showEdge = true, showAura = true, fitAuraToText = true;
    [SerializeField] Vector2 fixedAuraSize = new(1160, 580);
    [SerializeField] Vector2 auraSizeMultiplier = new(1.6f, 2.35f);
    [Header("Inward motion")]
    [SerializeField, Min(.1f)] float initialScale = 1.02f, finalScale = 1f;
    [SerializeField, Range(0,.25f)] float depthMovement = .09f;
    [SerializeField] Vector2 initialOffset = new(0, -19);
    [SerializeField, Min(.01f)] float motionDuration = .9f;
    [SerializeField] MotionEasing easing = MotionEasing.SineOut;
    [SerializeField] MapMessage clear = new MapMessage
    {
        lines = new[] { "SUPER", "HOT" }, priority = 100,
        fadeIn = .12f, hold = .65f, fadeOut = .2f, gap = .1f
    };
    [SerializeField] UnityEvent onClearFinished = new UnityEvent();

    readonly List<(MapMessage message, Action finished)> queue = new();
    Coroutine playback;
    Material auraMaterial;
    TMP_FontAsset latinFont, localizedFont;
    Material latinFace, latinEdge, localizedFace, localizedEdge;
    FontStyles baseStyle;
    float latinFaceMaxSize, latinEdgeMaxSize;
    static readonly Regex KoreanWords = new(@"(?<!\S)[가-힣]{2,7}(?!\S)");
    static readonly int Lens = Shader.PropertyToID("_NarrativeCurvature");
    static readonly int Opacity = Shader.PropertyToID("_Opacity");

    [ContextMenu("Preview / Play Clear Sequence")]
    public void PlayClearSequence() => TryPlayClearSequence(null);
    public bool TryPlayClearSequence(Action finished) => Enqueue(clear, () =>
    {
        onClearFinished.Invoke();
        finished?.Invoke();
    });
    public void PlaySequence(MapMessage message) => Enqueue(message, null);

    public bool Enqueue(MapMessage message, Action finished)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || message?.lines == null ||
            !Array.Exists(message.lines, line => !string.IsNullOrWhiteSpace(line))) return false;
        int position = queue.FindIndex(item => item.message.priority < message.priority);
        queue.Insert(position < 0 ? queue.Count : position, (message, finished));
        playback ??= StartCoroutine(Drain());
        return true;
    }

    void Awake()
    {
        latinFont = face.font;
        latinFace = new Material(face.fontSharedMaterial);
        latinEdge = new Material(edge.fontSharedMaterial);
        baseStyle = face.fontStyle;
        latinFaceMaxSize = face.fontSizeMax;
        latinEdgeMaxSize = edge.fontSizeMax;
        auraMaterial = new Material(aura.material);
        aura.material = auraMaterial;
        display.enabled = false;
    }

    public void StopMessages()
    {
        if (playback != null) StopCoroutine(playback);
        playback = null;
        queue.Clear();
        if (display != null) display.enabled = false;
    }

    void OnDisable() => StopMessages();

    void OnDestroy()
    {
        Destroy(latinFace);
        Destroy(latinEdge);
        Destroy(auraMaterial);
        if (localizedFont == null) return;
        foreach (var atlas in localizedFont.atlasTextures) Destroy(atlas);
        Destroy(localizedFace);
        Destroy(localizedEdge);
        Destroy(localizedFont);
    }

    [ContextMenu("Preview / Play Korean Message")]
    public void PreviewKorean() => PlaySequence(new MapMessage
    {
        lines = new[] { "멈춰서 다음 움직임을 생각하세요" }
    });

    bool SelectFont(string line)
    {
        bool hangul = koreanFont != null && Array.Exists(line.ToCharArray(), c =>
            c >= '\uac00' && c <= '\ud7a3' || c >= '\u1100' && c <= '\u11ff' ||
            c >= '\u3130' && c <= '\u318f');
        if (hangul && localizedFont == null)
        {
            localizedFont = TMP_FontAsset.CreateFontAsset(koreanFont, 82, 8,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            localizedFace = localizedFont.material;
            localizedEdge = new Material(localizedFace);
        }
        var font = hangul ? localizedFont : latinFont;
        face.font = edge.font = font;
        face.fontSharedMaterial = hangul ? localizedFace : latinFace;
        edge.fontSharedMaterial = hangul ? localizedEdge : latinEdge;
        face.fontStyle = edge.fontStyle = hangul ? baseStyle & ~FontStyles.Bold : baseStyle;
        face.textWrappingMode = edge.textWrappingMode = TextWrappingModes.Normal;
        face.color = textColor;
        edge.color = edgeTint;
        var main = face.fontSharedMaterial;
        var glow = edge.fontSharedMaterial;
        main.SetFloat(Lens, curvature);
        glow.SetFloat(Lens, curvature);
        main.SetFloat("_OutlineSoftness", edgeSoftness);
        main.EnableKeyword("UNDERLAY_ON");
        main.SetColor("_UnderlayColor", shadowTint);
        main.SetFloat("_UnderlayOffsetX", shadowOffset.x);
        main.SetFloat("_UnderlayOffsetY", shadowOffset.y);
        main.SetFloat("_UnderlayDilate", .24f);
        main.SetFloat("_UnderlaySoftness", shadowSoftness);
        glow.DisableKeyword("UNDERLAY_ON");
        glow.SetFloat("_OutlineSoftness", .5f);
        glow.SetFloat("_FaceDilate", main.GetFloat("_FaceDilate") + .22f);
        face.UpdateMeshPadding();
        edge.UpdateMeshPadding();
        return hangul;
    }

    IEnumerator Drain()
    {
        yield return null;
        while (FindAnyObjectByType<SuperhotIntroSequence>() is SuperhotIntroSequence intro && intro.isActiveAndEnabled)
            yield return null;

        while (queue.Count > 0)
        {
            var item = queue[0];
            queue.RemoveAt(0);
            if (item.message.delay > 0) yield return Wait(item.message.delay, item.message.unscaled);
            for (int repeat = 0; repeat < Mathf.Max(1, item.message.repetitions); repeat++)
                foreach (string line in item.message.lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    yield return Present(line, item.message);
                }
            item.finished?.Invoke();
        }
        playback = null;
    }

    IEnumerator Present(string line, MapMessage message)
    {
        display.enabled = true;
        bool hangul = SelectFont(line);
        auraMaterial.SetFloat(Lens, curvature);
        auraMaterial.SetColor("_Core", auraTint);
        auraMaterial.SetColor("_Halo", auraOuterTint);
        auraMaterial.SetFloat("_Softness", auraSoftness);
        edge.enabled = showEdge;
        aura.enabled = showAura;
        Vector2 area = hangul ? new Vector2(hangulWidth, hangulHeight) : new Vector2(width, .56f);
        face.rectTransform.anchorMin = edge.rectTransform.anchorMin = (Vector2.one - area) * .5f;
        face.rectTransform.anchorMax = edge.rectTransform.anchorMax = (Vector2.one + area) * .5f;
        // Keep short Korean words intact while TMP wraps the spaces between them.
        face.text = edge.text = hangul && !line.Contains('<') ? KoreanWords.Replace(line, "<nobr>$0</nobr>") : line;
        face.maxVisibleWords = edge.maxVisibleWords = int.MaxValue;
        face.rectTransform.anchoredPosition = edge.rectTransform.anchoredPosition = Vector2.zero;
        face.rectTransform.localScale = edge.rectTransform.localScale = Vector3.one;
        Canvas.ForceUpdateCanvases();
        // Let the available height, rather than the Latin font cap, limit large Hangul glyphs.
        float hangulMaxSize = face.rectTransform.rect.height;
        face.fontSizeMax = hangul ? Mathf.Max(latinFaceMaxSize, hangulMaxSize) : latinFaceMaxSize;
        edge.fontSizeMax = hangul ? Mathf.Max(latinEdgeMaxSize, hangulMaxSize) : latinEdgeMaxSize;
        face.ForceMeshUpdate();
        edge.ForceMeshUpdate();
        if (message.sound != null) audioSource.PlayOneShot(message.sound);
        Vector3 size = face.textBounds.size;
        aura.rectTransform.sizeDelta = fitAuraToText
            ? new Vector2(Mathf.Max(180, size.x * auraSizeMultiplier.x), Mathf.Max(160, size.y * auraSizeMultiplier.y))
            : fixedAuraSize;
        int wordCount = Mathf.Max(1, face.textInfo.wordCount);
        float duration = Mathf.Max(.01f, message.fadeIn + message.hold + message.fadeOut);
        float elapsed = 0;
        while (elapsed < duration)
        {
            float appear = message.fadeIn > 0 ? Mathf.Clamp01(elapsed / message.fadeIn) : 1;
            float disappear = message.fadeOut > 0 ? Mathf.Clamp01((duration-elapsed) / message.fadeOut) : 1;
            float alpha = Mathf.SmoothStep(0, 1, Mathf.Min(appear, disappear));
            face.alpha = alpha;
            edge.alpha = alpha * edgeOpacity;
            auraMaterial.SetFloat(Opacity, auraOpacity * alpha);
            int shownWords = 1 + Mathf.FloorToInt(wordCount * elapsed / Mathf.Max(.1f, message.hold * .7f));
            if (message.wordByWord) face.maxVisibleWords = edge.maxVisibleWords = shownWords;
            float t = Mathf.Clamp01(elapsed / Mathf.Min(motionDuration,
                Mathf.Max(.01f, message.fadeIn + message.hold)));
            float settle = easing switch
            {
                MotionEasing.SmoothStep => Mathf.SmoothStep(0, 1, t),
                MotionEasing.CubicOut => 1 - Mathf.Pow(1 - t, 3),
                _ => Mathf.Sin(t * Mathf.PI * .5f)
            };
            float depth = Mathf.Lerp(1 - depthMovement, 1, settle);
            float scale = Mathf.Lerp(initialScale, finalScale, settle) / depth;
            float jitter = message.jitterPixels * Mathf.Sin(elapsed * 151) * Mathf.Exp(-elapsed * 8);
            Vector2 offset = initialOffset * (1 - settle);
            face.rectTransform.anchoredPosition = edge.rectTransform.anchoredPosition =
                offset + new Vector2(jitter, 0);
            face.rectTransform.localScale = edge.rectTransform.localScale = Vector3.one * scale;
            aura.rectTransform.anchoredPosition = offset * .7f;
            aura.rectTransform.localScale = Vector3.one * Mathf.Lerp(scale, 1, .6f);
            yield return null;
            elapsed += message.unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
        }
        display.enabled = false;
        if (message.gap > 0) yield return Wait(message.gap, message.unscaled);
    }

    static object Wait(float seconds, bool unscaled) => unscaled
        ? new WaitForSecondsRealtime(seconds)
        : new WaitForSeconds(seconds);
}
