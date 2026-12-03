public class EnemyChaseState : EnemyState
{
    public EnemyChaseState(Reina enemy, EnemyStateMachine machine) : base(enemy, machine) { }

    public override void EnterState()
    {
        enemy.PlayPose("unsheathed_walk_Reina");
    }

    public override void PhysicsUpdate()
    {
        if (!enemy.PlayerInArena())
            enemyStateMachine.ChangeState(enemy.IdleState);
        else if (enemy.InReach())
            enemyStateMachine.ChangeState(enemy.AttackState);
        else
            enemy.Approach();
    }
}
