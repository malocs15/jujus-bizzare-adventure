using System.Collections.Generic;
using UnityEngine;

// DIO (S2-J4), final boss of the mansion. He is beaten in two ways:
// - parry his knives: a deflected knife flies back at him, hurts him and stuns him;
// - counter his time stop: when he announces it, the player answers with his own (Q) and DIO is stunned.
// Stunned, he can be punched. Below half health he enters phase 2: faster, more knives, and the time stop.
// Taunt: poses at the start of each phase. Melee: runs at the player and punches.
// KnifeVolley: backs away (SteeringAgent.Evade), then a ring of knives around the player flies at its centre.
// Teleport: vanishes and reappears next to the player. TimeStop: warning (the counter window), then the
// player is frozen while DIO surrounds him with knives. Stunned: vulnerable. Dead: the fight is won.
public class Dio : EnemyBase<Dio.DioState>
{
    public enum DioState { Taunt, Melee, KnifeVolley, Teleport, TimeStop, Stunned, Dead }

    [Header("Arena")]
    public BoxCollider arena;               // the fight starts when the player walks in
    public string bossName = "DIO";

    [Header("Phases")]
    [Range(0f, 1f)] public float phaseTwoHealth = 0.5f;   // health ratio that starts phase 2
    public float phaseTwoSpeedFactor = 1.3f;

    [Header("Taunt")]
    public float tauntTime = 1.5f;

    [Header("Melee")]
    public float runSpeed = 6f;
    public float meleeRange = 1.8f;
    public float meleeWindup = 0.35f;
    public float meleeDamage = 20f;
    public float meleeTimeout = 4f;         // gives up if he cannot reach the player

    [Header("Knife volley")]
    public Projectile knife;
    public float volleyDistance = 9f;       // backs away to this distance before throwing
    public float evadeTimeout = 2.5f;
    public int knivesPhaseOne = 6;
    public int knivesPhaseTwo = 9;
    public float ringRadius = 3.5f;
    public float ringHeight = 1.2f;
    public float knifeDelay = 0.8f;         // the ring hangs in the air first: time to get ready to parry
    public float volleyRecover = 1.2f;

    [Header("Teleport")]
    public float teleportMinDistance = 6f;
    public float teleportMaxDistance = 10f;
    public float teleportVanishTime = 0.35f;

    [Header("Time stop")]
    public float timeStopWarning = 0.8f;    // counter window, at least 0.5 s
    public float timeStopDuration = 2.5f;   // real seconds the player stays frozen
    public float stopRingRadius = 2.5f;
    public Transform shockwave;             // flat ring on the floor that grows during the warning
    public float shockwaveMaxScale = 14f;

    [Header("Stunned")]
    public float stunTime = 3f;

    [Header("Ending")]
    public string endingScene = "Ending";
    public float endingDelay = 3f;          // lets the death animation play

    [Header("Look")]
    public Animator animator;
    public Renderer[] bodyRenderers;        // hidden while he teleports

    static readonly DioState[] phaseOnePattern =
        { DioState.KnifeVolley, DioState.Melee, DioState.Teleport, DioState.KnifeVolley, DioState.Melee };
    static readonly DioState[] phaseTwoPattern =
        { DioState.KnifeVolley, DioState.TimeStop, DioState.Teleport, DioState.Melee, DioState.KnifeVolley, DioState.TimeStop };

    bool fightStarted;
    bool phaseTwo;
    int patternIndex;
    float stateTimer;
    float meleeTimer = -1f;                 // -1: still running at the player
    bool knivesLaunched;
    Vector3 ringCentre;
    readonly List<Projectile> knives = new List<Projectile>();

    bool dioStopActive;                     // DIO's own time stop: he acts, the player is frozen
    float dioStopTimer;
    readonly List<Behaviour> playerParts = new List<Behaviour>();
    readonly List<Animator> frozenAnimators = new List<Animator>();

    Health playerHealth;
    TimeStopAbility playerTimeStop;
    LockOnTarget lockOn;
    SunlightWeakness sun;

    // Slower in a beam of sunlight (S2-J1)
    float SunFactor => sun != null ? sun.SpeedFactor : 1f;
    float baseRunSpeed;

    protected override void Start()
    {
        base.Start();
        baseRunSpeed = runSpeed;
        lockOn = GetComponent<LockOnTarget>();
        sun = GetComponent<SunlightWeakness>();
        health.CanBeHurt = CanBeHurt;
        health.Damaged += OnDamaged;
        if (shockwave != null) shockwave.gameObject.SetActive(false);

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement == null) return;
        playerHealth = movement.GetComponent<Health>();
        playerTimeStop = movement.GetComponent<TimeStopAbility>();
        if (playerTimeStop != null) playerTimeStop.Activated += OnPlayerTimeStop;

