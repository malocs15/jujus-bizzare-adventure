using UnityEngine;

// Pet Shop (S2-M6): the ice falcon, boss of the desert. It flies above the arena pillars,
// out of reach of the Stand. The only way to bring it down is the parry: punch one of its
// icicles back at it (Projectile.Deflect aims at the shooter). Stunned, it falls to the ground
// and can be punched. Fought entirely with the lock-on: no manual aiming needed.
// Circling: flies around the arena. Volley: hovers and fires icicles at the player.
// Dive: dives at the player. Stunned: on the ground, vulnerable. Dead: gives level 4 (assisted jump).
public class PetShop : EnemyBase<PetShop.PetShopState>
{
    public enum PetShopState { Waiting, Circling, Volley, Dive, Stunned, Dead }

    [Header("Arena")]
    public BoxCollider arena;                  // the fight starts when the player walks in
    public float flightHeight = 11f;           // above the arena floor, higher than the pillars
    public float circleRadius = 15f;
    public float circleSpeed = 7f;
    public float circleTime = 4f;              // before each attack

    [Header("Volley")]
    public Projectile icicle;
    public int iciclesPerVolley = 3;
    public float volleyInterval = 0.7f;
    public float volleyRecover = 1.5f;         // keeps hovering after the last icicle: time for a parried one to come back

    [Header("Dive")]
    public int volleysBeforeDive = 2;
    public float diveWindup = 0.7f;            // hovers and screeches before diving
    public float diveSpeed = 18f;
    public float diveDamage = 25f;
    public float diveHitRadius = 1.8f;

    [Header("Stunned")]
    public float stunTime = 4f;
    public float fallSpeed = 12f;

    [Header("Reward")]
    public int levelGiven = 4;                 // assisted jump
    public LevelExit exit;                     // locked until Pet Shop is beaten
    public Checkpoint checkpoint;              // activated when it dies, so the save keeps level 4
    public string bossName = "Pet Shop";

    [Header("Look")]
    public Transform leftWing;
    public Transform rightWing;
    public Transform muzzle;                   // where icicles leave the beak

    float stateTimer;
    float circleAngle;
    int icicleCount;
    int volleyCount;
    bool diveHitDone;
    Vector3 diveTarget;
    float wingTime;
    LockOnTarget lockOn;
    Health playerHealth;

    Vector3 ArenaCentre => arena != null ? arena.bounds.center : transform.position;
    float FloorY => arena != null ? arena.bounds.min.y : 0f;

    protected override void Start()
    {
        base.Start();
        steering.planar = false;                   // it flies
        steering.eyeHeight = 0f;
        lockOn = GetComponent<LockOnTarget>();
        if (player != null) playerHealth = player.GetComponent<Health>();

        // Already beaten before this load (Retry, Continue): no second fight, the exit is open
        if (GameManager.Instance != null && GameManager.Instance.PlayerLevel >= levelGiven)
        {
            if (exit != null) exit.locked = false;
            gameObject.SetActive(false);
            return;
        }
        if (exit != null) exit.locked = true;
        health.CanBeHurt = CanBeHurt;
        health.Damaged += OnDamaged;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (health != null) health.Damaged -= OnDamaged;
    }

    protected override void SetupStates()
    {
        fsm.Add(PetShopState.Waiting, tick: TickWaiting);
        fsm.Add(PetShopState.Circling, enter: () => stateTimer = 0f, tick: TickCircling);
        fsm.Add(PetShopState.Volley, enter: EnterVolley, tick: TickVolley);
        fsm.Add(PetShopState.Dive, enter: EnterDive, tick: TickDive);
        fsm.Add(PetShopState.Stunned, enter: () => stateTimer = 0f, tick: TickStunned);
        fsm.Add(PetShopState.Dead, enter: EnterDead, tick: TickDead);
        ChangeState(PetShopState.Waiting);
    }

    protected override void Update()
    {
        base.Update();
        FlapWings();
    }

    // ---------- Damage ----------

    // In the air, only a deflected icicle can hurt it (anything else bounces off).
    // On the ground (stunned), every hit counts.
    bool CanBeHurt(DamageInfo info)
    {
        return State == PetShopState.Stunned || IsDeflectedIcicle(info);
    }

    // A parried icicle knocks it out of the air
    void OnDamaged(DamageInfo info)
    {
        if (State != PetShopState.Stunned && State != PetShopState.Dead && IsDeflectedIcicle(info))
            ChangeState(PetShopState.Stunned);
    }

    // Projectile hits carry the projectile itself as source (Projectile.OnHit)
    static bool IsDeflectedIcicle(DamageInfo info)
    {
        Projectile projectile = info.source != null ? info.source.GetComponent<Projectile>() : null;
        return projectile != null && projectile.WasDeflected;
    }

    protected override void OnDied()
    {
        ChangeState(PetShopState.Dead);
    }

    // ---------- States ----------

    void TickWaiting()
    {
        steering.Brake();
        if (player == null || arena == null) return;
        Vector3 p = player.position;
        if (arena.bounds.Contains(new Vector3(p.x, arena.bounds.center.y, p.z)))
        {
            if (HUD.Instance != null) HUD.Instance.ShowBoss(health, bossName);
            ChangeState(PetShopState.Circling);
        }
    }

