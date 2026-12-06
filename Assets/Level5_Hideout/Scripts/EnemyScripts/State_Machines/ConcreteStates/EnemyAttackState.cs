using UnityEngine;

namespace Level5Hideout.Enemies
{
    public class EnemyAttackState : EnemyState
    {
        public EnemyAttackState(Enemy enemy, EnemyStateMachine machine) : base(enemy, machine) { }

        float elapsed;
        bool swinging;
        bool recovering;
        float swingLength;

        public override void EnterState()
        {
            elapsed = 0f;
            swinging = false;
            recovering = false;
            swingLength = enemy.PrepareAttack();
        }

        public override void PhysicsUpdate()
        {
            elapsed += Time.fixedDeltaTime;
            if (recovering)
            {
                enemy.FacePlayer();
                if (elapsed >= enemy.Recovery)
                {
                    enemy.FinishRecovery();
                    enemyStateMachine.ChangeState(enemy.ChaseState);
                }
                return;
            }
            if (!swinging)
            {
                if (elapsed < enemy.WindUp)
                    return;
                enemy.ReleaseAttack();
                swinging = true;
                elapsed = 0f;
            }
            if (elapsed < swingLength * 0.5f)
                enemy.CheckHit();
            else
                enemy.CloseHitbox();
            if (enemy.InCombatStance || elapsed >= swingLength)
            {
                enemy.BeginRecovery();
                recovering = true;
                elapsed = 0f;
            }
        }

        public override void ExitState()
        {
            enemy.CloseHitbox();
        }
    }
}
