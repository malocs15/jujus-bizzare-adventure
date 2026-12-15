using UnityEngine;

// Vanilla Ice (S2-J2), a boss in four phases. In his violet bubble he cannot be hurt;
// when his beige body comes out of it, he can.
// 1. Pillar corridor: Hidden (stalks), Charging, Recovering, Emerging (looks for the player: hit him).
// 2. Half health: Enraged, he stays in his bubble and chases the player to the round room.
// 3. Circling: the player is stuck in the middle while the bubble spirals in. He escapes by hanging
//    from the ceiling (CeilingGrip): the bubble misses him and Vanilla Ice is Exposed.
// 4. One health point left: Vampire. Only the sun kills him, so a wall of the room must be broken.
// Dead: the exit opens, and the LevelReward component gives level 5 (charged punch).
[RequireComponent(typeof(VanillaIceLook))]
public class VanillaIce : EnemyBase<VanillaIce.VanillaIceState>
{
    public enum VanillaIceState { Hidden, Charging, Recovering, Emerging, Enraged, Circling, Exposed, Vampire, Dead }

    [Header("Arena")]
    public BoxCollider arena;               // the pillar corridor: the fight starts when the player walks in
    public string bossName = "Vanilla Ice";
    public int beatenAtLevel = 5;           // already beaten if the player has this level

    [Header("Phase 1: hidden")]
    public float stalkSpeed = 2.5f;
    public float hiddenTime = 2.5f;         // stalking time before each charge
    public float chargeWarning = 0.8f;      // at the end of Hidden: stops and grows his mark
    [Range(0f, 1f)] public float peekChance = 0.35f;   // sometimes he looks outside without charging

    [Header("Phase 1: charging")]
    public float chargeSpeed = 16f;
    public float chargeDistance = 20f;
    public float chargeDamage = 30f;
    public float hitRadius = 1.4f;          // touches the player
    public float breakRadius = 1.2f;        // breaks pillars

    [Header("Phase 1: recovering / emerging")]
    public float recoverTime = 0.5f;
    public float emergeTime = 3f;           // the window to punch him

    [Header("Phase 2: chase to the round room")]
    [Range(0f, 1f)] public float enragedHealth = 0.5f;
    public float roarTime = 1.8f;           // head start for the player
    public float chaseSpeed = 4.5f;         // just under the player's run (5)
    public float catchUpSpeed = 12f;        // when he is far behind
    public float touchDamage = 25f;
    public float touchPause = 1.2f;         // lets the player go after a hit
    public Transform corner;                // the junction: he turns there instead of crossing the walls
    public DestructibleWall[] barriers;     // close the way until he is enraged
    public Checkpoint enragedCheckpoint;

    [Header("Phase 3: ultimate attack")]
    public CeilingGrip grip;                // above the middle of the round room
    public float trapRadius = 2.5f;
    public float circleRadius = 15f;
    public float circleTime = 10f;          // time to find the way out
    public float circleTurns = 5f;
    public float ultimateDamage = 60f;
    public float exposedTime = 12f;
    public Door gate;                       // closes behind the player

    [Header("Phase 4: vampire")]
    public float vampireSpeed = 3.8f;
    public Health[] sunWalls;               // cannot be broken before this phase
    public Door exit;

    [Header("Look")]
    public Transform voidMark;              // dark disc on the floor, always visible
    public float markWarningScale = 2f;
    public BossMessage message;

    [Header("Messages")]
    [TextArea] public string enragedText = "Vanilla Ice is angry, he will stay in his bubble!\nRUN!";
    [TextArea] public string circlingText = "Vanilla Ice will get you!\nFind a way to escape his ultimate attack";
    [TextArea] public string hintText = "Look up! Aim at the yellow light on the ceiling\nand RIGHT CLICK: your Stand will lift you";
    [TextArea] public string exposedText = "He missed you! Finish him!";
    [TextArea] public string vampireText = "Vanilla Ice is a vampire and must be killed with the sun!\nFind a way to kill him";

