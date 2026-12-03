using UnityEngine;

// Geb (S2-M2): N'Doul's water Stand, hunting under the sand of one sand field.
// It cannot be hurt: it disappears when N'Doul is hit (S2-M4 calls Vanish).
// Listening: roams under the sand and listens to NoiseSystem.
// Tracking: swims to the last noise it heard, with a visible wake. When the noise is the
//   player's steps, it feels them through the sand and aims where the player is going: running
//   circles or zigzags do not work. On open sand the only ways out are reaching rock, a decoy
//   stone, or the time stop.
// Striking: rumbles as a warning while still following the noise, then strikes from below.
// Recovering: short pause, then back to listening.
// Only the sand is dangerous: a player standing on rock is never hit.
public class Geb : EnemyBase<Geb.GebState>
{
    public enum GebState { Listening, Tracking, Striking, Recovering }

    [Header("Territory")]
    public BoxCollider territory;              // the sand field Geb lives under
    public float maxNoiseOutside = 6f;         // noises further than this outside the field are ignored

    [Header("Hearing")]
    public float hearingRange = 40f;           // a noise of intensity 1 (running, stone impact) carries this far;
                                               // walking (0.35) only carries 0.35 x this distance
    public float memoryTime = 3f;              // how long a heard noise stays worth chasing

    [Header("Movement")]
    public float wanderSpeed = 2f;
    public float edgeMargin = 8f;              // while roaming, turns back this far from the field's edge
    public float trackSpeed = 12f;             // far above the player's run (5 m/s): running across the field does not work
    public float strikeStartDistance = 1.2f;   // starts the warning this close to the noise
    public float stuckTime = 1f;               // a rock island in the way and no closer to the noise for this long:
                                               // Geb gives up the detour and strikes where it is
    public float stuckProgress = 0.5f;         // getting this much closer counts as progress

    [Header("Strike")]
    public float warningTime = 0.6f;           // rumble before the claw comes out
    public float warningSpeedFactor = 0.85f;   // keeps following the noise during the rumble
    public float strikeRadius = 2.3f;          // the hand closes over this much sand
    public float strikeDamage = 50f;           // two strikes kill: running on the sand is deadly
    public float recoverTime = 1f;

    [Header("Vibrations")]
    public float lockDistance = 1.5f;          // a noise this close to the player comes from his own steps
    public float maxLead = 0.3f;               // aims up to this many seconds ahead of a moving player
    public float rumbleLead = 0.12f;           // during the rumble it stays right under the player: zigzags do not shake it
    public float lockedAgility = 70f;          // steering force while it hunts
    public int huntGain = 3;                   // turns this much harder than a plain seek: a U-turn takes ~0.35 s
    public float lockedStrikeDistance = 3f;    // starts the rumble this close to a player it feels walking
    public float silentStrikeRadius = 1.2f;    // a player standing still is only caught right above the claw

    [Header("Fear")]
    public float rumbleBoost = 3f;             // the sand boils this much harder during the rumble
    public float rumbleShake = 0.08f;          // camera shake during the rumble (m, right above it)
    public float strikeShake = 0.4f;           // camera shake when the claw bursts out

    [Header("Feedback")]
    public GameObject wake;                    // sand thrown up while it moves towards a noise (particles only)
    public ParticleSystem eruption;            // sand burst when it strikes
    public Transform claw;                     // the water hand bursting out of the sand (WaterClaw)
    public AudioSource audioSource;
    public AudioClip rumbleSound;
    public AudioClip strikeSound;

    Vector3 target;            // where Geb is heading (always a point on the sand)
    float targetLoudness;
    float targetAge;
    bool hasTarget;
    float stateTimer;
    float stuckTimer;
    float closestDistance;     // closest Geb has been to the current target
    PlayerNoise playerNoise;
    Health playerHealth;
    WaterClaw waterClaw;
    ParticleSystem[] particles;
    ParticleSystem[] wakeParticles;
    bool targetIsPlayer;       // the current noise is the player's steps
    float wanderAgility;       // the steering force set in the prefab, for roaming
    Vector3 playerVelocity;
    Vector3 stepsPreviousPosition;

