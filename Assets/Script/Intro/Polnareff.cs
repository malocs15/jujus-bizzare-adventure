using System;
using UnityEngine;

// Polnareff (S2-M8): the tutorial duel of the Intro, fought against Silver Chariot's rapier.
// Guided: the first third of the fight, driven by DuelTutorial in slow motion. He only loses
// health when the lesson asks for it (GuidedFloor), and only lunges when the lesson says so.
// Then the real duel: Circling (on guard: hits from the front are parried by the rapier),
// Lunge (backs off, telegraphs in red, dashes through the player), Flurry (rapier storm when
// the player is close), Stunned (open to every hit: after a dodged lunge or a flurry).
// Dead: gives level 2 (grab).
public class Polnareff : EnemyBase<Polnareff.PolnareffState>
{
    public enum PolnareffState { Guided, Circling, Lunge, Flurry, Stunned, Dead }

    [Header("Stand")]
    public SilverChariot chariot;

    [Header("Circling")]
    public float circleRadius = 5.5f;
    public float circleSpeed = 3f;
    public float circleTimeMin = 1.6f;
    public float circleTimeMax = 3f;
    public float guardAngle = 75f;            // hits coming from this cone in front of him are parried

    [Header("Lunge")]
    public float lungeMinDistance = 5.5f;     // backs off to this distance before lunging: time to react to the dash
    public float backstepSpeed = 5f;
    public float lungeWindup = 0.6f;          // the red telegraph
    public float lungeLead = 0.1f;            // duel: aims where the player will be, this many seconds ahead (not in the lesson)
    public float lungeSpeed = 16f;
    public float lungeOvershoot = 2.5f;       // dashes past the target
    public float lungeMaxDistance = 12f;
    public float lungeReach = 2.4f;           // the rapier ahead of him while dashing
    public float lungeHalfWidth = 0.35f;      // added to the player's radius
    public float bladeHeight = 1.3f;          // chest height
    public float jumpClearance = 0.7f;        // feet this far under the blade already clear it: the jump window is wide
    public float lungeDamage = 18f;
    public float guidedLungeDamage = 6f;      // the lesson can be failed many times without dying
    public float lungeStun = 2.2f;            // open after a dodged lunge: time to turn and rush

    [Header("Flurry")]
    public float flurryRange = 3.5f;
    public float flurryWindup = 0.35f;
    public float flurryTime = 1.1f;
    public float flurryReach = 2.6f;
    public float flurryAngle = 50f;
    public float flurryDamage = 10f;
    public float flurryRecover = 0.8f;

    [Header("Reward")]
    public int levelGiven = 2;                // grab
    public string bossName = "Polnareff";

    [Header("Animator")]
    public Animator animator;
    public string speedParameter = "Speed";
    public string hitParameter = "Hit";
    public string deadParameter = "Dead";

    public bool IsGuided { get; private set; } = true;
    public float GuidedFloor { get; set; }    // guided mode: his health never drops below this
    public Health Health => health;

    public event Action<bool> LungeFinished;  // true: dodged (the dash went past the player without touching him)
    public event Action Defeated;

    enum LungePhase { Backstep, Windup, Dash }

    Health playerHealth;
    CharacterController playerBody;
    LockOnTarget lockOn;
    float stateTimer;
    float circleTime;
    float circleSide = 1f;
    float stunTime;
    float flurryTick;
    float lastHitAnimation = -10f;
    LungePhase lungePhase;
    Vector3 dashDirection;
    float dashLength;
    float dashTargetDistance;                 // how far the player was along the dash line
    float dashTravelled;
    bool lungeHit;

    protected override void Awake()
    {
        base.Awake();
        GuidedFloor = health.max;             // nothing hurts him before the first lesson that asks for it
        health.CanBeHurt = CanBeHurt;
        health.Damaged += OnDamaged;
        lockOn = GetComponent<LockOnTarget>();
    }

    protected override void Start()
    {
        base.Start();
        // Two objects carry the Player tag (prefab root and Juju): aim at the one that moves
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            player = movement.transform;
            steering.ignoreTarget = player;
            playerHealth = movement.GetComponent<Health>();
            playerBody = movement.GetComponent<CharacterController>();
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (health != null) health.Damaged -= OnDamaged;
    }