    float stateTimer;
    float travelled;
    float touchTimer;
    float startAngle;
    float circleProgress;
    bool fightStarted;
    bool hitPlayerThisCharge;
    Vector3 chargeDirection;
    Vector3 markBaseScale;
    Health playerHealth;
    LockOnTarget lockOn;
    SunlightWeakness sun;
    VanillaIceLook look;

    // Slower in a beam of sunlight (S2-J1)
    float SunFactor => sun != null ? sun.SpeedFactor : 1f;

    protected override void Awake()
    {
        look = GetComponent<VanillaIceLook>();
        lockOn = GetComponent<LockOnTarget>();
        sun = GetComponent<SunlightWeakness>();
        markBaseScale = voidMark.localScale;
        base.Awake();
    }

    protected override void Start()
    {
        base.Start();
        if (player != null) playerHealth = player.GetComponentInParent<Health>();

        // Already beaten before this load (Retry, Continue): no second fight, the way is open
        if (GameManager.Instance != null && GameManager.Instance.PlayerLevel >= beatenAtLevel)
        {
            foreach (DestructibleWall wall in barriers) Destroy(wall.gameObject);
            exit.Open();
            gameObject.SetActive(false);
            return;
        }
        foreach (Health wall in sunWalls) wall.Invulnerable = true;
        health.MinHealth = health.max * enragedHealth;
    }

    protected override void SetupStates()
    {
        fsm.Add(VanillaIceState.Hidden, enter: EnterHidden, tick: TickHidden);
        fsm.Add(VanillaIceState.Charging, enter: EnterCharging, tick: TickCharging);
        fsm.Add(VanillaIceState.Recovering, enter: () => stateTimer = 0f, tick: TickRecovering);
        fsm.Add(VanillaIceState.Emerging, enter: ComeOut, tick: TickEmerging);
        fsm.Add(VanillaIceState.Enraged, enter: EnterEnraged, tick: TickEnraged);
        fsm.Add(VanillaIceState.Circling, enter: EnterCircling, tick: TickCircling);
        fsm.Add(VanillaIceState.Exposed, enter: EnterExposed, tick: TickExposed);
        fsm.Add(VanillaIceState.Vampire, enter: EnterVampire, tick: TickVampire);
        fsm.Add(VanillaIceState.Dead, enter: EnterDead, tick: TickDead);
        ChangeState(VanillaIceState.Hidden);
    }

    protected override void OnDied()
    {
        ChangeState(VanillaIceState.Dead);
    }

    // ---------- Phase 1: the pillar corridor ----------

    void EnterHidden()
    {
        stateTimer = 0f;
        SetInBubble(true);
        SetMarkScale(1f);
    }

    void TickHidden()
    {
        if (!fightStarted)
        {
            steering.Brake();
            if (InsideArena(player.position)) StartFight();
            else if (PlayerPastArena()) SkipToEnraged();
            return;
        }

        stateTimer += WorldTime.DeltaTime;
        float warningStart = hiddenTime - chargeWarning;
        if (stateTimer < warningStart)
        {
            // He never leaves his corridor in this phase, even if the player runs away from it
            steering.maxSpeed = stalkSpeed * SunFactor;
            steering.Seek(arena.bounds.ClosestPoint(player.position));
            return;
        }

        // Warning: he stops and his mark grows, the player has time to step aside
        steering.Brake();
        SetMarkScale(Mathf.Lerp(1f, markWarningScale, (stateTimer - warningStart) / chargeWarning));
        if (stateTimer >= hiddenTime)
            ChangeState(Random.value < peekChance ? VanillaIceState.Emerging : VanillaIceState.Charging);
    }

    void EnterCharging()
    {
        travelled = 0f;
        hitPlayerThisCharge = false;
        chargeDirection = Flat(player.position - transform.position);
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

        BreakPillars(chargeDirection);
        if (!hitPlayerThisCharge && DistanceToPlayer <= hitRadius)
        {
            hitPlayerThisCharge = true;
            HitPlayer(chargeDamage, chargeDirection);
        }
    }