    protected override void Start()
    {
        base.Start();
        health.Invulnerable = true;            // only N'Doul can stop Geb
        if (player != null)
        {
            playerNoise = player.GetComponent<PlayerNoise>();
            playerHealth = player.GetComponent<Health>();
            stepsPreviousPosition = player.position;
        }
        if (claw != null) waterClaw = claw.GetComponent<WaterClaw>();
        SetWake(State != GebState.Listening && State != GebState.Recovering);   // no sand thrown before it hears anything
    }

    void OnEnable() { NoiseSystem.NoiseEmitted += OnNoise; }
    void OnDisable() { NoiseSystem.NoiseEmitted -= OnNoise; }

    protected override void SetupStates()
    {
        fsm.Add(GebState.Listening, enter: EnterListening, tick: TickListening);
        fsm.Add(GebState.Tracking, enter: EnterTracking, tick: TickTracking);
        fsm.Add(GebState.Striking, enter: EnterStriking, tick: TickStriking);
        fsm.Add(GebState.Recovering, enter: EnterRecovering, tick: TickRecovering);
        ChangeState(GebState.Listening);
    }

    protected override void Update()
    {
        base.Update();
        if (WorldTime.DeltaTime > 0f) StayInTerritory();
        TrackPlayerVelocity();
        FollowWorldTime();
    }

    // Geb's dust, eruption and rumble freeze with the time stop like the rest of the world
    void FollowWorldTime()
    {
        if (particles == null) particles = GetComponentsInChildren<ParticleSystem>(true);
        foreach (ParticleSystem ps in particles)
        {
            if (ps == null) continue;
            ParticleSystem.MainModule main = ps.main;
            main.simulationSpeed = WorldTime.Scale;
        }
        if (audioSource == null) return;
        if (WorldTime.Scale <= 0f && audioSource.isPlaying) audioSource.Pause();
        else if (WorldTime.Scale > 0f) audioSource.UnPause();
    }

    // Called by N'Doul's defeat (S2-M4): Geb leaves for good.
    public void Vanish()
    {
        gameObject.SetActive(false);
    }

    protected override void OnDied()
    {
        Vanish();
    }

    // ---------- Hearing ----------

    void OnNoise(Vector3 position, float intensity)
    {
        if (WorldTime.Scale <= 0f) return;   // time stop: nothing is heard
        if (!FindSandPoint(position, out Vector3 sandPoint)) return;

        // A noise carries intensity x hearingRange metres; what is left of it is its loudness for Geb
        float distance = FlatDistance(transform.position, sandPoint);
        float loudness = intensity - distance / hearingRange;
        if (loudness <= 0f) return;

        // A fresh, louder noise elsewhere keeps Geb busy: a quieter one only wins once it has forgotten,
        // or if it comes from the same place (a player moving keeps refreshing the target)
        bool sameSpot = hasTarget && FlatDistance(sandPoint, target) < 3f;
        bool busy = hasTarget && targetAge < memoryTime && loudness < targetLoudness * 0.8f;
        if (busy && !sameSpot) return;
        // Once the rumble has started, Geb is committed: only the noise it is striking can move it
        if (State == GebState.Striking && !sameSpot) return;

        if (!sameSpot)                                     // a new place: progress is measured again
        {
            closestDistance = float.MaxValue;
            stuckTimer = 0f;
        }
        target = sandPoint;
        targetLoudness = loudness;
        targetAge = 0f;
        hasTarget = true;
        targetIsPlayer = player != null && FlatDistance(position, player.position) < lockDistance;
        if (State == GebState.Listening) ChangeState(GebState.Tracking);
    }

    // Seek with a stronger pull: SteeringAgent adds (desired - velocity) per Seek call, so calling it
    // huntGain times turns Geb that much faster (still capped by maxForce). A slow U-turn at 12 m/s
    // is what let a zigzagging player through. With a rock in the way it pulls normally, so the
    // obstacle avoidance still steers it around the rock (rocks stay cover).
    void Hunt(Vector3 point)
    {
        int pulls = RockInTheWay() ? 1 : Mathf.Max(1, huntGain);
        for (int i = 0; i < pulls; i++) steering.Seek(point);
    }

