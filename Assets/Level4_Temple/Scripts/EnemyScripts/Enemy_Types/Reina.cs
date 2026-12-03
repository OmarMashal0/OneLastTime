using UnityEngine;
using UnityEngine.Events;

public class Reina : Enemy, IDamageable
{
    [Header("Duel")]
    [SerializeField] float health = 12f;
    [SerializeField] float walkSpeed = 3f;
    [SerializeField] float reach = 3f;
    [SerializeField] float damage = 10f;
    [SerializeField] float windUp = 0.6f;
    [SerializeField] float recovery = 0.8f;
    [SerializeField] Transform arenaLeft;
    [SerializeField] Transform arenaRight;
    public UnityEvent OnDefeated;
    public UnityEvent<float> OnHitPlayer;

    public float WindUp => Mathf.Max(0.4f, windUp);
    public float Recovery => recovery;
    Animator anim;
    SpriteRenderer sprite;
    BoxCollider2D solid, strike, hurtbox;
    Rigidbody2D player;
    Collider2D[] playerShapes;
    IDamageable playerHealth;
    Vector2 spawn;
    Vector3 initialScale;
    Color tint;
    bool pierceNext, hit, ready;
    float staggerUntil, immuneUntil, flashUntil;
    int lastHit, attackID;
    float Left => arenaLeft ? arenaLeft.position.x : spawn.x - 20f;
    float Right => arenaRight ? arenaRight.position.x : spawn.x + 14f;

    void Start()
    {
        RB = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sprite = GetComponent<SpriteRenderer>();
        solid = GetComponent<BoxCollider2D>();
        PlayerMovement movement = FindObjectOfType<PlayerMovement>();
        if (!movement || !RB || !anim || !sprite || !solid || !movement.TryGetComponent(out player))
        {
            Debug.LogWarning("Reina needs her animator, sprite, body, collider and Ryu's movement and body.", this);
            enabled = false;
            return;
        }
        playerShapes = player.GetComponentsInChildren<Collider2D>();
        playerHealth = player.GetComponent<IDamageable>();
        spawn = RB.position;
        initialScale = transform.localScale;
        tint = sprite.color;
        PlayPose("idle_reina");
        anim.Update(0f);
        // Keep the collider bottom at the boots when the sprite changes pose.
        solid.offset = new Vector2(0f, sprite.sprite.bounds.min.y + solid.size.y * 0.5f);
        hurtbox = MakeTrigger("Hurtbox", solid.size, solid.offset);
        strike = MakeTrigger("Sword hitbox", new Vector2(reach, 2f), Vector2.left * reach * 0.5f);
        StateMachine = new EnemyStateMachine();
        IdleState = new EnemyIdleState(this, StateMachine);
        ChaseState = new EnemyChaseState(this, StateMachine);
        AttackState = new EnemyAttackState(this, StateMachine);
        ready = true;
        ResetState();
    }

    BoxCollider2D MakeTrigger(string label, Vector2 size, Vector2 offset)
    {
        GameObject child = new GameObject(label);
        child.layer = gameObject.layer;
        child.transform.SetParent(transform, false);
        BoxCollider2D box = child.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = size;
        box.offset = offset;
        return box;
    }

    public void ResetState()
    {
        if (!ready)
            return;
        MaxHealth = health;
        CurrentHealth = health;
        transform.localScale = initialScale;
        IsFacingRight = initialScale.x < 0;
        RB.simulated = true;
        RB.position = spawn;
        RB.velocity = Vector2.zero;
        solid.enabled = hurtbox.enabled = true;
        foreach (Collider2D shape in playerShapes)
            if (!shape.isTrigger)
                Physics2D.IgnoreCollision(solid, shape);
        CloseHitbox();
        pierceNext = false;
        staggerUntil = immuneUntil = flashUntil = 0;
        lastHit = 0;
        sprite.color = tint;
        StateMachine.Initialize(IdleState);
    }

    void FixedUpdate()
    {
        StepDuel();
    }

