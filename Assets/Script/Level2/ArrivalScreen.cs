using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Arrival in Cairo (S2-J5): a title card at the start of the mansion with the level reached,
// the skills it gives, and a reminder that the game was saved (GameManager saves on entering
// a new level). It stays a few seconds, then fades out. Built by script: no extra prefab.
public class ArrivalScreen : MonoBehaviour
{
    [Header("Text")]
    public string title = "CAIRO";
    public string subtitle = "DIO's mansion";

    [Header("Timing (real seconds)")]
    public float holdTime = 3f;
    public float fadeTime = 1f;

    CanvasGroup group;
    float timer;

    void Start()
    {
        // Only on arrival: after a checkpoint (Retry, Continue) the player knows where he is
        if (GameManager.Instance != null && !string.IsNullOrEmpty(GameManager.Instance.LastCheckpointId))
        {
            Destroy(gameObject);
            return;
        }
        Build();
    }

    void Update()
    {
        // Interface: real time, the card is not frozen by the pause or the time stop
        timer += Time.unscaledDeltaTime;
        if (timer < holdTime) return;
        group.alpha = 1f - (timer - holdTime) / fadeTime;
        if (timer >= holdTime + fadeTime) Destroy(gameObject);
    }

    // "Level 4 reached" and the skills unlocked so far
    static string Recap()
    {
        int level = PlayerProgression.Level;
        var skills = new List<string>();
        foreach (Skill skill in System.Enum.GetValues(typeof(Skill)))
            if (PlayerProgression.IsUnlocked(skill)) skills.Add(SkillName(skill));
        return "Level " + level + " reached\n" + string.Join(" · ", skills);
    }

    static string SkillName(Skill skill)
    {
        switch (skill)
        {
            case Skill.AssistedJump: return "Assisted jump";
            case Skill.ChargedPunch: return "Charged punch";
            default: return skill.ToString();
        }
    }

    void Build()
    {
        var canvasGo = new GameObject("ArrivalCanvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;                       // above the HUD, under the scene fade
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        group = canvasGo.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        var background = new GameObject("Background", typeof(RectTransform)).AddComponent<Image>();
        background.transform.SetParent(canvasGo.transform, false);
        background.color = new Color(0.05f, 0.02f, 0.08f, 0.85f);
        Stretch(background.rectTransform);

        AddText(canvasGo.transform, title, 110f, new Vector2(0f, 120f), new Color(1f, 0.85f, 0.3f));
        AddText(canvasGo.transform, subtitle, 48f, new Vector2(0f, 30f), Color.white);
        AddText(canvasGo.transform, Recap(), 36f, new Vector2(0f, -90f), Color.white);
        AddText(canvasGo.transform, "Game saved", 28f, new Vector2(0f, -220f), new Color(0.6f, 1f, 0.6f));
    }

    static void AddText(Transform parent, string text, float size, Vector2 position, Color color)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        RectTransform rt = label.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1600f, size * 2.6f);
        rt.anchoredPosition = position;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