    // ---------- Vibrations ----------

    // The player's own speed (Time.deltaTime: the player is not frozen by the time stop)
    void TrackPlayerVelocity()
    {
        if (player == null || Time.deltaTime <= 0f) return;
        Vector3 velocity = (player.position - stepsPreviousPosition) / Time.deltaTime;
        velocity.y = 0f;
        if (velocity.sqrMagnitude > 400f) velocity = Vector3.zero;   // teleport (checkpoint, respawn)
        playerVelocity = Vector3.Lerp(playerVelocity, velocity, 1f - Mathf.Exp(-10f * Time.deltaTime));
        stepsPreviousPosition = player.position;
    }

    bool PlayerMakingNoise => playerNoise != null && playerNoise.Level != PlayerNoise.NoiseLevel.Silent && playerNoise.OnSand;

    // Are the player's steps loud enough to reach Geb from where it is?
    bool PlayerStepsHeard()
    {
        if (!PlayerMakingNoise) return false;
        bool running = playerNoise.Level == PlayerNoise.NoiseLevel.Running;
        float intensity = running ? playerNoise.runIntensity : playerNoise.walkIntensity;
        return intensity - FlatDistance(transform.position, player.position) / hearingRange > 0f;
    }

    // While the player keeps stepping on the sand, Geb follows the steps themselves, aiming where
    // the player will be in `lead` seconds. A silent player leaves it on the last point it felt.
    void FollowVibrations(float lead)
    {
        if (!targetIsPlayer || !PlayerStepsHeard()) return;
        Vector3 aim = player.position + playerVelocity * Mathf.Clamp(lead, 0f, maxLead);
        if (!FindSandPoint(aim, out Vector3 sandPoint)) return;
        target = sandPoint;
        targetAge = 0f;
        hasTarget = true;
    }

