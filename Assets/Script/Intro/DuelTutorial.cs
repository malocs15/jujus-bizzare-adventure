using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The tutorial of the Intro duel (S2-M8). The whole scene first runs in slow motion
// (Time.timeScale: the player too, to see each move): one lesson at a time, shown on screen,
// done only when the player does it. Then time comes back to real speed and the duel is free.
// Lessons: move, summon the Stand, lock on, rush, dodge the lunge, counter while he is open.
// The rush and the counter each take a sixth of Polnareff's health: a third in all.
// A checkpoint is taken when the duel starts, so a Retry skips the lessons.
public class DuelTutorial : MonoBehaviour
{
    enum Lesson { Intro, Move, Summon, LockOn, Rush, Dodge, Counter, Duel, Won }

    [Header("References")]
    public Polnareff polnareff;
    public Checkpoint duelCheckpoint;          // activated when the duel starts (activateOnTouch off)

    [Header("Slow motion")]
    [Range(0.05f, 1f)] public float slowScale = 0.35f;
    public float rampTime = 0.8f;              // real seconds to slow down or speed back up

    [Header("Pacing (real seconds)")]
    public float introTime = 3f;
    public float praiseTime = 1.2f;            // "Bien !" between two lessons
    public float lungeDelay = 1.5f;            // time to read the dodge lesson before the lunge
    public float moveDistance = 2.5f;

    [Header("End")]
    public string nextScene = "Level1_Desert";
    public float exitDelay = 4f;

    Lesson lesson = Lesson.Intro;
    float lessonTimer;                         // real time
    float praiseTimer = -1f;
    float lungeTimer = -1f;
    float exitTimer = -1f;
    float timeScale = 1f;
    float baseFixedDeltaTime;
    bool slow;
    bool timeRestored = true;                  // back to 1 and written once: stop touching the time scale
    float bannerTimer = -1f;
    Vector3 moveStart;

    PlayerMovement player;
    StandController stand;
    CameraLockOn lockOn;

    TMP_Text banner, stepText, instructionText, keysText;
    GameObject panel;
    Image tint;

    static readonly Lesson[] Steps = { Lesson.Move, Lesson.Summon, Lesson.LockOn, Lesson.Rush, Lesson.Dodge, Lesson.Counter };

    void Start()
    {
        baseFixedDeltaTime = Time.fixedDeltaTime;
        player = FindFirstObjectByType<PlayerMovement>();
        stand = player != null ? player.GetComponent<StandController>() : null;
        if (Camera.main != null) lockOn = Camera.main.GetComponent<CameraLockOn>();
        BuildUI();

        if (polnareff == null || player == null)
        {
            Debug.LogError("DuelTutorial: Polnareff or the player is missing.", this);
            enabled = false;
            return;
        }
        polnareff.LungeFinished += OnLungeFinished;
        polnareff.Defeated += OnDefeated;

        GameManager gm = GameManager.Instance;
        if (gm != null && gm.PlayerLevel >= polnareff.levelGiven)
        {
            // Already beaten (loaded again with the grab): nothing left to do here
            polnareff.gameObject.SetActive(false);
            Go(Lesson.Won);
            exitTimer = 0.5f;
        }
        else if (gm != null && duelCheckpoint != null && gm.LastCheckpointId == duelCheckpoint.checkpointId)
        {
            // Retry after the lessons: no second lesson, the duel resumes at two thirds of his health
            polnareff.SkipGuided(polnareff.Health.max * 2f / 3f);
            StartDuel(false);
        }
        else
        {
            Banner("Polnareff te défie !\n<size=60%>Le temps ralentit : apprends les bases du combat</size>");
            slow = true;
        }
    }

