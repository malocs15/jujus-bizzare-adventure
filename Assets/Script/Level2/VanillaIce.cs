using UnityEngine;

// Vanilla Ice (S2-J2): hides in his own void, invisible while he moves. Only a dark mark on the
// floor gives him away. He charges in a straight line, breaking the pillars on his way, then
// emerges for a moment: that is the only time he can be hurt (Health.Invulnerable otherwise).
// The fight: dodge the charge, then punch him while he emerges.
// Hidden: stalks the player, then grows his mark (warning). Charging: straight line.
// Recovering: short stop at the end of the charge. Emerging: visible and vulnerable.
// Dead: the level reward (LevelReward component) gives level 5, the charged punch.
public class VanillaIce : EnemyBase<VanillaIce.VanillaIceState>
{
    public enum VanillaIceState { Hidden, Emerging, Charging, Recovering, Dead }

    [Header("Arena")]
    public BoxCollider arena;               // the fight starts when the player walks in
    public string bossName = "Vanilla Ice";
    public int beatenAtLevel = 5;           // already beaten if the player has this level

    [Header("Hidden")]
    public float stalkSpeed = 2.5f;
    public float hiddenTime = 2.5f;         // stalking time before each charge
    public float chargeWarning = 0.8f;      // at the end of Hidden: stops and grows his mark

    [Header("Charging")]
    public float chargeSpeed = 16f;
    public float chargeDistance = 30f;
    public float chargeDamage = 30f;
    public float hitRadius = 1.4f;          // touches the player
    public float breakRadius = 1.2f;        // breaks pillars

    [Header("Recovering / Emerging")]
    public float recoverTime = 0.5f;
    public float emergeTime = 3f;           // the window to punch him

    [Header("Look")]
    public Renderer body;                   // hidden while he is in the void
    public Transform voidMark;              // dark disc on the floor, always visible
    public float markWarningScale = 2f;

    float stateTimer;
    float travelled;
    bool fightStarted;
    bool hitPlayerThisCharge;
    Vector3 chargeDirection;
    Vector3 markBaseScale;
    Health playerHealth;
    LockOnTarget lockOn;
    SunlightWeakness sun;

    // Slower in a beam of sunlight (S2-J1)
    float SunFactor => sun != null ? sun.SpeedFactor : 1f;

    protected override void Start()
    {
        base.Start();
        lockOn = GetComponent<LockOnTarget>();
        sun = GetComponent<SunlightWeakness>();
        if (voidMark != null) markBaseScale = voidMark.localScale;
        if (player != null) playerHealth = player.GetComponentInParent<Health>();

        // Already beaten before this load (Retry, Continue): no second fight
        if (GameManager.Instance != null && GameManager.Instance.PlayerLevel >= beatenAtLevel)
        {
            gameObject.SetActive(false);
            return;
        }
        SetVisible(false);
    }

    protected override void SetupStates()
    {
        fsm.Add(VanillaIceState.Hidden, enter: EnterHidden, tick: TickHidden);
        fsm.Add(VanillaIceState.Charging, enter: EnterCharging, tick: TickCharging);
        fsm.Add(VanillaIceState.Recovering, enter: () => stateTimer = 0f, tick: TickRecovering);
        fsm.Add(VanillaIceState.Emerging, enter: EnterEmerging, tick: TickEmerging, exit: () => SetVisible(false));
        fsm.Add(VanillaIceState.Dead, enter: EnterDead, tick: TickDead);
        ChangeState(VanillaIceState.Hidden);
    }

    protected override void OnDied()
    {
        ChangeState(VanillaIceState.Dead);
    }

    // ---------- States ----------

    void EnterHidden()
    {
        stateTimer = 0f;
        SetVisible(false);
    }

    void TickHidden()
    {
        if (!fightStarted)
        {
            steering.Brake();
            if (PlayerInArena()) StartFight();
            return;
        }

        stateTimer += WorldTime.DeltaTime;
        float warningStart = hiddenTime - chargeWarning;
        if (stateTimer < warningStart)
        {
            steering.maxSpeed = stalkSpeed * SunFactor;
            // He never leaves his corridor, even if the player runs away from it
            steering.Seek(arena != null ? arena.bounds.ClosestPoint(player.position) : player.position);
            return;
        }

        // Warning: he stops and his mark grows, the player has time to step aside
        steering.Brake();
        float t = Mathf.Clamp01((stateTimer - warningStart) / chargeWarning);
        SetMarkScale(Mathf.Lerp(1f, markWarningScale, t));
        if (stateTimer >= hiddenTime) ChangeState(VanillaIceState.Charging);
    }