        // What DIO's time stop switches off on the player
        playerParts.Add(movement);
        foreach (Behaviour b in new Behaviour[]
                 { movement.GetComponent<StandCombat>(), movement.GetComponent<StandGrab>(),
                   movement.GetComponent<StandController>(), playerTimeStop })
            if (b != null) playerParts.Add(b);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (health != null) health.Damaged -= OnDamaged;
        if (playerTimeStop != null) playerTimeStop.Activated -= OnPlayerTimeStop;
        if (dioStopActive) EndDioTimeStop();
    }

    protected override void SetupStates()
    {
        fsm.Add(DioState.Taunt, enter: EnterTaunt, tick: TickTaunt);
        fsm.Add(DioState.Melee, enter: EnterMelee, tick: TickMelee);
        fsm.Add(DioState.KnifeVolley, enter: EnterKnifeVolley, tick: TickKnifeVolley);
        fsm.Add(DioState.Teleport, enter: EnterTeleport, tick: TickTeleport);
        fsm.Add(DioState.TimeStop, enter: EnterTimeStop, tick: TickTimeStopWarning, exit: HideShockwave);
        fsm.Add(DioState.Stunned, enter: EnterStunned, tick: TickStunned, exit: () => SetAnimatorBool("Stunned", false));
        fsm.Add(DioState.Dead, enter: EnterDead, tick: TickDead);
        ChangeState(DioState.Taunt);
    }

    protected override void Update()
    {
        // During his own time stop the world is frozen (WorldTime = 0) but DIO keeps acting on real time
        if (dioStopActive)
        {
            TickDioTimeStop();
            return;
        }
        base.Update();
        KeepInArena();
        if (animator != null)
        {
            animator.speed = WorldTime.Scale;     // frozen by the player's time stop
            animator.SetFloat("Speed", steering.Velocity.magnitude);
        }
    }

    // ---------- Damage ----------

    // Hurt by a parried knife, by sunlight, while stunned, or while frozen by the player's time stop
    bool CanBeHurt(DamageInfo info)
    {
        if (State == DioState.Dead) return false;
        return State == DioState.Stunned || IsDeflectedKnife(info) || IsSunlight(info)
            || (WorldTime.Scale == 0f && !dioStopActive);
    }

    void OnDamaged(DamageInfo info)
    {
        if (!health.IsAlive) return;

        if (!phaseTwo && health.Current <= health.max * phaseTwoHealth)
        {
            StartPhaseTwo();
            return;
        }
        if (IsDeflectedKnife(info) && State != DioState.Stunned) ChangeState(DioState.Stunned);
    }

    static bool IsDeflectedKnife(DamageInfo info)
    {
        Projectile projectile = info.source != null ? info.source.GetComponent<Projectile>() : null;
        return projectile != null && projectile.WasDeflected;
    }

    static bool IsSunlight(DamageInfo info)
    {
        return info.source != null && info.source.GetComponent<SunlightZone>() != null;
    }

    // The player answered: if DIO was announcing his time stop, it is countered and he is stunned
    void OnPlayerTimeStop()
    {
        if (State == DioState.TimeStop && !dioStopActive) ChangeState(DioState.Stunned);
    }

    protected override void OnDied()
    {
        ChangeState(DioState.Dead);
    }

    // ---------- States ----------

    void EnterTaunt()
    {
        stateTimer = 0f;
        if (fightStarted) SetAnimatorTrigger("Taunt");
    }

    void TickTaunt()
    {
        steering.Brake();
        if (!fightStarted)
        {
            if (PlayerInArena()) StartFight();
            return;
        }
        FacePlayer();
        stateTimer += WorldTime.DeltaTime;
        if (stateTimer >= tauntTime) NextAttack();
    }

    void EnterMelee()
    {
        stateTimer = 0f;
        meleeTimer = -1f;
    }

    void TickMelee()
    {
        float dt = WorldTime.DeltaTime;
        stateTimer += dt;

        if (meleeTimer < 0f)
        {
            steering.maxSpeed = runSpeed * SunFactor;
            steering.Pursue(player.position, PlayerVelocity);
            if (DistanceToPlayer < meleeRange)
            {
                meleeTimer = 0f;
                SetAnimatorTrigger("Punch");
            }
            else if (stateTimer > meleeTimeout) NextAttack();
            return;
        }

        steering.Brake();
        FacePlayer();
        float before = meleeTimer;
        meleeTimer += dt;
        if (before < meleeWindup && meleeTimer >= meleeWindup && DistanceToPlayer < meleeRange * 1.3f)
            HurtPlayer(meleeDamage, player.position - transform.position);
        if (meleeTimer >= meleeWindup + 0.5f) NextAttack();
    }

    void EnterKnifeVolley()
    {
        stateTimer = 0f;
        knives.Clear();
        knivesLaunched = false;
    }

    void TickKnifeVolley()
    {
        stateTimer += WorldTime.DeltaTime;

        // 1. Takes his distance first
        if (knives.Count == 0)
        {
            if (DistanceToPlayer < volleyDistance && stateTimer < evadeTimeout)
            {
                steering.maxSpeed = runSpeed * SunFactor;
                steering.Evade(player.position, PlayerVelocity);
                return;
            }
            SpawnKnifeRing(phaseTwo ? knivesPhaseTwo : knivesPhaseOne, ringRadius, false);
            SetAnimatorTrigger("Throw");
            stateTimer = 0f;
            return;
        }

        // 2. The ring hangs, then flies
        steering.Brake();
        FacePlayer();
        if (!knivesLaunched && stateTimer >= knifeDelay) LaunchKnives();
        if (stateTimer >= knifeDelay + volleyRecover) NextAttack();
    }

    void EnterTeleport()
    {
        stateTimer = 0f;
        SetBodyVisible(false);
    }

    void TickTeleport()
    {
        steering.Brake();
        stateTimer += WorldTime.DeltaTime;
        if (stateTimer < teleportVanishTime) return;

        transform.position = PickTeleportPoint();
        FacePlayer(true);
        SetBodyVisible(true);
        NextAttack();
    }

    void EnterTimeStop()
    {
        stateTimer = 0f;
        SetAnimatorTrigger("Taunt");
        if (shockwave != null)
        {
            shockwave.gameObject.SetActive(true);
            shockwave.localScale = new Vector3(1f, shockwave.localScale.y, 1f);
        }
    }

    // The warning: the shockwave grows. Answering with Q now counters it (OnPlayerTimeStop).
    void TickTimeStopWarning()
    {
        steering.Brake();
        FacePlayer();
        stateTimer += WorldTime.DeltaTime;
        if (shockwave != null)
        {
            float s = Mathf.Lerp(1f, shockwaveMaxScale, stateTimer / timeStopWarning);
            shockwave.localScale = new Vector3(s, shockwave.localScale.y, s);
        }
        if (stateTimer >= timeStopWarning) StartDioTimeStop();
    }

    void EnterStunned()
    {
        stateTimer = 0f;
        SetAnimatorBool("Stunned", true);
    }

    void TickStunned()
    {
        steering.Brake();
        stateTimer += WorldTime.DeltaTime;
        if (stateTimer >= stunTime) ChangeState(DioState.Teleport);   // escapes once he recovers
    }

    void EnterDead()
    {
        stateTimer = 0f;
        if (dioStopActive) EndDioTimeStop();
        SetBodyVisible(true);
        SetAnimatorBool("Dead", true);
        if (HUD.Instance != null) HUD.Instance.HideBoss();
        if (lockOn != null) lockOn.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Projectile k in knives) if (k != null) Destroy(k.gameObject);
    }

    // The game is won: after the death animation, the ending scene
    void TickDead()
    {
        steering.Brake();
        float before = stateTimer;
        stateTimer += WorldTime.DeltaTime;
        if (before < endingDelay && stateTimer >= endingDelay && GameManager.Instance != null)
            GameManager.Instance.LoadScene(endingScene);
    }

    // ---------- DIO's time stop ----------

    void StartDioTimeStop()
    {
        HideShockwave();
        dioStopActive = true;
        dioStopTimer = 0f;
        WorldTime.Scale = 0f;
        FreezePlayer(true);
        // Knives all around the frozen player: they fly as soon as time starts again
        SpawnKnifeRing(phaseTwo ? knivesPhaseTwo : knivesPhaseOne, stopRingRadius, true);
        SetAnimatorTrigger("Throw");
    }

    void TickDioTimeStop()
    {
        dioStopTimer += Time.deltaTime;
        if (animator != null) animator.speed = 1f;
        if (dioStopTimer < timeStopDuration) return;

        EndDioTimeStop();
        NextAttack();
    }

    void EndDioTimeStop()
    {
        dioStopActive = false;
        WorldTime.Scale = 1f;
        FreezePlayer(false);
    }

    // The player and his Stand stop: their scripts are switched off and their animations paused
    void FreezePlayer(bool frozen)
    {
        foreach (Behaviour part in playerParts) if (part != null) part.enabled = !frozen;

        if (frozen)
        {
            frozenAnimators.Clear();
            foreach (Animator a in FindObjectsByType<Animator>(FindObjectsSortMode.None))
            {
                if (a == animator) continue;
                frozenAnimators.Add(a);
                a.speed = 0f;
            }
        }
        else
        {
            foreach (Animator a in frozenAnimators) if (a != null) a.speed = 1f;
            frozenAnimators.Clear();
        }
    }

    // ---------- Helpers ----------

    void StartFight()
    {
        fightStarted = true;
        if (HUD.Instance != null) HUD.Instance.ShowBoss(health, bossName);
        ChangeState(DioState.Taunt);
    }

    void StartPhaseTwo()
    {
        phaseTwo = true;
        patternIndex = 0;
        runSpeed = baseRunSpeed * phaseTwoSpeedFactor;
        ChangeState(DioState.Taunt);
    }

    // Each phase repeats a fixed pattern of attacks
    void NextAttack()
    {
        DioState[] pattern = phaseTwo ? phaseTwoPattern : phaseOnePattern;
        DioState next = pattern[patternIndex % pattern.Length];
        patternIndex++;
        ChangeState(next);
    }

    // launchNow: in DIO's time stop the knives are launched at once (the world is frozen, they wait)
    void SpawnKnifeRing(int count, float radius, bool launchNow)
    {
        if (knife == null || player == null) return;
        knives.Clear();
        knivesLaunched = launchNow;
        ringCentre = player.position + Vector3.up * ringHeight;
        for (int i = 0; i < count; i++)
        {
            Vector3 offset = Quaternion.AngleAxis(360f * i / count, Vector3.up) * Vector3.forward * radius;
            Vector3 position = ringCentre + offset;
            Projectile k = Instantiate(knife, position, Quaternion.LookRotation(-offset));
            if (launchNow) k.Launch(ringCentre - position, gameObject);
            else k.Hold(gameObject);   // owned by DIO from the start: a parried knife flies back at him
            knives.Add(k);
        }
    }

    // They fly at the centre of the ring: stepping out of it dodges them, a rush sends them back
    void LaunchKnives()
    {
        knivesLaunched = true;
        foreach (Projectile k in knives)
            if (k != null && !k.WasDeflected) k.Launch(ringCentre - k.transform.position, gameObject);
    }

    Vector3 PickTeleportPoint()
    {
        for (int i = 0; i < 12; i++)
        {
            Vector3 direction = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward;
            Vector3 point = player.position + direction * Random.Range(teleportMinDistance, teleportMaxDistance);
            point.y = transform.position.y;
            if (InsideArena(point, 1.5f) && IsFree(point)) return point;
        }
        return arena != null ? new Vector3(arena.bounds.center.x, transform.position.y, arena.bounds.center.z) : transform.position;
    }

    bool IsFree(Vector3 point)
    {
        foreach (Collider c in Physics.OverlapSphere(point + Vector3.up, 0.6f, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(transform)) return false;
        return true;
    }

    void HurtPlayer(float amount, Vector3 direction)
    {
        if (playerHealth == null) return;
        direction.y = 0f;
        playerHealth.TakeDamage(new DamageInfo
        {
            amount = amount,
            point = player.position + Vector3.up,
            direction = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward,
            source = gameObject
        });
    }

    bool PlayerInArena()
    {
        return player != null && InsideArena(player.position, 0f);
    }

    bool InsideArena(Vector3 point, float margin)
    {
        if (arena == null) return true;
        Bounds b = arena.bounds;
        return point.x > b.min.x + margin && point.x < b.max.x - margin
            && point.z > b.min.z + margin && point.z < b.max.z - margin;
    }

    // The arena has no walls on every side: DIO never steps out of it
    void KeepInArena()
    {
        if (arena == null) return;
        Bounds b = arena.bounds;
        Vector3 p = transform.position;
        p.x = Mathf.Clamp(p.x, b.min.x + 1f, b.max.x - 1f);
        p.z = Mathf.Clamp(p.z, b.min.z + 1f, b.max.z - 1f);
        transform.position = p;
    }

    // instant: turn at once (after a teleport), otherwise turn smoothly
    void FacePlayer(bool instant = false)
    {
        if (player == null) return;
        Vector3 to = player.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.01f) return;
        Quaternion wanted = Quaternion.LookRotation(to);
        transform.rotation = instant ? wanted : Quaternion.RotateTowards(transform.rotation, wanted, 540f * WorldTime.DeltaTime);
    }

    void SetBodyVisible(bool visible)
    {
        foreach (Renderer r in bodyRenderers) if (r != null) r.enabled = visible;
        if (lockOn != null) lockOn.enabled = visible && State != DioState.Dead;
    }

    void HideShockwave()
    {
        if (shockwave != null) shockwave.gameObject.SetActive(false);
    }

    void SetAnimatorTrigger(string parameter)
    {
        if (animator != null) animator.SetTrigger(parameter);
    }

    void SetAnimatorBool(string parameter, bool value)
    {
        if (animator != null) animator.SetBool(parameter, value);
    }
}
