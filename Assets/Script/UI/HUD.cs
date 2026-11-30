using TMPro;
using UnityEngine;
using UnityEngine.UI;

// On-screen HUD: health, Stand energy, level, boss bar and objective.
// Spawned by the GameManager in gameplay scenes. Every element updates on events, not in Update.
public class HUD : MonoBehaviour
{
    public static HUD Instance { get; private set; }

    [Header("Player")]
    [SerializeField] Image healthFill;
    [SerializeField] Image energyFill;
    [SerializeField] TMP_Text levelText;

    [Header("Boss")]
    [SerializeField] GameObject bossPanel;
    [SerializeField] Image bossFill;
    [SerializeField] TMP_Text bossNameText;

    [Header("Objective")]
    [SerializeField] TMP_Text objectiveText;

    [Header("Level gauge")]
    public RectTransform levelGaugeSlot;   // noise or heat (desert), time stop cooldown (mansion)

    Health playerHealth;
    StandCombat stand;
    Health boss;

    void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        bossPanel.SetActive(false);
        objectiveText.text = "";
    }

    void Start()
    {
        if (Instance != this) return;

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        GameObject player = movement != null ? movement.gameObject : null;
        if (player != null)
        {
            playerHealth = player.GetComponentInChildren<Health>();
            stand = player.GetComponentInChildren<StandCombat>();
        }
        if (playerHealth != null)
        {
            playerHealth.Changed += ShowHealth;
            ShowHealth(playerHealth.Current, playerHealth.max);
        }
        if (stand != null)
        {
            stand.EnergyChanged += ShowEnergy;
            ShowEnergy(stand.Energy, stand.maxEnergy);
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.LevelUp += ShowLevel;
            ShowLevel(GameManager.Instance.PlayerLevel);
        }
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        if (playerHealth != null) playerHealth.Changed -= ShowHealth;
        if (stand != null) stand.EnergyChanged -= ShowEnergy;
        if (GameManager.Instance != null) GameManager.Instance.LevelUp -= ShowLevel;
        ForgetBoss();
    }

    // A boss calls this when its fight starts: HUD.Instance.ShowBoss(health, "Pet Shop");
    public void ShowBoss(Health bossHealth, string bossName)
    {
        ForgetBoss();
        boss = bossHealth;
        boss.Changed += ShowBossHealth;
        boss.Died += HideBoss;
        bossNameText.text = bossName;
        ShowBossHealth(boss.Current, boss.max);
        bossPanel.SetActive(true);
    }

    public void HideBoss()
    {
        ForgetBoss();
        bossPanel.SetActive(false);
    }

    public void SetObjective(string text)
    {
        objectiveText.text = text;
    }

    void ForgetBoss()
    {
        if (boss == null) return;
        boss.Changed -= ShowBossHealth;
        boss.Died -= HideBoss;
        boss = null;
    }

    void ShowHealth(float current, float max) => healthFill.fillAmount = Ratio(current, max);
    void ShowEnergy(float current, float max) => energyFill.fillAmount = Ratio(current, max);
    void ShowBossHealth(float current, float max) => bossFill.fillAmount = Ratio(current, max);
    void ShowLevel(int level) => levelText.text = "Lv " + level;

    static float Ratio(float current, float max) => max > 0f ? current / max : 0f;
}