    void EnterCharging()
    {
        travelled = 0f;
        hitPlayerThisCharge = false;
        chargeDirection = player.position - transform.position;
        chargeDirection.y = 0f;
        chargeDirection = chargeDirection.sqrMagnitude > 0.01f ? chargeDirection.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(chargeDirection);
        SetMarkScale(1f);
    }

    // Moved by hand, not by the SteeringAgent: a charge ignores obstacles and goes straight
    void TickCharging()
    {
        steering.Brake();
        float step = chargeSpeed * SunFactor * WorldTime.DeltaTime;
        Vector3 next = transform.position + chargeDirection * step;

        if (travelled >= chargeDistance || !InsideArena(next) || WallAhead(step))
        {
            ChangeState(VanillaIceState.Recovering);
            return;
        }
        transform.position = next;
        travelled += step;

        BreakPillars();
        TryHitPlayer();
    }

    void TickRecovering()
    {
        steering.Brake();
        stateTimer += WorldTime.DeltaTime;
        if (stateTimer >= recoverTime) ChangeState(VanillaIceState.Emerging);
    }

    void EnterEmerging()
    {
        stateTimer = 0f;
        SetVisible(true);
    }

    void TickEmerging()
    {
        steering.Brake();
        stateTimer += WorldTime.DeltaTime;
        if (stateTimer >= emergeTime) ChangeState(VanillaIceState.Hidden);
    }

    void EnterDead()
    {
        SetVisible(true);
        if (HUD.Instance != null) HUD.Instance.HideBoss();
        if (lockOn != null) lockOn.enabled = false;
        if (voidMark != null) voidMark.gameObject.SetActive(false);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        Destroy(gameObject, 3f);
    }

    // Sinks back into the floor
    void TickDead()
    {
        steering.Brake();
        transform.position += Vector3.down * 0.6f * WorldTime.DeltaTime;
    }

    // ---------- Helpers ----------

    void StartFight()
    {
        fightStarted = true;
        stateTimer = 0f;
        if (HUD.Instance != null) HUD.Instance.ShowBoss(health, bossName);
    }

    // Invisible and invulnerable in the void; visible, vulnerable and lockable when he emerges
    void SetVisible(bool visible)
    {
        if (body != null) body.enabled = visible;
        health.Invulnerable = !visible;
        if (lockOn != null) lockOn.enabled = visible;
    }

    void SetMarkScale(float factor)
    {
        if (voidMark != null) voidMark.localScale = new Vector3(markBaseScale.x * factor, markBaseScale.y, markBaseScale.z * factor);
    }

    bool PlayerInArena()
    {
        if (player == null || arena == null) return false;
        return InsideArena(player.position);
    }

    bool InsideArena(Vector3 point)
    {
        if (arena == null) return true;
        Bounds b = arena.bounds;
        return point.x > b.min.x && point.x < b.max.x && point.z > b.min.z && point.z < b.max.z;
    }

    // A real wall stops the charge; pillars do not (they break), nor do the floor and the player
    bool WallAhead(float step)
    {
        Vector3 origin = transform.position + Vector3.up;
        foreach (RaycastHit hit in Physics.SphereCastAll(origin, 0.5f, chargeDirection, step + 0.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (player != null && hit.transform.root == player.root) continue;
            if (hit.collider.GetComponentInParent<Pillar>() != null) continue;
            if (hit.normal.y > 0.7f) continue;
            return true;
        }
        return false;
    }

    void BreakPillars()
    {
        foreach (Collider c in Physics.OverlapSphere(transform.position + Vector3.up, breakRadius, ~0, QueryTriggerInteraction.Ignore))
        {
            Pillar pillar = c.GetComponentInParent<Pillar>();
            if (pillar != null) pillar.Break(chargeDirection);
        }
    }

    void TryHitPlayer()
    {
        if (hitPlayerThisCharge || playerHealth == null || DistanceToPlayer > hitRadius) return;
        hitPlayerThisCharge = true;
        playerHealth.TakeDamage(new DamageInfo
        {
            amount = chargeDamage,
            point = player.position + Vector3.up,
            direction = chargeDirection,
            source = gameObject
        });
    }
}
