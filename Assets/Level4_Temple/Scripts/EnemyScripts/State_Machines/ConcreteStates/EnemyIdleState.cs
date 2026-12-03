public class EnemyIdleState : EnemyState
{
    public EnemyIdleState(Reina enemy, EnemyStateMachine machine) : base(enemy, machine) { }

    public override void EnterState()
    {
        enemy.StopWalking();
        enemy.PlayPose("idle_reina");
    }

    public override void PhysicsUpdate()
    {
        if (enemy.PlayerInArena())
            enemyStateMachine.ChangeState(enemy.ChaseState);
    }
}
