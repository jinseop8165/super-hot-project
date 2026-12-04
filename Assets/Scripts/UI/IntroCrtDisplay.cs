using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class IntroCrtDisplay : MonoBehaviour
{
    [SerializeField] private Material glassMaterial;

    private const int Width = 640;
    private const int Height = 360;
    private const int UiLayer = 5;
    private static readonly int Progress = Shader.PropertyToID("_LoadProgress");
    private static readonly int Clock = Shader.PropertyToID("_Clock");
    private static readonly int Aspect = Shader.PropertyToID("_Aspect");

    private Material glass;
    private RenderTexture phosphor;
    private GameObject surface;
    private Camera phosphorCamera;
    private Text headline;
    private Text supportingText;
    private Font localizedFont;
    private Image blackout;

    internal void Initialize(Font mainFont, Font supportingFont)
    {
        if (glassMaterial == null)
        {
            Debug.LogError("Assign the Cold CRT glass material to IntroCrtDisplay.", this);
            return;
        }

        localizedFont = supportingFont;
        glass = new Material(glassMaterial);
        phosphor = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
        {
            name = "Intro CRT phosphor mask",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            useMipMap = false
        };
        phosphor.Create();

        // Isolate the glyph source from both the intro and gameplay views.
        var source = new GameObject("CRT Glyph Camera", typeof(Camera));
        source.transform.SetParent(transform, false);
        source.transform.localPosition = new Vector3(0, 10000, 0);
        phosphorCamera = source.GetComponent<Camera>();
        phosphorCamera.clearFlags = CameraClearFlags.SolidColor;
        phosphorCamera.backgroundColor = Color.black;
        phosphorCamera.orthographic = true;
        phosphorCamera.orthographicSize = Height * .5f;
        phosphorCamera.nearClipPlane = .1f;
        phosphorCamera.farClipPlane = 2f;
        phosphorCamera.cullingMask = 1 << UiLayer;
        phosphorCamera.allowHDR = false;
        phosphorCamera.allowMSAA = false;
        phosphorCamera.depth = -100;
        phosphorCamera.targetTexture = phosphor;

        var glyphCanvas = new GameObject("CRT Glyph Source", typeof(RectTransform), typeof(Canvas));
        glyphCanvas.layer = UiLayer;
        glyphCanvas.transform.SetParent(source.transform, false);
        glyphCanvas.transform.localPosition = Vector3.forward;
        var glyphRect = (RectTransform)glyphCanvas.transform;
        glyphRect.sizeDelta = new Vector2(Width, Height);
        var canvas = glyphCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = phosphorCamera;
        headline = MakeText(glyphRect, "Phosphor headline", mainFont);
        supportingText = MakeText(glyphRect, "Phosphor supporting text", supportingFont);

        surface = new GameObject("Full-screen CRT Glass", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        surface.transform.SetParent(transform, false);
        canvas = surface.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var surfaceOpacity = surface.GetComponent<CanvasGroup>();
        surfaceOpacity.interactable = false;
        surfaceOpacity.blocksRaycasts = false;
        var picture = new GameObject("Full-screen CRT signal", typeof(RectTransform), typeof(RawImage));
        Stretch(picture.transform, surface.transform);
        var image = picture.GetComponent<RawImage>();
        image.texture = phosphor;
        image.material = glass;
        image.raycastTarget = false;
        var fade = new GameObject("CRT blackout", typeof(RectTransform), typeof(Image));
        Stretch(fade.transform, surface.transform);
        blackout = fade.GetComponent<Image>();
        blackout.color = Color.clear;
        blackout.raycastTarget = false;
    }

    internal void Present(bool visible, string title, int size, float titleY, float intensity,
        string supporting, float loadProgress, float blackoutAlpha)
    {
        if (surface == null) return;
        if (surface.activeSelf != visible) surface.SetActive(visible);
        phosphorCamera.enabled = visible && blackoutAlpha < .999f;
        if (!visible) return;

        UpdateText(headline, title, size, titleY, intensity);
        supportingText.font = loadProgress >= 0f ? headline.font : localizedFont;
        UpdateText(supportingText, supporting, loadProgress >= 0f ? 31 : 22,
            loadProgress >= 0f ? .385f : .405f, .76f);
        supportingText.fontStyle = loadProgress >= 0f ? FontStyle.Normal : FontStyle.Bold;
        glass.SetFloat(Progress, loadProgress);
        glass.SetFloat(Clock, Time.unscaledTime);
        glass.SetFloat(Aspect, (float)Screen.width / Mathf.Max(1, Screen.height));
        blackout.color = new Color(0, 0, 0, blackoutAlpha);
    }

    private static void Stretch(Transform child, Transform parent)
    {
        child.SetParent(parent, false);
        var rect = (RectTransform)child;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Text MakeText(RectTransform parent, string label, Font font)
    {
        var item = new GameObject(label, typeof(RectTransform), typeof(Text));
        item.layer = UiLayer;
        item.transform.SetParent(parent, false);
        var text = item.GetComponent<Text>();
        text.font = font;
        text.fontStyle = FontStyle.Normal;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.rectTransform.sizeDelta = new Vector2(556, 114);
        return text;
    }

    private static void UpdateText(Text text, string value, int size, float y, float intensity)
    {
        text.text = value;
        text.fontSize = size;
        text.rectTransform.anchoredPosition = new Vector2(0, (y - .5f) * Height);
        text.color = new Color(1, 1, 1, intensity);
    }

    private void OnDestroy()
    {
        if (phosphorCamera != null) phosphorCamera.targetTexture = null;
        if (phosphor != null) Destroy(phosphor);
        if (glass != null) Destroy(glass);
    }
}
