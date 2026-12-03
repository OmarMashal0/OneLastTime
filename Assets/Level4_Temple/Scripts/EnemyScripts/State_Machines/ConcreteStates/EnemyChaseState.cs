public class EnemyChaseState : EnemyState
{
    public EnemyChaseState(Reina enemy, EnemyStateMachine machine) : base(enemy, machine) { }

    public override void EnterState()
    {
        enemy.StopWalking();
        enemy.PlayPose("unsheathed_idle_reina");
    }

    public override void PhysicsUpdate()
    {
        enemy.DecideMovement();
    }
}
