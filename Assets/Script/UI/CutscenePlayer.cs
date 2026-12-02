using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Story boards (S3-M4): full-screen fixed panels with text, one key press per board.
// Space, Enter or a click: next board. Tab: skip them all. While they show, the player
// and the camera do not react (their scripts are switched off), and the world keeps waiting.
// Reusable for the ending boards: fill the boards in the inspector and call Play(onFinished).
public class CutscenePlayer : MonoBehaviour
{
    [Serializable]
    public class Board
    {
        public string title;                  // small caption above the text (place, moment)
        [TextArea(3, 6)] public string text;
        public Sprite image;                  // optional illustration, shown above the text
        public Color background = new Color(0.05f, 0.04f, 0.08f);
    }

    public Board[] boards;
    public float fadeTime = 0.35f;            // real seconds

    public bool IsPlaying { get; private set; }

    Action onFinished;
    int index;
    float fade;                               // 0 -> 1 when a board appears
    CanvasGroup group;
    Image backgroundImage, illustration;
    TMP_Text titleText, bodyText, counterText;
    Behaviour[] frozen;                       // player and camera scripts switched off meanwhile
    bool unfreezePending;                     // boards closed: give control back on the next frame
    int closedFrame;
    bool menuWasOpen;

    public void Play(Action finished)
    {
        if (IsPlaying || unfreezePending) return;     // already showing: one set of boards at a time
        onFinished = finished;
        if (boards == null || boards.Length == 0)
        {
            Finish();
            return;
        }
        if (group == null) BuildUI();
        Freeze(true);
        IsPlaying = true;
        group.gameObject.SetActive(true);
        Show(0);
    }

    void Update()
    {
        if (unfreezePending && Time.frameCount > closedFrame) GiveControlBack();

        // Not while a menu is open, nor on the frame it closes (its key must not also turn a board)
        bool menuOpen = GameplayMenus.IsOpen;
        bool skipFrame = menuOpen || menuWasOpen;
        menuWasOpen = menuOpen;
        if (!IsPlaying || skipFrame) return;

        fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));
        group.alpha = index == 0 ? fade : 1f;                     // the first board fades in from the game
        bodyText.alpha = titleText.alpha = fade;

        // Behind the scene fade-in, keys would turn boards nobody has seen yet
        SceneFlow flow = GameManager.Instance != null ? GameManager.Instance.GetComponent<SceneFlow>() : null;
        if (flow != null && flow.IsLoading) return;

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
        {
            Finish();
            return;
        }
        bool next = (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                    || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        if (!next) return;

        if (fade < 1f) fade = 1f;                                 // first press: finish the fade
        else if (index + 1 < boards.Length) Show(index + 1);
        else Finish();
    }

    void Show(int i)
    {
        index = i;
        fade = 0f;
        Board board = boards[i];
        backgroundImage.color = board.background;
        titleText.text = board.title;
        bodyText.text = board.text;
        illustration.sprite = board.image;
        illustration.gameObject.SetActive(board.image != null);
        // With an illustration, the text moves under it
        RectTransform body = bodyText.rectTransform;
        body.anchorMin = new Vector2(0.07f, 0.06f);
        body.anchorMax = new Vector2(0.93f, board.image != null ? 0.4f : 0.76f);
        counterText.text = (i + 1) + " / " + boards.Length + "     Espace : suivant  ·  Tab : passer";
    }

    void Finish()
    {
        IsPlaying = false;
        if (group != null) group.gameObject.SetActive(false);
        // One frame later: the key that closed the boards must not also make the player jump or punch
        unfreezePending = true;
        closedFrame = Time.frameCount;
    }

    void GiveControlBack()
    {
        unfreezePending = false;
        Freeze(false);
        // Switching the camera off unlocked the cursor (ThirdPersonCamera.OnDisable): lock it again
        if (!GameplayMenus.IsOpen)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        Action finished = onFinished;
        onFinished = null;
        finished?.Invoke();
    }

    void OnDisable()
    {
        if (unfreezePending) GiveControlBack();   // never leave the player frozen
    }

    // The player must not walk, summon or punch behind the boards
    void Freeze(bool on)
    {
        if (on)
        {
            PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
            Camera cam = Camera.main;
            var list = new System.Collections.Generic.List<Behaviour>();
            if (player != null)
            {
                list.Add(player);
                list.Add(player.GetComponent<StandController>());
                list.Add(player.GetComponent<StandCombat>());
                list.Add(player.GetComponent<StandGrab>());
            }
            if (cam != null)
            {
                list.Add(cam.GetComponent<ThirdPersonCamera>());
                list.Add(cam.GetComponent<CameraLockOn>());
            }
            list.RemoveAll(b => b == null || !b.enabled);
            frozen = list.ToArray();
        }
        if (frozen == null) return;
        foreach (Behaviour b in frozen)
            if (b != null) b.enabled = !on;
        if (!on) frozen = null;
    }

    void OnDestroy()
    {
        Freeze(false);
    }

    void BuildUI()
    {
        var canvasGo = new GameObject("CutsceneCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;                          // over the HUD (10), under the menus (100) and the fade
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = canvasGo.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        backgroundImage = NewImage(canvasGo.transform, "Background", Vector2.zero, Vector2.one, Color.black);

        // The board itself: a pale frame around a dark panel, like a manga page
        NewImage(canvasGo.transform, "Frame", new Vector2(0.08f, 0.1f), new Vector2(0.92f, 0.9f), new Color(0.92f, 0.9f, 0.85f));
        Image panel = NewImage(canvasGo.transform, "Panel", new Vector2(0.09f, 0.115f), new Vector2(0.91f, 0.885f), new Color(0.1f, 0.08f, 0.14f));

        illustration = NewImage(panel.transform, "Illustration", new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.95f), Color.white);
        illustration.preserveAspect = true;

        titleText = NewText(panel.transform, "Title", 34, new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.92f));
        titleText.color = new Color(0.78f, 0.62f, 1f);
        titleText.fontStyle = FontStyles.Bold | FontStyles.Italic;
        bodyText = NewText(panel.transform, "Text", 46, new Vector2(0.07f, 0.12f), new Vector2(0.93f, 0.76f));
        counterText = NewText(canvasGo.transform, "Counter", 24, new Vector2(0.1f, 0.02f), new Vector2(0.9f, 0.09f));
        counterText.color = new Color(1f, 1f, 1f, 0.6f);
        counterText.alignment = TextAlignmentOptions.Right;
        canvasGo.SetActive(false);
    }

    static Image NewImage(Transform parent, string name, Vector2 min, Vector2 max, Color color)
    {
        var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        Stretch(image.rectTransform, min, max);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static TMP_Text NewText(Transform parent, string name, float size, Vector2 min, Vector2 max)
    {
        var text = new GameObject(name, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        Stretch(text.rectTransform, min, max);
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