    // Projects a noise onto the sand of the territory. A stone landing on a rock island
    // gives the closest sand point next to it. False if the noise is too far from the field.
    bool FindSandPoint(Vector3 position, out Vector3 sandPoint)
    {
        sandPoint = position;
        if (territory == null) return false;

        Bounds b = territory.bounds;
        Vector3 clamped = new Vector3(Mathf.Clamp(position.x, b.min.x, b.max.x), position.y,
                                      Mathf.Clamp(position.z, b.min.z, b.max.z));
        if (FlatDistance(clamped, position) > maxNoiseOutside) return false;

        if (IsSand(clamped, out sandPoint)) return true;
        for (float radius = 1f; radius <= 5f; radius += 1f)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 offset = Quaternion.AngleAxis(i * 45f, Vector3.up) * Vector3.forward * radius;
                Vector3 p = clamped + offset;
                if (b.Contains(new Vector3(p.x, b.center.y, p.z)) && IsSand(p, out sandPoint)) return true;
            }
        }
        return false;
    }

    static readonly RaycastHit[] groundHits = new RaycastHit[8];

    // Looks straight down for the ground, skipping anything that moves (the player's
    // CharacterController, a thrown stone): only the static level counts as ground.
    static bool IsSand(Vector3 p, out Vector3 groundPoint)
    {
        groundPoint = p;
        int count = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 20f, p.z), Vector3.down, groundHits, 60f,
                                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        RaycastHit ground = default;
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = groundHits[i];
            if (h.rigidbody != null || h.collider is CharacterController) continue;
            if (h.distance < best)
            {
                best = h.distance;
                ground = h;
            }
        }
        if (best == float.MaxValue) return false;
        groundPoint = ground.point;
        return ground.collider.GetComponentInParent<SandSurface>() != null;
    }

    // ---------- States ----------

    void EnterListening()
    {
        hasTarget = false;
        targetIsPlayer = false;
        if (wanderAgility <= 0f) wanderAgility = steering.maxForce;
        steering.maxForce = wanderAgility;
        SetWake(false);
    }

    void TickListening()
    {
        steering.maxSpeed = wanderSpeed;
        if (territory != null && !IsAwayFromEdge(transform.position))
            steering.Seek(territory.bounds.center);   // too close to the edge: head back to the middle
        else
            steering.Wander(WorldTime.DeltaTime);
    }

    bool IsAwayFromEdge(Vector3 p)
    {
        Bounds b = territory.bounds;
        return p.x > b.min.x + edgeMargin && p.x < b.max.x - edgeMargin
            && p.z > b.min.z + edgeMargin && p.z < b.max.z - edgeMargin;
    }

    void EnterTracking()
    {
        stuckTimer = 0f;
        closestDistance = float.MaxValue;
        SetWake(true);
    }

    void TickTracking()
    {
        float dt = WorldTime.DeltaTime;
        targetAge += dt;
        if (targetAge > memoryTime * 2f)
        {
            ChangeState(GebState.Listening);   // lost the trail
            return;
        }

        FollowVibrations(FlatDistance(transform.position, target) / trackSpeed);
        steering.maxSpeed = trackSpeed;
        steering.maxForce = lockedAgility;
        Hunt(target);

        // A rock island between Geb and the noise can stop it, or make it circle around the rock
        // (avoidance and a normal-strength seek cancel out). If it gets no closer, it gives up and strikes there:
        // a stone landing behind a rock still diverts it. A player moving keeps the target moving,
        // so progress is measured against where the noise is now.
        float distance = FlatDistance(transform.position, target);
        if (distance < closestDistance - stuckProgress)
        {
            closestDistance = distance;
            stuckTimer = 0f;
        }
        else if (RockInTheWay()) stuckTimer += dt;
        else stuckTimer = 0f;                  // open sand: just a detour, keep chasing

        // On the player's steps it does not need to be right on them: the rumble keeps chasing
        float startDistance = targetIsPlayer && PlayerStepsHeard() ? lockedStrikeDistance : strikeStartDistance;
        if (distance < startDistance || stuckTimer > stuckTime) ChangeState(GebState.Striking);
    }

    void EnterStriking()
    {
        stateTimer = 0f;
        PlaySound(rumbleSound);
        SetWakeBoost(rumbleBoost);             // the sand boils over it: something is coming
        CameraShake.Shake(transform.position, rumbleShake, warningTime);
    }

    void TickStriking()
    {
        float dt = WorldTime.DeltaTime;
        stateTimer += dt;
        targetAge += dt;

        // During the rumble Geb keeps following the noise: running away on the sand is not enough
        FollowVibrations(rumbleLead);
        // Slows down on arrival at a still target (stone, frozen player): at full speed it would
        // overshoot. A moving player gets the full speed, or Geb would fall behind.
        float distance = FlatDistance(transform.position, target);
        float fullSpeed = trackSpeed * warningSpeedFactor;
        bool movingTarget = targetIsPlayer && PlayerStepsHeard();
        if (movingTarget)
        {
            // Matches the player's speed once under them: stays there without sloshing past
            steering.maxSpeed = Mathf.Min(fullSpeed, playerVelocity.magnitude + distance * 4f);
            Hunt(target);
        }
        else
        {
            steering.maxSpeed = Mathf.Min(fullSpeed, distance / Mathf.Max(warningTime - stateTimer, 0.05f) + 1f);
            if (distance > 0.3f) Hunt(target);
            else steering.Brake();
        }

        if (stateTimer >= warningTime) Strike();
    }

    void Strike()
    {
        if (eruption != null) eruption.Play();
        PlaySound(strikeSound);
        SetWakeBoost(1f);
        CameraShake.Shake(transform.position, strikeShake, 0.5f);
        // The hand reaches for the player when it is close, else towards the noise it answered
        bool playerClose = player != null && FlatDistance(player.position, transform.position) <= strikeRadius;
        if (waterClaw != null) waterClaw.Strike(playerClose ? player.position : target);

        // Only a player standing on the sand above Geb is hit: rock is safe. A player still moving
        // is caught in the whole hand; one who froze in place only right above it.
        float reach = PlayerMakingNoise ? strikeRadius : silentStrikeRadius;
        if (player != null && playerHealth != null && playerHealth.IsAlive
            && playerNoise != null && playerNoise.OnSand
            && FlatDistance(player.position, transform.position) <= reach)
        {
            Vector3 away = player.position - transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = player.forward;
            playerHealth.TakeDamage(new DamageInfo
            {
                amount = strikeDamage,
                point = transform.position,
                direction = away.normalized,
                source = gameObject
            });
        }
        hasTarget = false;                     // this noise has been answered
        targetIsPlayer = false;
        ChangeState(GebState.Recovering);
    }

    void EnterRecovering()
    {
        stateTimer = 0f;
        SetWake(false);
    }

    void TickRecovering()
    {
        stateTimer += WorldTime.DeltaTime;
        targetAge += WorldTime.DeltaTime;
        steering.Brake();
        // Still feeling the player's steps: it dives back at once
        float wait = hasTarget && targetIsPlayer && PlayerStepsHeard() ? recoverTime * 0.5f : recoverTime;
        if (stateTimer < wait) return;
        ChangeState(hasTarget && targetAge < memoryTime ? GebState.Tracking : GebState.Listening);
    }

    // ---------- Helpers ----------

    // Is a rock (or anything solid) between Geb and its target? The line stops 1 m short of the
    // target, so a stone lying on the noise or the player standing there does not count.
    bool RockInTheWay()
    {
        Vector3 from = transform.position + Vector3.up * 0.3f;   // just above the sand: low rocks count too
        Vector3 to = target + Vector3.up * 0.3f;
        Vector3 line = to - from;
        if (line.magnitude <= 1f) return false;
        to -= line.normalized * 1f;
        // The sand itself (a dune bump on the way) is not a rock: Geb swims through it
        line = to - from;
        int count = Physics.RaycastNonAlloc(from, line.normalized, rockHits, line.magnitude,
                                            steering.obstacleLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (rockHits[i].collider.GetComponentInParent<SandSurface>() == null) return true;
        return false;
    }

    static readonly RaycastHit[] rockHits = new RaycastHit[8];

    // Geb never leaves its sand field, and stays at the sand surface
    void StayInTerritory()
    {
        if (territory == null) return;
        Bounds b = territory.bounds;
        Vector3 p = transform.position;
        Vector3 clamped = new Vector3(Mathf.Clamp(p.x, b.min.x, b.max.x), p.y, Mathf.Clamp(p.z, b.min.z, b.max.z));
        if (IsSand(clamped, out Vector3 ground)) clamped.y = ground.y;
        transform.position = clamped;
    }

    float[] wakeBaseRates;

    void SetWakeBoost(float boost)
    {
        if (wake == null) return;
        if (wakeParticles == null) wakeParticles = wake.GetComponentsInChildren<ParticleSystem>(true);
        if (wakeBaseRates == null)
        {
            wakeBaseRates = new float[wakeParticles.Length];
            for (int i = 0; i < wakeParticles.Length; i++) wakeBaseRates[i] = wakeParticles[i].emission.rateOverTimeMultiplier;
        }
        for (int i = 0; i < wakeParticles.Length; i++)
        {
            ParticleSystem.EmissionModule emission = wakeParticles[i].emission;
            emission.rateOverTimeMultiplier = wakeBaseRates[i] * boost;
        }
    }

    // The wake stops throwing sand but lets what is in the air fall back (no popping out)
    void SetWake(bool visible)
    {
        if (wake == null) return;
        if (wakeParticles == null) wakeParticles = wake.GetComponentsInChildren<ParticleSystem>(true);
        if (visible)
        {
            wake.SetActive(true);
            foreach (ParticleSystem ps in wakeParticles) if (!ps.isEmitting) ps.Play();
        }
        else
        {
            foreach (ParticleSystem ps in wakeParticles) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    void PlaySound(AudioClip clip)
    {
        if (audioSource == null || clip == null) return;
        float volume = AudioManager.Instance != null ? AudioManager.Instance.SfxVolume : 1f;   // player's sound setting
        audioSource.PlayOneShot(clip, volume);
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
