using System;
using UnityEngine;

// Shared base for every enemy: links Health, a state machine and the SteeringAgent.
// Enemies belong to the world, so they only move on WorldTime: the time stop freezes them.
[RequireComponent(typeof(Health), typeof(SteeringAgent))]
public abstract class EnemyBase<TState> : MonoBehaviour where TState : Enum
{
    [Header("Debug")]
    [SerializeField] string currentState;   // shown in the inspector

    protected Health health;
    protected SteeringAgent steering;
    protected readonly StateMachine<TState> fsm = new StateMachine<TState>();
    protected Transform player;

    Vector3 lastPlayerPosition;

    public TState State => fsm.Current;
    protected Vector3 PlayerVelocity { get; private set; }
    protected float DistanceToPlayer =>
        player != null ? Vector3.Distance(transform.position, player.position) : Mathf.Infinity;

    protected virtual void Awake()
    {
        health = GetComponent<Health>();
        steering = GetComponent<SteeringAgent>();
        health.Died += OnDied;
        SetupStates();
    }

    protected virtual void Start()
    {
        GameObject go = GameObject.FindWithTag("Player");
        if (go == null)
        {
            Debug.LogWarning(name + ": no object tagged Player in the scene.", this);
            return;
        }
        player = go.transform;
        lastPlayerPosition = player.position;
        steering.ignoreTarget = player;
    }

    protected virtual void OnDestroy()
    {
        if (health != null) health.Died -= OnDied;
    }

    protected virtual void Update()
    {
        float dt = WorldTime.DeltaTime;
        if (dt <= 0f) return;            // time stop: nothing moves, nothing thinks

        TrackPlayer();
        fsm.Tick();
        steering.Tick(dt);
    }

    // Use this instead of fsm.ChangeState so the inspector shows the state.
    protected void ChangeState(TState next)
    {
        fsm.ChangeState(next);
        currentState = next.ToString();
    }

    void TrackPlayer()
    {
        if (player == null || Time.deltaTime <= 0f) return;
        PlayerVelocity = (player.position - lastPlayerPosition) / Time.deltaTime;
        lastPlayerPosition = player.position;
    }

    // Each enemy declares its states with fsm.Add(...) here, then picks the first one.
    protected abstract void SetupStates();

    // Called once, when Health reaches zero.
    protected abstract void OnDied();
}