namespace Level5Hideout.Enemies
{
    public class EnemyIdleState : EnemyState
    {
        public EnemyIdleState(Enemy enemy, EnemyStateMachine machine) : base(enemy, machine) { }

        public override void EnterState()
        {
            enemy.StopWalking();
            enemy.PlayIdlePose();
        }

        public override void PhysicsUpdate()
        {
            enemy.CheckEntry();
        }
    }
}
