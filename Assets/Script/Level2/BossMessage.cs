using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Big text shown across the screen during a boss fight, then faded out.
// Built by script, like the ArrivalScreen: no extra prefab.
public class BossMessage : MonoBehaviour
{
    [Header("Timing")]
    public float holdTime = 4.5f;
    public float fadeTime = 0.6f;

    [Header("Look")]
    public float fontSize = 54f;
    public Color textColor = new Color(1f, 0.86f, 0.45f);
    public Color bandColor = new Color(0.08f, 0f, 0.14f, 0.75f);

    CanvasGroup group;
    TextMeshProUGUI label;
    float timer;

    void Awake()
    {
        Build();
        Show("");
        group.alpha = 0f;
    }

    // An empty text hides the message
    public void Show(string text)
    {
        if (text != "") label.text = text;
        timer = text != "" ? 0f : holdTime + fadeTime;
    }

    void Update()
    {
        timer += Time.deltaTime;
        float appear = timer / 0.2f;
        float disappear = 1f - (timer - holdTime) / fadeTime;
        group.alpha = Mathf.Clamp01(Mathf.Min(appear, disappear));
    }

    void Build()
    {
        var canvasGo = new GameObject("BossMessageCanvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;                       // above the HUD, under the arrival screen
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        group = canvasGo.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        // A dark band in the upper part of the screen: the player stays visible
        Image band = new GameObject("Band", typeof(RectTransform)).AddComponent<Image>();
        band.color = bandColor;
        Place(band.rectTransform, canvasGo.transform, new Vector2(0f, 0.68f), new Vector2(1f, 0.85f));

        label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.fontSize = fontSize;
        label.fontStyle = FontStyles.Bold;
        label.color = textColor;
        label.alignment = TextAlignmentOptions.Center;
        Place(label.rectTransform, band.transform, Vector2.zero, Vector2.one);
    }

    static void Place(RectTransform rt, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
