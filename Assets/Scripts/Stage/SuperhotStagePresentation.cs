using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SuperhotStagePresentation : MonoBehaviour
{
    private Image blackout;
    private TextMeshProUGUI text;

    public static SuperhotStagePresentation Create(Scene scene, TMP_FontAsset font)
    {
        var root = new GameObject("Stage Clear Presentation", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(SuperhotStagePresentation));
        SceneManager.MoveGameObjectToScene(root, scene);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var presentation = root.GetComponent<SuperhotStagePresentation>();
        var rect = (RectTransform)root.transform;
        presentation.blackout = AddLayer<Image>("Blackout", rect);
        presentation.SetBlackout(0);
        var label = AddLayer<TextMeshProUGUI>("Stage Clear Text", rect);
        if (font != null) label.font = font;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.fontSize = 216;
        label.fontSizeMin = 65;
        label.fontSizeMax = 216;
        label.enableAutoSizing = true;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.characterSpacing = 7;
        label.margin = new Vector4(70, 0, 70, 0);
        presentation.text = label;
        return presentation;
    }

    public IEnumerator FadeToBlack(float duration)
    {
        duration = Mathf.Max(0.1f, duration);
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            SetBlackout(Mathf.SmoothStep(0, 1, time / duration));
            yield return null;
        }
        SetBlackout(1);
    }

    public void LoadAndReveal(string scenePath)
    {
        DontDestroyOnLoad(gameObject);
        StartCoroutine(RevealNextStage(scenePath));
    }

    private IEnumerator RevealNextStage(string scenePath)
    {
        yield return SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
        yield return null;
        const float duration = 0.85f;
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            SetBlackout(1 - Mathf.SmoothStep(0, 1, time / duration));
            yield return null;
        }
        Destroy(gameObject);
    }

    public void PlayCredits()
    {
        text.enableAutoSizing = false;
        text.fontSize = 58;
        text.lineSpacing = 18;
        text.characterSpacing = 3;
        text.text = "<size=120>THE END</size>\n\n" +
            "DEVELOPMENT TEAM\n\nGyeongbin\nSunwoo\nJinseop\n\n" +
            "<size=34>THANK YOU FOR PLAYING</size>";
        StartCoroutine(ScrollCredits());
    }

    public void ShowLoadError()
    {
        text.enableAutoSizing = false;
        text.fontSize = 44;
        text.text = "NEXT STAGE UNAVAILABLE\nR : RESTART";
    }

    private IEnumerator ScrollCredits()
    {
        var rect = (RectTransform)transform;
        Vector2 start = Vector2.down * rect.rect.height;
        const float duration = 7f;
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            text.rectTransform.anchoredPosition = Vector2.Lerp(start, Vector2.zero, time / duration);
            yield return null;
        }
        text.rectTransform.anchoredPosition = Vector2.zero;
    }

    private void SetBlackout(float opacity) => blackout.color = new Color(0, 0, 0, opacity);

    private static T AddLayer<T>(string objectName, RectTransform parent) where T : Graphic
    {
        var item = new GameObject(objectName, typeof(RectTransform), typeof(T));
        var rect = (RectTransform)item.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var graphic = item.GetComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }
}