    void OnDestroy()
    {
        if (polnareff != null)
        {
            polnareff.LungeFinished -= OnLungeFinished;
            polnareff.Defeated -= OnDefeated;
        }
        // Never leave the next scene in slow motion
        if (baseFixedDeltaTime > 0f) Time.fixedDeltaTime = baseFixedDeltaTime;
        if (!GameplayMenus.IsOpen) Time.timeScale = 1f;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        UpdateTimeScale(dt);
        if (GameplayMenus.IsOpen) return;

        if (bannerTimer >= 0f)
        {
            bannerTimer -= dt;
            if (bannerTimer < 0f) banner.text = "";
        }

        lessonTimer += dt;
        if (praiseTimer >= 0f)
        {
            praiseTimer -= dt;
            if (praiseTimer < 0f) Go(lesson + 1);
            return;
        }

        switch (lesson)
        {
            case Lesson.Intro:
                if (lessonTimer >= introTime) Go(Lesson.Move);
                break;
            case Lesson.Move:
                if (Flat(player.transform.position - moveStart).magnitude >= moveDistance) Praise();
                break;
            case Lesson.Summon:
                if (stand != null && stand.IsSummoned) Praise();
                break;
            case Lesson.LockOn:
                if (lockOn != null && lockOn.Current != null && lockOn.Current.GetComponentInParent<Polnareff>() == polnareff) Praise();
                break;
            case Lesson.Rush:
            case Lesson.Counter:
                if (polnareff.Health.Current <= polnareff.GuidedFloor + 0.01f) Praise();
                break;
            case Lesson.Dodge:
                if (lungeTimer >= 0f)
                {
                    lungeTimer -= dt;
                    if (lungeTimer < 0f) polnareff.GuidedLunge();
                }
                break;
        }

        if (exitTimer >= 0f)
        {
            exitTimer -= dt;
            if (exitTimer < 0f && GameManager.Instance != null) GameManager.Instance.LoadScene(nextScene);
        }
    }

    // ---------- Lessons ----------

    void Go(Lesson next)
    {
        lesson = next;
        lessonTimer = 0f;
        praiseTimer = -1f;
        float sixth = polnareff != null ? polnareff.Health.max / 6f : 0f;

        switch (next)
        {
            case Lesson.Move:
                moveStart = player.transform.position;
                Show(next, "Déplace-toi", "ZQSD / WASD  ·  Maj : courir");
                break;
            case Lesson.Summon:
                Show(next, "Invoque Star Platinum", "E");
                break;
            case Lesson.LockOn:
                Show(next, "Verrouille Polnareff avec la caméra", "Clic molette");
                break;
            case Lesson.Rush:
                polnareff.GuidedFloor = polnareff.Health.max - sixth;
                Show(next, "Approche-toi et frappe : le rush de Star Platinum", "Clic gauche");
                break;
            case Lesson.Dodge:
                Show(next, "Silver Chariot va charger : quand sa rapière rougit, sors de sa ligne", "Espace : sauter  ·  Maj + direction : s'écarter");
                lungeTimer = lungeDelay;
                break;
            case Lesson.Counter:
                polnareff.GuidedFloor = polnareff.Health.max - 2f * sixth;
                Show(next, "Il est déséquilibré : contre-attaque !", "Clic gauche");
                break;
            case Lesson.Duel:
                StartDuel(true);
                break;
            case Lesson.Won:
                HidePanel();
                break;
        }
    }

    void Praise()
    {
        praiseTimer = praiseTime;
        instructionText.text = "<color=#7CFF8A>Bien !</color>";
        keysText.text = "";
    }

    void OnLungeFinished(bool dodged)
    {
        if (lesson != Lesson.Dodge) return;
        if (dodged)
        {
            Praise();                         // he stays open (Stunned) for the counter lesson
            return;
        }
        // Failed: he comes back to guard, the lesson starts again
        instructionText.text = "<color=#FF7A6A>Raté !</color> Attends le rouge, puis saute ou écarte-toi";
        lungeTimer = lungeDelay;
    }

