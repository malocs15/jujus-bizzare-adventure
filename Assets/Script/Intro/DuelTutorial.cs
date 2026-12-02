using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The duel of the Intro (S2-M8). After the story boards (S3-M4), Polnareff waits without his Stand and the screen invites
// the player to summon Star Platinum and hit him. That first hit makes him summon
// Silver Chariot, and the duel starts: a checkpoint is taken then, so a Retry resumes there.
// Beating him gives level 2 (grab), then the desert is loaded.
public class DuelTutorial : MonoBehaviour
{
    enum Phase { Invite, Duel, Won }

    [Header("References")]
    public Polnareff polnareff;
    public Checkpoint duelCheckpoint;          // activated when the duel starts (activateOnTouch off)
    public CutscenePlayer introBoards;         // story boards played before the invitation (new game only)

    [Header("Screen")]
    public float bannerTime = 4f;              // real seconds

    [Header("End")]
    public string nextScene = "Level1_Desert";
    public float exitDelay = 4f;

    Phase phase = Phase.Invite;
    float bannerTimer = -1f;
    float exitTimer = -1f;
    StandController stand;

    TMP_Text banner, instructionText, keysText;
    GameObject panel;

    void Start()
    {
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        stand = player != null ? player.GetComponent<StandController>() : null;
        BuildUI();

        if (polnareff == null)
        {
            Debug.LogError("DuelTutorial: Polnareff is missing.", this);
            enabled = false;
            return;
        }
        polnareff.StandSummoned += OnStandSummoned;
        polnareff.Defeated += OnDefeated;

        GameManager gm = GameManager.Instance;
        if (gm != null && gm.PlayerLevel >= polnareff.levelGiven)
        {
            // Already beaten (loaded again with the grab): nothing left to do here
            polnareff.gameObject.SetActive(false);
            phase = Phase.Won;
            exitTimer = 0.5f;
        }
        else if (gm != null && duelCheckpoint != null && gm.LastCheckpointId == duelCheckpoint.checkpointId)
        {
            polnareff.StartDuelNow();          // Retry: no second invitation
        }
        else if (introBoards != null)
        {
            introBoards.Play(ShowInvite);      // the story first, then Polnareff's challenge
        }
        else
        {
            ShowInvite();
        }
    }

    void OnDestroy()
    {
        if (polnareff == null) return;
        polnareff.StandSummoned -= OnStandSummoned;
        polnareff.Defeated -= OnDefeated;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (GameplayMenus.IsOpen) return;

        // The keys follow what the player still has to do
        if (phase == Phase.Invite)
            keysText.text = stand != null && !stand.IsSummoned
                ? "E : invoquer Star Platinum"
                : "Approche-toi  ·  Clic gauche : frapper";

        if (bannerTimer >= 0f)
        {
            bannerTimer -= dt;
            if (bannerTimer < 0f) banner.text = "";
        }
        if (exitTimer >= 0f)
        {
            exitTimer -= dt;
            if (exitTimer < 0f && GameManager.Instance != null) GameManager.Instance.LoadScene(nextScene);
        }
    }

    void ShowInvite()
    {
        if (phase != Phase.Invite) return;
        panel.SetActive(true);
        instructionText.text = "Polnareff te provoque : frappe-le !";
        if (HUD.Instance != null) HUD.Instance.SetObjective("Frappe Polnareff.");
    }

    void OnStandSummoned()
    {
        phase = Phase.Duel;
        panel.SetActive(false);
        Banner("Silver Chariot !\n<size=55%>Esquive sa charge (saut ou pas de côté), puis frappe-le quand il est déséquilibré</size>");
        if (HUD.Instance != null)
            HUD.Instance.SetObjective("Bats Polnareff. Clic molette : le verrouiller. Esquive sa charge, frappe quand il vacille.");
        if (duelCheckpoint != null) duelCheckpoint.Activate();
    }

    void OnDefeated()
    {
        phase = Phase.Won;
        panel.SetActive(false);
        Banner("Polnareff est vaincu !\n<size=60%>Niveau 2 : Grab débloqué (clic droit)</size>");
        if (HUD.Instance != null) HUD.Instance.SetObjective("");
        exitTimer = exitDelay;
    }

    // ---------- Screen ----------

    void Banner(string text)
    {
        banner.text = text;
        bannerTimer = bannerTime;
    }

    void BuildUI()
    {
        var canvasGo = new GameObject("DuelCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;                              // under the menus and the fade
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        banner = Text(canvasGo.transform, "Banner", 64, new Vector2(0.1f, 0.62f), new Vector2(0.9f, 0.85f));
        banner.fontStyle = FontStyles.Bold;

        var panelImage = new GameObject("InvitePanel", typeof(Image)).GetComponent<Image>();
        panelImage.transform.SetParent(canvasGo.transform, false);
        Stretch(panelImage.rectTransform, new Vector2(0.25f, 0.08f), new Vector2(0.75f, 0.21f));
        panelImage.color = new Color(0f, 0f, 0f, 0.6f);
        panelImage.raycastTarget = false;
        panel = panelImage.gameObject;

        instructionText = Text(panel.transform, "Instruction", 40, new Vector2(0.02f, 0.45f), new Vector2(0.98f, 0.95f));
        keysText = Text(panel.transform, "Keys", 30, new Vector2(0f, 0.05f), new Vector2(1f, 0.45f));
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
}