    void TickCircling()
    {
        float dt = WorldTime.DeltaTime;
        stateTimer += dt;
        circleAngle += circleSpeed / circleRadius * dt * Mathf.Rad2Deg;
        Vector3 onCircle = ArenaCentre + Quaternion.AngleAxis(circleAngle, Vector3.up) * Vector3.forward * circleRadius;
        onCircle.y = FloorY + flightHeight;
        steering.maxSpeed = circleSpeed * 1.5f;
        steering.Seek(onCircle);

        if (stateTimer < circleTime) return;
        ChangeState(volleyCount >= volleysBeforeDive ? PetShopState.Dive : PetShopState.Volley);
    }

    void EnterVolley()
    {
        stateTimer = 0f;
        icicleCount = 0;
        volleyCount++;
    }

    void TickVolley()
    {
        steering.Brake();
        FacePlayer();
        stateTimer += WorldTime.DeltaTime;

        // All icicles fired: hovers a little longer so a parried one can still hit it
        if (icicleCount >= iciclesPerVolley)
        {
            if (stateTimer >= volleyRecover) ChangeState(PetShopState.Circling);
            return;
        }
        if (stateTimer < volleyInterval) return;

        stateTimer = 0f;
        FireIcicle();
        icicleCount++;
    }

    void EnterDive()
    {
        stateTimer = 0f;
        volleyCount = 0;
        diveHitDone = false;
        if (player != null) diveTarget = player.position + Vector3.up;
    }

    void TickDive()
    {
        float dt = WorldTime.DeltaTime;
        stateTimer += dt;
        if (stateTimer < diveWindup)
        {
            steering.Brake();                                 // hovers: the warning
            FacePlayer();
            if (player != null) diveTarget = player.position + Vector3.up;
            return;
        }

        steering.maxSpeed = diveSpeed;
        steering.Seek(diveTarget);

        // Never dives into the sand
        Vector3 p = transform.position;
        if (p.y < FloorY + 1f) transform.position = new Vector3(p.x, FloorY + 1f, p.z);

        if (!diveHitDone && player != null && Vector3.Distance(transform.position, player.position + Vector3.up) < diveHitRadius)
        {
            diveHitDone = true;
            if (playerHealth != null)
                playerHealth.TakeDamage(new DamageInfo
                {
                    amount = diveDamage,
                    point = transform.position,
                    direction = (player.position - transform.position).normalized,
                    source = gameObject
                });
        }

        // Back up once the target is reached or passed (or after a short time)
        bool passed = stateTimer > diveWindup + 0.3f                                  // once really diving
                      && Vector3.Dot(steering.Velocity, diveTarget - transform.position) < 0f;
        if (Vector3.Distance(transform.position, diveTarget) < 1f || passed || stateTimer > diveWindup + 2f)
            ChangeState(PetShopState.Circling);
    }

    void TickStunned()
    {
        float dt = WorldTime.DeltaTime;
        stateTimer += dt;
        steering.Brake();

        // Falls to the floor, then lies there
        Vector3 p = transform.position;
        float ground = FloorY + 0.6f;
        if (p.y > ground) transform.position = new Vector3(p.x, Mathf.Max(ground, p.y - fallSpeed * dt), p.z);

        if (stateTimer >= stunTime) ChangeState(PetShopState.Circling);
    }

    void EnterDead()
    {
        if (HUD.Instance != null) HUD.Instance.HideBoss();
        if (lockOn != null) lockOn.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        if (GameManager.Instance != null) GameManager.Instance.GrantLevel();   // level 4: assisted jump
        if (checkpoint != null) checkpoint.Activate();                         // after the level: saved with it
        if (exit != null) exit.locked = false;
    }

    void TickDead()
    {
        steering.Brake();
        Vector3 p = transform.position;
        float ground = FloorY + 0.4f;
        if (p.y > ground) transform.position = new Vector3(p.x, Mathf.Max(ground, p.y - fallSpeed * WorldTime.DeltaTime), p.z);
    }

    // ---------- Helpers ----------

    void FireIcicle()
    {
        if (icicle == null || player == null) return;
        Vector3 from = muzzle != null ? muzzle.position : transform.position;
        Vector3 aim = player.position + Vector3.up * 1.2f;   // the player's chest
        Projectile p = Instantiate(icicle, from, Quaternion.identity);
        p.Launch(aim - from, gameObject);
    }

    void FacePlayer()
    {
        if (player == null) return;
        Vector3 to = player.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to),
                                                          360f * WorldTime.DeltaTime);
    }

    // Wings beat in the air, stay folded on the ground (WorldTime: frozen by the time stop)
    void FlapWings()
    {
        if (leftWing == null || rightWing == null) return;
        bool flying = State != PetShopState.Stunned && State != PetShopState.Dead;
        if (flying) wingTime += WorldTime.DeltaTime;
        float angle = flying ? Mathf.Sin(wingTime * 9f) * 35f : -60f;
        leftWing.localRotation = Quaternion.Euler(0f, 0f, angle);
        rightWing.localRotation = Quaternion.Euler(0f, 0f, -angle);
    }
}
