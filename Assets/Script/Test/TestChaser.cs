using UnityEngine;

// Test enemy: chases the player around obstacles and stops close to them (S1-J3).
public class TestChaser : EnemyBase<TestChaser.ChaserState>
{
    public enum ChaserState { Idle, Chase, Dead }

    [Header("Ranges")]
    public float detectRange = 15f;
    public float stopDistance = 1.8f;

    protected override void SetupStates()
    {
        fsm.Add(ChaserState.Idle, tick: TickIdle);
        fsm.Add(ChaserState.Chase, tick: TickChase);
        fsm.Add(ChaserState.Dead, tick: () => steering.Brake());
        ChangeState(ChaserState.Idle);
    }

    void TickIdle()
    {
        steering.Brake();
        if (DistanceToPlayer < detectRange) ChangeState(ChaserState.Chase);
    }

    void TickChase()
    {
        if (DistanceToPlayer > detectRange * 1.2f) ChangeState(ChaserState.Idle);
        else if (DistanceToPlayer < stopDistance) steering.Brake();
        else steering.Pursue(player.position, PlayerVelocity);
    }

    protected override void OnDied()
    {
        ChangeState(ChaserState.Dead);
        Destroy(gameObject, 1f);
    }

    [ContextMenu("Toggle time stop")]
    void ToggleTimeStop()
    {
        WorldTime.Scale = WorldTime.Scale > 0f ? 0f : 1f;
        Debug.Log("WorldTime.Scale = " + WorldTime.Scale);
    }
}