    void StartDuel(bool announce)
    {
        lesson = Lesson.Duel;
        slow = false;
        HidePanel();
        if (announce) Banner("Le temps reprend son cours.\n<size=70%>Duel !</size>");
        if (HUD.Instance != null) HUD.Instance.SetObjective("Bats Polnareff : esquive sa charge, puis frappe-le quand il est déséquilibré.");
        if (duelCheckpoint != null) duelCheckpoint.Activate();
        if (polnareff.IsGuided) polnareff.BeginDuel();
    }

    void OnDefeated()
    {
        lesson = Lesson.Won;
        slow = false;
        HidePanel();
        Banner("Polnareff est vaincu !\n<size=60%>Niveau 2 : Grab débloqué (clic droit)</size>");
        if (HUD.Instance != null) HUD.Instance.SetObjective("");
        exitTimer = exitDelay;
    }

    // ---------- Slow motion ----------

    void UpdateTimeScale(float dt)
    {
        if (slow) timeRestored = false;
        if (timeRestored) return;             // real speed: the time scale belongs to the rest of the game again
        timeScale = Mathf.MoveTowards(timeScale, slow ? slowScale : 1f, dt * (1f - slowScale) / rampTime);
        if (tint != null) tint.color = new Color(0.35f, 0.55f, 1f, 0.12f * Mathf.InverseLerp(1f, slowScale, timeScale));
        if (GameplayMenus.IsOpen) return;     // the pause menu and game over own the time scale
        Time.timeScale = timeScale;
        Time.fixedDeltaTime = baseFixedDeltaTime * timeScale;
        if (!slow && timeScale >= 1f) timeRestored = true;
    }

    // ---------- Screen ----------

    void Show(Lesson step, string instruction, string keys)
    {
        int index = System.Array.IndexOf(Steps, step) + 1;
        panel.SetActive(true);
        stepText.text = "LEÇON " + index + " / " + Steps.Length;
        instructionText.text = instruction;
        keysText.text = keys;
        banner.text = "";
    }

    void HidePanel()
    {
        if (panel != null) panel.SetActive(false);
    }

    void Banner(string text)
    {
        banner.text = text;
        bannerTimer = 3.5f;                    // real seconds, whatever the time scale
    }

    void BuildUI()
    {
        var canvasGo = new GameObject("TutorialCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;                              // under the menus and the fade
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Cold tint over the screen while time is slowed
        tint = new GameObject("SlowTint", typeof(Image)).GetComponent<Image>();
        tint.transform.SetParent(canvasGo.transform, false);
        Stretch(tint.rectTransform, Vector2.zero, Vector2.one);
        tint.raycastTarget = false;
        tint.color = Color.clear;

        banner = Text(canvasGo.transform, "Banner", 64, new Vector2(0.1f, 0.62f), new Vector2(0.9f, 0.85f));
        banner.fontStyle = FontStyles.Bold;

        var panelImage = new GameObject("LessonPanel", typeof(Image)).GetComponent<Image>();
        panelImage.transform.SetParent(canvasGo.transform, false);
        Stretch(panelImage.rectTransform, new Vector2(0.22f, 0.08f), new Vector2(0.78f, 0.24f));
        panelImage.color = new Color(0f, 0f, 0f, 0.6f);
        panelImage.raycastTarget = false;
        panel = panelImage.gameObject;

        stepText = Text(panel.transform, "Step", 24, new Vector2(0f, 0.72f), new Vector2(1f, 0.95f));
        stepText.color = new Color(0.75f, 0.8f, 1f);
        instructionText = Text(panel.transform, "Instruction", 38, new Vector2(0.02f, 0.35f), new Vector2(0.98f, 0.75f));
        keysText = Text(panel.transform, "Keys", 30, new Vector2(0f, 0.05f), new Vector2(1f, 0.35f));
        keysText.color = new Color(1f, 0.85f, 0.3f);
        panel.SetActive(false);
    }

    static TMP_Text Text(Transform parent, string name, float size, Vector2 min, Vector2 max)
    {
        var text = new GameObject(name, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        Stretch(text.rectTransform, min, max);
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        text.text = "";
        return text;
    }

    static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
