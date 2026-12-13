using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Star Platinum's time stop (S2-J3). Q freezes the world (WorldTime.Scale = 0) for a few seconds:
// enemies, projectiles and traps stop, while the player, the Stand and the camera keep moving
// because they run on Time.deltaTime. Then a cooldown, shown in the HUD's level gauge slot.
// Locked until the story unlocks it (TimeStopUnlockTrigger at the entrance of the final arena).
[RequireComponent(typeof(PlayerMovement))]
public class TimeStopAbility : MonoBehaviour
{
    [Header("Time stop")]
    public float duration = 2f;
    public float cooldown = 8f;
    public bool unlocked = false;

    [Header("HUD gauge")]
    public Vector2 gaugeSize = new Vector2(240f, 14f);
    public Color readyColor = new Color(0.6f, 0.4f, 1f);
    public Color chargingColor = new Color(0.4f, 0.4f, 0.5f);
    public Color frozenTint = new Color(0.35f, 0.25f, 0.6f, 0.25f);   // screen tint while time is stopped

    public bool IsActive { get; private set; }
    public bool IsReady => unlocked && !IsActive && cooldownTimer <= 0f;

    // DIO listens to this to know if the player answered his own time stop
    public event Action Activated;

    PlayerMovement player;
    InputAction timeStopAction;
    float activeTimer;
    float cooldownTimer;

    GameObject gauge;
    Image gaugeFill;
    Image screenTint;

    void Awake()
    {
        player = GetComponent<PlayerMovement>();
    }

    void Start()
    {
        timeStopAction = InputSystem.actions.FindAction("Player/TimeStop", true);
        timeStopAction.Enable();
        BuildGauge();
        RefreshGauge();
    }

    void OnDisable()
    {
        // Never leave the world frozen (scene change, player destroyed…)
        if (IsActive) EndTimeStop();
    }

    void OnDestroy()
    {
        if (gauge != null) Destroy(gauge);
        if (screenTint != null) Destroy(screenTint.gameObject);
    }

    public void Unlock()
    {
        unlocked = true;
        RefreshGauge();
    }

    void Update()
    {
        // Player side: real Time.deltaTime, the time stop does not freeze its own timers
        float dt = Time.deltaTime;

        if (IsActive)
        {
            activeTimer -= dt;
            if (activeTimer <= 0f || player.State == PlayerState.Dead) EndTimeStop();
        }
        else if (cooldownTimer > 0f)
        {
            cooldownTimer = Mathf.Max(0f, cooldownTimer - dt);
        }

        if (timeStopAction.WasPressedThisFrame()) TryActivate();
        RefreshGauge();
    }

    public bool TryActivate()
    {
        if (!IsReady || player.State == PlayerState.Dead || Time.timeScale == 0f) return false;   // timeScale 0: paused
        IsActive = true;
        activeTimer = duration;
        WorldTime.Scale = 0f;
        Activated?.Invoke();
        return true;
    }

    void EndTimeStop()
    {
        IsActive = false;
        cooldownTimer = cooldown;
        WorldTime.Scale = 1f;
    }

    // ---------- HUD ----------

    // Gauge under the boss bar: full and bright when ready, empties while time is stopped,
    // refills during the cooldown. Hidden while the ability is locked.
    void BuildGauge()
    {
        if (HUD.Instance == null || HUD.Instance.levelGaugeSlot == null) return;
        RectTransform slot = HUD.Instance.levelGaugeSlot;

        screenTint = CreateImage("TimeStopTint", slot, frozenTint);
        RectTransform tint = screenTint.rectTransform;
        tint.anchorMin = Vector2.zero;
        tint.anchorMax = Vector2.one;
        tint.offsetMin = tint.offsetMax = Vector2.zero;
        screenTint.raycastTarget = false;

        Image back = CreateImage("TimeStopGauge", slot, new Color(0f, 0f, 0f, 0.5f));
        gauge = back.gameObject;
        RectTransform rt = back.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);    // bottom centre of the screen
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 40f);
        rt.sizeDelta = gaugeSize;

        gaugeFill = CreateImage("Fill", rt, readyColor);
        gaugeFill.rectTransform.anchorMin = Vector2.zero;
        gaugeFill.rectTransform.anchorMax = Vector2.one;
        gaugeFill.rectTransform.offsetMin = gaugeFill.rectTransform.offsetMax = Vector2.zero;
        // A white sprite is needed for Image.Type.Filled to work
        gaugeFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
        gaugeFill.type = Image.Type.Filled;
        gaugeFill.fillMethod = Image.FillMethod.Horizontal;
    }

    void RefreshGauge()
    {
        if (gauge == null) return;
        gauge.SetActive(unlocked);
        screenTint.gameObject.SetActive(IsActive);

        float fill;
        if (IsActive) fill = activeTimer / duration;                 // time left in the stop
        else if (cooldownTimer > 0f) fill = 1f - cooldownTimer / cooldown;
        else fill = 1f;
        gaugeFill.fillAmount = fill;
        gaugeFill.color = IsReady || IsActive ? readyColor : chargingColor;
    }

    static Image CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}
