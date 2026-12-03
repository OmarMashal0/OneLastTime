using UnityEngine;

public class Enemy : MonoBehaviour, IDamageable_Rewritten, IEnemyMoveable
{
    public float MaxHealth { get; set; } = 100f;
    public float CurrentHealth { get; set; }
    public Rigidbody2D RB { get; set; }
    public bool IsFacingRight { get; set; }
    public EnemyStateMachine StateMachine { get; set; }
    public EnemyIdleState IdleState { get; set; }
    public EnemyChaseState ChaseState { get; set; }
    public EnemyAttackState AttackState { get; set; }

    public float RandomMovementRange = 5f;
    public float RandomMovementSpeed = 1f;

    public virtual void Damage(float damageAmount)
    {
        if (CurrentHealth <= 0 || damageAmount <= 0)
            return;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - damageAmount);
        if (CurrentHealth == 0)
            Die();
    }

    public virtual void Die() { }

    public void MoveEnemy(Vector2 velocity)
    {
        RB.velocity = velocity;
        CheckForLeftOrRightFacing(velocity);
    }

    public void CheckForLeftOrRightFacing(Vector2 velocity)
    {
        if (velocity.x == 0)
            return;
        IsFacingRight = velocity.x > 0;
        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x);
        if (IsFacingRight)
            scale.x = -scale.x;
        transform.localScale = scale;
    }

    private void AnimationTriggerEvent(AnimationTriggerType triggerType)
    {
        StateMachine.CurrentEnemyState.AnimationTriggerEvent(triggerType);
    }

    public enum AnimationTriggerType { EnemyDamaged, PlayFootstepSound }
}