    void TickRecovering()
    {
        steering.Brake();
        stateTimer += WorldTime.DeltaTime;
        if (stateTimer >= recoverTime) ChangeState(VanillaIceState.Emerging);
    }

    void TickEmerging()
    {
        steering.Brake();
        look.FaceTowards(player.position);
        stateTimer += WorldTime.DeltaTime;
        if (health.Current <= health.MinHealth) ChangeState(VanillaIceState.Enraged);
        else if (stateTimer >= emergeTime) ChangeState(VanillaIceState.Hidden);
    }

    // ---------- Phase 2: run! ----------

    void EnterEnraged()
    {
        stateTimer = 0f;
        touchTimer = 0f;
        SetInBubble(true);
        SetMarkScale(1f);
        Say(enragedText, "Run to the middle of the round room!");
        enragedCheckpoint.Activate();

        // His rage tears down the walls that closed the way
        foreach (DestructibleWall wall in barriers)
            if (wall != null) wall.GetComponent<Health>().TakeDamage(new DamageInfo { amount = 10000f, direction = Vector3.right });
    }

    void TickEnraged()
    {
        steering.Brake();
        stateTimer += WorldTime.DeltaTime;
        look.SetRoar(1f - stateTimer / roarTime);
        if (stateTimer < roarTime) return;

        ChasePlayer(chaseSpeed, catchUpSpeed);
        if (Flat(player.position - grip.FloorPoint).magnitude < trapRadius) ChangeState(VanillaIceState.Circling);
    }

    // ---------- Phase 3: the ultimate attack ----------

    void EnterCircling()
    {
        gate.Close();
        grip.Trap();
        StartSpiral();
        Say(circlingText, "Escape the ultimate attack");
    }

    void StartSpiral()
    {
        circleProgress = 0f;
        Vector3 fromCentre = transform.position - grip.FloorPoint;
        startAngle = Mathf.Atan2(fromCentre.z, fromCentre.x);
    }

    void TickCircling()
    {
        steering.Brake();
        // Once the player is safe on the ceiling, no need to wait: the spiral closes a little faster
        circleProgress += WorldTime.DeltaTime / circleTime * (grip.IsHanging ? 1.5f : 1f);

        float radius = circleRadius * Mathf.Max(0f, 1f - circleProgress);
        float angle = startAngle + circleProgress * circleProgress * circleTurns * 2f * Mathf.PI;   // faster and faster
        Vector3 next = grip.FloorPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
        next.y = transform.position.y;
        transform.position = Vector3.MoveTowards(transform.position, next, 45f * WorldTime.DeltaTime);

        if (circleProgress < 1f) return;
        if (grip.IsHanging)
        {
            ChangeState(VanillaIceState.Exposed);
            return;
        }

        // Too late: a heavy hit, then he starts again, with a hint this time
        HitPlayer(ultimateDamage, Vector3.up);
        if (!playerHealth.IsAlive) return;
        Say(hintText, "Look up and right click");
        StartSpiral();
    }

    void EnterExposed()
    {
        grip.Release();
        ComeOut();
        health.MinHealth = 1f;
        Say(exposedText, "Finish Vanilla Ice");
    }

    void TickExposed()
    {
        steering.Brake();
        look.FaceTowards(player.position);
        stateTimer += WorldTime.DeltaTime;
        if (health.Current <= health.MinHealth) ChangeState(VanillaIceState.Vampire);
        else if (stateTimer >= exposedTime) ChangeState(VanillaIceState.Enraged);   // too slow: again
    }

    // ---------- Phase 4: the sun ----------

    void EnterVampire()
    {
        stateTimer = 0f;
        touchTimer = 0f;
        SetInBubble(true);
        Say(vampireText, "Let the sun in");

        // One point left, and only a beam of sunlight can take it
        health.MinHealth = 0f;
        health.Invulnerable = false;
        health.CanBeHurt = info => info.source != null && info.source.GetComponent<SunlightZone>() != null;
        foreach (Health wall in sunWalls) wall.Invulnerable = false;
    }

