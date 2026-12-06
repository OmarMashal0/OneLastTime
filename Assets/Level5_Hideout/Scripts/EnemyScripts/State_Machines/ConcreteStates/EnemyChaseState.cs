namespace Level5Hideout.Enemies
{
    public class EnemyChaseState : EnemyState
    {
        public EnemyChaseState(Enemy enemy, EnemyStateMachine machine) : base(enemy, machine) { }

        public override void EnterState()
        {
            enemy.StopWalking();
            enemy.PlayChasePose();
        }

        public override void PhysicsUpdate()
        {
            enemy.DecideMovement();
        }
    }
}