    protected override void SetupStates()
    {
        fsm.Add(PolnareffState.Guided, enter: EnterGuard, tick: TickGuided);
        fsm.Add(PolnareffState.Circling, enter: EnterCircling, tick: TickCircling);
        fsm.Add(PolnareffState.Lunge, enter: EnterLunge, tick: TickLunge);
        fsm.Add(PolnareffState.Flurry, enter: EnterFlurry, tick: TickFlurry);
        fsm.Add(PolnareffState.Stunned, enter: EnterStunned, tick: TickStunned);
        fsm.Add(PolnareffState.Dead, enter: EnterDead, tick: () => steering.Brake());
        ChangeState(PolnareffState.Guided);
    }

    protected override void Update()
    {
        base.Update();
        if (WorldTime.DeltaTime <= 0f) return;
        // He always faces the player, except while dashing past him
        bool dashing = State == PolnareffState.Lunge && lungePhase == LungePhase.Dash;
        if (dashing) transform.rotation = Quaternion.LookRotation(dashDirection);   // steering must not turn him mid-dash
        else if (State != PolnareffState.Dead) FacePlayer();
        Animate();
    }

    // ---------- Called by DuelTutorial ----------

    public void GuidedLunge()
    {
        if (IsGuided && State == PolnareffState.Guided) ChangeState(PolnareffState.Lunge);
    }

    // End of the lessons: the real duel starts
    public void BeginDuel()
    {
        if (State == PolnareffState.Dead) return;
        IsGuided = false;
        if (HUD.Instance != null) HUD.Instance.ShowBoss(health, bossName);
        ChangeState(PolnareffState.Circling);
    }

    // Retry after the lessons: straight to the duel, with the health the lessons took
    public void SkipGuided(float healthLeft)
    {
        GuidedFloor = healthLeft;
        if (health.Current > healthLeft)
            health.TakeDamage(new DamageInfo { amount = health.Current - healthLeft, point = transform.position, source = gameObject });
        BeginDuel();
    }

    // ---------- Damage ----------

