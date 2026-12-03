public class EnemyIdleState : EnemyState
{
    public EnemyIdleState(Reina enemy, EnemyStateMachine machine) : base(enemy, machine) { }

    public override void EnterState()
    {
        enemy.StopWalking();
        enemy.PlayPose("cautionIdle_reina");
    }

    public override void PhysicsUpdate()
    {
        enemy.CheckEntry();
    }
}
