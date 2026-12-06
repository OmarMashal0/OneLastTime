namespace Level5Hideout.Enemies
{
    public class YamiShieldedState : EnemyState
    {
        private readonly Yami yami;

        public YamiShieldedState(Yami yami, EnemyStateMachine machine) : base(yami, machine)
        {
            this.yami = yami;
        }

        public override void EnterState()
        {
            yami.StopWalking();
            yami.PlayIdlePose();
        }

        public override void PhysicsUpdate()
        {
            yami.CheckShield();
        }
    }

    public class YamiHurtState : EnemyState
    {
        private readonly Yami yami;

        public YamiHurtState(Yami yami, EnemyStateMachine machine) : base(yami, machine)
        {
            this.yami = yami;
        }

        public override void EnterState() => yami.BeginHurt();
        public override void PhysicsUpdate() => yami.CheckHurt();
    }

    public class YamiDeathState : EnemyState
    {
        private readonly Yami yami;

        public YamiDeathState(Yami yami, EnemyStateMachine machine) : base(yami, machine)
        {
            this.yami = yami;
        }

        public override void EnterState() => yami.PlayDeath();
    }
}