    bool CanBeHurt(DamageInfo info)
    {
        if (State == PolnareffState.Dead) return false;
        if (IsGuided)
        {
            bool allowed = health.Current > GuidedFloor;
            if (!allowed && info.source != gameObject) Parried();
            return allowed;
        }
        if (State == PolnareffState.Stunned) return true;

        // On guard: what comes from the front bounces off the rapier
        Vector3 from = info.source != null ? info.source.transform.position : info.point;
        Vector3 toAttacker = Flat(from - transform.position);
        if (toAttacker.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, toAttacker) < guardAngle)
        {
            Parried();
            return false;
        }
        return true;
    }

    void Parried()
    {
        if (chariot != null) chariot.Parry();
    }

    void OnDamaged(DamageInfo info)
    {
        // A guided hit bigger than what the lesson allows: back to the lesson's floor
        if (IsGuided && health.IsAlive && health.Current < GuidedFloor) health.Heal(GuidedFloor - health.Current);

        // The rush lands ~10 hits: one flinch every half second is enough
        if (animator != null && Time.time - lastHitAnimation > 0.5f && State != PolnareffState.Dead)
        {
            lastHitAnimation = Time.time;
            animator.SetTrigger(hitParameter);
        }
    }

    protected override void OnDied()
    {
        ChangeState(PolnareffState.Dead);
    }

    // ---------- States ----------

    void EnterGuard()
    {
        stateTimer = 0f;
        SetPose(SilverChariot.Pose.Guard);
    }

    void TickGuided()
    {
        steering.Brake();                     // waits for the lesson
    }

    void EnterCircling()
    {
        EnterGuard();
        circleTime = UnityEngine.Random.Range(circleTimeMin, circleTimeMax);
        if (UnityEngine.Random.value < 0.5f) circleSide = -circleSide;
    }

    void TickCircling()
    {
        stateTimer += WorldTime.DeltaTime;
        if (player == null) return;

        // Walks sideways around the player, at duel distance
        Vector3 away = Flat(transform.position - player.position);
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        Vector3 onCircle = player.position + Quaternion.AngleAxis(circleSide * 35f, Vector3.up) * away.normalized * circleRadius;
        steering.maxSpeed = circleSpeed;
        steering.Seek(onCircle);

        // Too close: the rapier storm (not straight after a lunge that knocked the player onto him)
        if (DistanceToPlayer < flurryRange * 0.75f && stateTimer > 1.2f)
        {
            ChangeState(PolnareffState.Flurry);
            return;
        }
        if (stateTimer < circleTime) return;
        ChangeState(DistanceToPlayer < flurryRange ? PolnareffState.Flurry : PolnareffState.Lunge);
    }

    void EnterLunge()
    {
        stateTimer = 0f;
        lungePhase = DistanceToPlayer < lungeMinDistance ? LungePhase.Backstep : LungePhase.Windup;
        lungeHit = false;
        SetPose(lungePhase == LungePhase.Windup ? SilverChariot.Pose.Windup : SilverChariot.Pose.Guard);
    }

    void TickLunge()
    {
        float dt = WorldTime.DeltaTime;
        stateTimer += dt;
        if (player == null) return;

        switch (lungePhase)
        {
            case LungePhase.Backstep:
                steering.maxSpeed = backstepSpeed;
                steering.Seek(transform.position + Flat(transform.position - player.position).normalized * 3f);
                if (DistanceToPlayer >= lungeMinDistance || stateTimer > 2f)
                {
                    lungePhase = LungePhase.Windup;
                    stateTimer = 0f;
                    SetPose(SilverChariot.Pose.Windup);
                }
                break;

            case LungePhase.Windup:
                steering.Brake();
                if (stateTimer < lungeWindup) break;
                // Locks the direction: dodging means leaving that line
                Vector3 aim = player.position + Flat(PlayerVelocity) * (IsGuided ? 0f : lungeLead);
                Vector3 line = Flat(aim - transform.position);
                dashDirection = line.sqrMagnitude > 0.01f ? line.normalized : transform.forward;
                dashLength = Mathf.Min(line.magnitude + lungeOvershoot, lungeMaxDistance);
                dashTargetDistance = line.magnitude;
                dashTravelled = 0f;
                lungePhase = LungePhase.Dash;
                transform.rotation = Quaternion.LookRotation(dashDirection);
                SetPose(SilverChariot.Pose.Thrust);
                break;

            case LungePhase.Dash:
                steering.Brake();
                float step = Mathf.Min(lungeSpeed * dt, dashLength - dashTravelled);
                // Stops against the arena walls
                if (Physics.SphereCast(transform.position + Vector3.up, 0.4f, dashDirection, out RaycastHit wall, step + 0.3f,
                                       steering.obstacleLayers, QueryTriggerInteraction.Ignore)
                    && !wall.transform.IsChildOf(transform) && !wall.transform.IsChildOf(player))
                    step = dashLength - dashTravelled;
                else
                    transform.position += dashDirection * step;
                dashTravelled += step;

                if (!lungeHit && LungeTouchesPlayer())
                {
                    lungeHit = true;
                    HurtPlayer(IsGuided ? guidedLungeDamage : lungeDamage, dashDirection);
                }
                if (dashTravelled >= dashLength - 0.001f) EndLunge();
                break;
        }
    }

    void EndLunge()
    {
        // Only a dash that went past the player untouched is a dodge: one stopped short
        // (wall, too far) is neither a hit nor an opening
        bool dodged = !lungeHit && dashTravelled >= dashTargetDistance;
        LungeFinished?.Invoke(dodged);
        if (State != PolnareffState.Lunge) return;    // a listener already moved him on
        if (dodged) Stun(IsGuided ? Mathf.Infinity : lungeStun);   // guided: open until the counter lesson ends
        else ChangeState(IsGuided ? PolnareffState.Guided : PolnareffState.Circling);
    }

    void EnterFlurry()
    {
        stateTimer = 0f;
        flurryTick = 0f;
        SetPose(SilverChariot.Pose.Windup);
    }

    void TickFlurry()
    {
        float dt = WorldTime.DeltaTime;
        stateTimer += dt;
        if (player == null) return;

        // Keeps pressing forward a little
        if (DistanceToPlayer > 2f)
        {
            steering.maxSpeed = 2f;
            steering.Seek(player.position);
        }
        else steering.Brake();

        if (stateTimer < flurryWindup) return;
        SetPose(SilverChariot.Pose.Flurry);

        flurryTick -= dt;
        if (flurryTick <= 0f)
        {
            flurryTick = 0.1f;
            if (PlayerInFlurry()) HurtPlayer(flurryDamage, transform.forward);
        }
        if (stateTimer >= flurryWindup + flurryTime) Stun(flurryRecover);
    }

    void Stun(float duration)
    {
        stunTime = duration;
        ChangeState(PolnareffState.Stunned);
    }

    void EnterStunned()
    {
        stateTimer = 0f;
        SetPose(SilverChariot.Pose.Stunned);
    }

    void TickStunned()
    {
        stateTimer += WorldTime.DeltaTime;
        steering.Brake();
        if (stateTimer >= stunTime) ChangeState(IsGuided ? PolnareffState.Guided : PolnareffState.Circling);
    }

    void EnterDead()
    {
        IsGuided = false;
        if (HUD.Instance != null) HUD.Instance.HideBoss();
        if (lockOn != null) lockOn.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        SetPose(SilverChariot.Pose.Gone);
        if (animator != null) animator.SetBool(deadParameter, true);
        if (GameManager.Instance != null && GameManager.Instance.PlayerLevel < levelGiven) GameManager.Instance.GrantLevel();
        Defeated?.Invoke();
    }

    // ---------- Helpers ----------

    // The lunge hits along his own line: his body and the rapier ahead of it.
    // Leaving that line (or jumping over the blade at the right time) is the dodge.
    bool LungeTouchesPlayer()
    {
        if (playerBody == null) return false;
        Bounds b = playerBody.bounds;
        if (b.min.y > transform.position.y + bladeHeight - jumpClearance) return false;   // jumped over the thrust
        Vector3 from = Flat(transform.position);
        Vector3 to = from + dashDirection * lungeReach;
        return SilverChariot.DistanceToSegment(Flat(b.center), from, to) < playerBody.radius + lungeHalfWidth;
    }

    bool PlayerInFlurry()
    {
        if (playerBody == null) return false;
        Vector3 to = playerBody.bounds.center - (transform.position + Vector3.up * bladeHeight);
        if (Mathf.Abs(to.y) > 1.6f) return false;
        Vector3 flat = Flat(to);
        // Point blank counts even if he is not quite facing the player yet
        return flat.magnitude < 0.8f || (flat.magnitude < flurryReach && Vector3.Angle(transform.forward, flat) < flurryAngle);
    }

    void HurtPlayer(float amount, Vector3 direction)
    {
        if (playerHealth == null) return;
        if (IsGuided) amount = Mathf.Min(amount, playerHealth.Current - 1f);   // the lessons never kill
        if (amount <= 0f) return;
        playerHealth.TakeDamage(new DamageInfo
        {
            amount = amount,
            point = player.position + Vector3.up,
            direction = Flat(direction).normalized,
            source = gameObject
        });
    }

    void SetPose(SilverChariot.Pose pose)
    {
        if (chariot != null) chariot.SetPose(pose);
    }

    void FacePlayer()
    {
        if (player == null) return;
        Vector3 to = Flat(player.position - transform.position);
        if (to.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to),
                                                          540f * WorldTime.DeltaTime);
    }

    void Animate()
    {
        if (animator == null) return;
        animator.speed = WorldTime.Scale;     // frozen by the time stop like the rest of the world
        bool dashing = State == PolnareffState.Lunge && lungePhase == LungePhase.Dash;
        float speed = dashing ? lungeSpeed : Flat(steering.Velocity).magnitude;
        animator.SetFloat(speedParameter, speed, 0.1f, WorldTime.DeltaTime);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