    void StepDuel()
    {
        if (CurrentHealth <= 0)
            return;
        if (Time.time >= flashUntil)
            sprite.color = tint;
        if (Time.time >= staggerUntil)
            StateMachine.CurrentEnemyState.PhysicsUpdate();
    }

    public bool PlayerInArena()
    {
        return player.position.x >= Left && player.position.x <= Right &&
               Mathf.Abs(player.position.y - spawn.y) < 8f;
    }

    public bool InReach()
    {
        return Mathf.Abs(player.position.x - RB.position.x) <= reach;
    }

    public void Approach()
    {
        float speed = Mathf.Sign(player.position.x - RB.position.x) * walkSpeed;
        float nextX = RB.position.x + speed * Time.fixedDeltaTime;
        Vector2 foot = new Vector2(nextX + Mathf.Sign(speed) * solid.bounds.extents.x, solid.bounds.min.y + 0.2f);
        if (nextX < Left || nextX > Right || !Physics2D.Raycast(foot, Vector2.down, 0.8f, LayerMask.GetMask("ground")))
            speed = 0;
        MoveEnemy(new Vector2(speed, RB.velocity.y));
    }

    public void StopWalking()
    {
        RB.velocity = new Vector2(0, RB.velocity.y);
    }

    public void PlayPose(string state)
    {
        anim.speed = 1;
        anim.Play(state, 0, 0);
    }

    public float PrepareAttack()
    {
        StopWalking();
        CheckForLeftOrRightFacing(Vector2.right * (player.position.x - RB.position.x));
        string pose = pierceNext ? "pierece_reina" : "slash_reina";
        pierceNext = !pierceNext;
        anim.Play(pose, 0, 0.15f);
        anim.Update(0);
        anim.speed = 0;
        attackID = DamageInfo.NewAttackID();
        hit = false;
        return anim.GetCurrentAnimatorStateInfo(0).length * 0.85f;
    }

    public void ReleaseAttack()
    {
        anim.speed = 1;
        strike.enabled = true;
    }

    public void CloseHitbox()
    {
        strike.enabled = false;
    }

    public void CheckHit()
    {
        if (hit)
            return;
        foreach (Collider2D shape in playerShapes)
        {
            if (shape.isTrigger || !shape.enabled || !strike.Distance(shape).isOverlapped)
                continue;
            hit = true;
            if (playerHealth != null)
                playerHealth.TakeDamage(new DamageInfo { amount = damage, attackID = attackID, sourcePosition = RB.position });
            else
            {
                OnHitPlayer?.Invoke(damage);
                Debug.Log("Reina hit Ryu for " + damage, this);
            }
            return;
        }
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!ready || CurrentHealth <= 0 || info.amount <= 0 || (info.attackID != 0 && info.attackID == lastHit))
            return;
        lastHit = info.attackID;
        Damage(info.amount);
    }

    public override void Damage(float amount)
    {
        if (!ready || CurrentHealth <= 0 || amount <= 0)
            return;
        sprite.color = Color.Lerp(tint, Color.red, 0.5f);
        flashUntil = Time.time + 0.15f;
        base.Damage(amount);
    }

    public void OnParried(bool perfect)
    {
        if (!ready || !strike.enabled || CurrentHealth <= 0)
            return;
        StateMachine.ChangeState(IdleState);
        if (perfect && Time.time >= immuneUntil)
        {
            staggerUntil = Time.time + 0.65f;
            immuneUntil = staggerUntil + 1.2f;
            Damage(3);
        }
        else
            staggerUntil = Time.time + 0.15f;
    }

    public override void Die()
    {
        if (!ready || !solid.enabled)
            return;
        CurrentHealth = 0;
        StopWalking();
        CloseHitbox();
        solid.enabled = hurtbox.enabled = false;
        RB.simulated = false;
        sprite.color = tint;
        PlayPose("idle_reina");
        anim.Update(0);
        anim.speed = 0;
        OnDefeated?.Invoke();
    }
}