    void TickVampire()
    {
        steering.Brake();
        stateTimer += WorldTime.DeltaTime;
        look.SetRoar(1f - stateTimer / roarTime);
        if (stateTimer >= roarTime) ChasePlayer(vampireSpeed, vampireSpeed);
    }

    void EnterDead()
    {
        stateTimer = 0f;
        look.SetRoar(0f);
        look.SetOpen(true);
        exit.Open();
        Say("", "Climb the stairs to DIO");
        if (HUD.Instance != null) HUD.Instance.HideBoss();
        lockOn.enabled = false;
        voidMark.gameObject.SetActive(false);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
    }

    // Burns to ashes in the sun
    void TickDead()
    {
        steering.Brake();
        stateTimer += WorldTime.DeltaTime;
        look.SetBurn(stateTimer / look.burnTime);
        if (stateTimer >= look.burnTime) Destroy(gameObject);
    }

    // ---------- Helpers ----------

    void StartFight()
    {
        fightStarted = true;
        stateTimer = 0f;
        if (HUD.Instance != null) HUD.Instance.ShowBoss(health, bossName);
    }

    // Retry after the first phase: the player starts beyond the corridor, so does the fight
    void SkipToEnraged()
    {
        StartFight();
        health.Invulnerable = false;
        health.TakeDamage(new DamageInfo { amount = health.max });   // stops at MinHealth
        ChangeState(VanillaIceState.Enraged);
    }

    bool PlayerPastArena()
    {
        return player.position.z > arena.bounds.max.z + 1f;
    }

    void ComeOut()
    {
        stateTimer = 0f;
        SetInBubble(false);
    }

    // In the bubble: invulnerable, cannot be locked on. Outside: the beige body shows, hit him!
    void SetInBubble(bool inBubble)
    {
        look.SetOpen(!inBubble);
        health.Invulnerable = inBubble;
        lockOn.enabled = !inBubble;
    }

    void Say(string text, string objective)
    {
        if (message != null) message.Show(text);
        if (HUD.Instance != null) HUD.Instance.SetObjective(objective);
    }

    // Straight to the player, through the pillars; faster when far away so that he stays a threat
    void ChasePlayer(float nearSpeed, float farSpeed)
    {
        touchTimer -= WorldTime.DeltaTime;
        if (touchTimer > 0f) return;

        Vector3 target = player.position;
        // Only while he is still in the pillar corridor and the player has already turned
        bool cornerBetween = InsideArena(transform.position) && player.position.x > corner.position.x + 4f;
        if (cornerBetween) target = corner.position;

        Vector3 direction = Flat(target - transform.position).normalized;
        float speed = Mathf.Lerp(nearSpeed, farSpeed, Mathf.InverseLerp(8f, 25f, DistanceToPlayer)) * SunFactor;
        transform.position += direction * speed * WorldTime.DeltaTime;
        BreakPillars(direction);

        if (DistanceToPlayer > hitRadius) return;
        touchTimer = touchPause;
        HitPlayer(touchDamage, direction);
    }

    void HitPlayer(float amount, Vector3 direction)
    {
        playerHealth.TakeDamage(new DamageInfo
        {
            amount = amount,
            point = player.position + Vector3.up,
            direction = direction,
            source = gameObject
        });
    }

    void SetMarkScale(float factor)
    {
        voidMark.localScale = new Vector3(markBaseScale.x * factor, markBaseScale.y, markBaseScale.z * factor);
    }

    bool InsideArena(Vector3 point)
    {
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
            if (hit.transform.root == player.root) continue;
            if (hit.collider.GetComponentInParent<Pillar>() != null) continue;
            if (hit.normal.y > 0.7f) continue;
            return true;
        }
        return false;
    }

    void BreakPillars(Vector3 direction)
    {
        foreach (Collider c in Physics.OverlapSphere(transform.position + Vector3.up, breakRadius, ~0, QueryTriggerInteraction.Ignore))
        {
            Pillar pillar = c.GetComponentInParent<Pillar>();
            if (pillar != null) pillar.Break(direction);
        }
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
