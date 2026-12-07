using OneLastTime.Systems;
using UnityEngine;
using UnityEngine.Events;

public class EnemyCombat : MonoBehaviour, ILevel4Damageable
{
    enum State { Idle, Chase, WindUp, Attack, Recovery, Stagger, Dead }
    public Collider2D CounterHurtbox => hurtbox;
    public float CounterReach => hitbox != null ? Vector2.Distance(transform.position, hitbox.transform.TransformPoint(hitbox.offset)) + Vector2.Scale(hitbox.size, hitbox.transform.lossyScale).magnitude * 0.5f + 1f : 2.3f;
    [Header("Scene references")]
    [SerializeField] Rigidbody2D player;
    [SerializeField] BoxCollider2D hitbox;
    [SerializeField] BoxCollider2D hurtbox;
    [SerializeField] LayerMask ground;
    [Header("Movement and reach (world units)")]
    [SerializeField] float detectionRange = 14;
    [SerializeField] float loseInterestRange = 20;
    [SerializeField] float attackRange = 4.5f;
    [SerializeField] float speed = 3;
    [SerializeField] float chestOffset = 1f / 15f;
    [Header("Attack timing (seconds)")]
    [SerializeField] float windUp = .5f;
    [SerializeField] float active = .15f;
    [SerializeField] float recovery = .5f;
    [SerializeField] float cooldown = 1;
    [Header("Damage and reactions")]
    [SerializeField] float maxHealth = 30;
    [SerializeField] float damage = 10;
    [SerializeField] float knockback = 2;
    [SerializeField] bool hitInterruptsWindUp;
    [SerializeField] float flinch = .15f;
    [SerializeField] float stun = .8f;
    [SerializeField] float staggerDamageMultiplier = 1;
    [SerializeField] float immunity = 1;
    [Header("Feedback")]
    public UnityEvent OnHurt, OnStaggered, OnDied, OnWindUpStarted, OnAttackHit;
    public UnityEvent<float> OnHitPlayer;

    Rigidbody2D body;
    BoxCollider2D solid;
    Animator anim;
    SpriteRenderer sprite;
    Collider2D[] playerShapes;
    ILevel4Damageable playerHealth;
    Vector3 spawn, scale;
    Quaternion rotation;
    Color tint;
    State state;
    float health;
    float elapsed;
    float nextAttack;
    float immuneUntil;
    float flashUntil;
    float recoil;
    float staggerTime;
    float nextFootstep;
    int attackID, lastIncoming;
    bool struck, ready;
    public bool IsDead => state == State.Dead;

    public bool IsHurtbox(Collider2D shape)
    {
        return shape == hurtbox;
    }

    void Start()
    {
        body = GetComponent<Rigidbody2D>();
        solid = GetComponent<BoxCollider2D>();
        anim = GetComponent<Animator>();
        sprite = GetComponent<SpriteRenderer>();
        if (player == null || !solid || !body || !anim || !sprite || !hitbox || !hurtbox)
        {
            Debug.LogWarning("EnemyCombat needs its body, animator, sprite, player and two trigger boxes.", this);
            enabled = false;
            return;
        }
        playerShapes = player.GetComponentsInChildren<Collider2D>(true);
        playerHealth = player.GetComponentInParent<ILevel4Damageable>();
        spawn = transform.position;
        rotation = transform.rotation;
        scale = transform.localScale;
        tint = sprite.color;
        ready = true;
        ResetState();
    }

    public void ResetState()
    {
        if (!ready)
            return;
        transform.SetPositionAndRotation(spawn, rotation);
        transform.localScale = scale;
        body.simulated = true;
        body.position = spawn;
        body.velocity = Vector2.zero;
        body.angularVelocity = 0;
        solid.enabled = true;
        hurtbox.enabled = true;
        foreach (Collider2D shape in playerShapes)
        {
            if (shape != null && !shape.isTrigger && shape.enabled)
                Physics2D.IgnoreCollision(solid, shape);
        }
        sprite.color = tint;
        health = maxHealth;
        nextAttack = 0;
        nextFootstep = 0;
        immuneUntil = 0;
        flashUntil = 0;
        recoil = 0;
        lastIncoming = 0;
        struck = false;
        anim.Rebind();
        ChangeState(State.Idle);
    }

    void ChangeState(State next)
    {
        state = next;
        elapsed = 0;
        hitbox.enabled = next == State.Attack;
        body.velocity = new Vector2(0, body.velocity.y);
        anim.SetFloat("Speed", 0);
        bool attacking = next == State.WindUp || next == State.Attack || next == State.Recovery;
        bool hurt = next == State.Stagger;
        anim.SetBool("isAttacking", attacking);
        anim.SetBool("isDamaged", hurt);
        anim.SetBool("isDead", next == State.Dead);
        anim.speed = attacking || hurt ? 0 : 1;
        switch (next)
        {
            case State.WindUp:
                AttackPose(0);
                AudioManager.Play(Sfx.GuardArmor, 0.65f);
                OnWindUpStarted?.Invoke();
                break;
            case State.Attack:
                AttackPose(StrikeStart);
                AudioManager.Play(Sfx.GuardSwing);
                attackID = DamageInfo.NewAttackID();
                struck = false;
                break;
            case State.Recovery:
                AttackPose(StrikeEnd);
                break;
            case State.Stagger:
                HurtPose(0);
                break;
            case State.Dead:
                anim.Play("Base Layer.dead_enemy", 0, 0);
                AudioManager.Play(Sfx.GuardArmor);
                break;
            default:
                anim.Play("Base Layer.idle_enemy", 0, 0);
                break;
        }
    }

    // Seconds on the authored clips. Gameplay timers control how long each phase lasts.
    const float StrikeStart = .8333333f;
    const float StrikeEnd = 1.1333333f;
    const float LastHurtPose = .21f;

    void AttackPose(float seconds)
    {
        anim.Play("Base Layer.Attack_enemy", 0, seconds / 1.85f);
    }

    void HurtPose(float seconds)
    {
        anim.Play("Base Layer.damaged_enemy", 0, seconds / .216667f);
    }

    void FixedUpdate()
    {
        UpdateCombat();
    }

    void UpdateCombat()
    {
        if (state == State.Dead)
            return;
        if (player == null || !player.gameObject.activeInHierarchy)
        {
            if (state != State.Idle)
                ChangeState(State.Idle);
            sprite.color = tint;
            body.velocity = new Vector2(0, body.velocity.y);
            return;
        }
        elapsed += Time.fixedDeltaTime;
        bool flashing = Time.time < flashUntil;
        sprite.color = flashing ? Color.Lerp(tint, Color.red, .55f) : tint;
        Vector2 delta = player.worldCenterOfMass - (Vector2)hurtbox.bounds.center;
        float direction = delta.x >= 0 ? 1 : -1;
        switch (state)
        {
            case State.Idle:
            case State.Chase:
                UpdateChase(delta.magnitude, direction);
                break;
            case State.WindUp:
                UpdateWindUp(direction);
                break;
            case State.Attack:
                UpdateAttack();
                break;
            case State.Recovery:
                UpdateRecovery();
                break;
            case State.Stagger:
                UpdateStagger();
                break;
        }
        if (flashing && state != State.WindUp && state != State.Dead)
            body.velocity = new Vector2(recoil, body.velocity.y);
    }

    void UpdateWindUp(float direction)
    {
        float duration = Mathf.Max(.4f, windUp);
        if (elapsed < duration / 2)
            Face(direction);
        AttackPose(Mathf.Lerp(0, .7f, elapsed / duration));
        if (elapsed >= duration)
            ChangeState(State.Attack);
    }

    void UpdateAttack()
    {
        AttackPose(Mathf.Lerp(StrikeStart, StrikeEnd, elapsed / active));
        CheckStrike();
        if (state == State.Attack && elapsed >= active)
            ChangeState(State.Recovery);
    }

    void UpdateRecovery()
    {
        body.velocity = new Vector2(0, body.velocity.y);
        AttackPose(Mathf.Lerp(StrikeEnd, 1.84f, elapsed / recovery));
        if (elapsed >= recovery)
        {
            nextAttack = Time.time + cooldown;
            ChangeState(State.Chase);
        }
    }

    void UpdateStagger()
    {
        body.velocity = new Vector2(0, body.velocity.y);
        HurtPose(elapsed < LastHurtPose ? elapsed : LastHurtPose);
        if (elapsed >= staggerTime)
            ChangeState(State.Chase);
    }

    void UpdateChase(float distance, float direction)
    {
        float range = state == State.Idle ? detectionRange : loseInterestRange;
        if (distance > range || Physics2D.Linecast(hurtbox.bounds.center, player.worldCenterOfMass, ground))
        {
            if (state != State.Idle)
                ChangeState(State.Idle);
            body.velocity = new Vector2(0, body.velocity.y);
            return;
        }

        state = State.Chase;
        Face(direction);
        if (distance <= attackRange && Time.time >= nextAttack)
        {
            ChangeState(State.WindUp);
            return;
        }

        Bounds bounds = solid.bounds;
        Vector2 frontFoot = new Vector2(bounds.center.x + direction * (bounds.extents.x + .25f), bounds.min.y + .35f);
        float walk = 0;
        if (distance > attackRange && Physics2D.Raycast(frontFoot, Vector2.down, 1, ground))
            walk = speed * direction;
        body.velocity = new Vector2(walk, body.velocity.y);
        anim.SetFloat("Speed", Mathf.Abs(walk));
        if (Mathf.Abs(walk) > 0.1f && Time.time >= nextFootstep &&
            Physics2D.Raycast(new Vector2(bounds.center.x, bounds.min.y + 0.15f), Vector2.down, 0.35f, ground))
        {
            nextFootstep = Time.time + 0.38f;
            AudioManager.Play(Sfx.GuardFootstep);
            AudioManager.Play(Sfx.GuardArmor, 0.3f);
        }
    }

    void Face(float direction)
    {
        if (Mathf.Sign(transform.localScale.x) == direction)
            return;
        body.position += Vector2.right * (2 * chestOffset * transform.lossyScale.x);
        transform.localScale = new Vector3(Mathf.Abs(scale.x) * direction, scale.y, scale.z);
    }

    void CheckStrike()
    {
        if (struck)
            return;
        foreach (Collider2D shape in playerShapes)
        {
            if (shape == null || shape.isTrigger || !shape.enabled || !hitbox.IsTouching(shape))
                continue;
            struck = true;
            if (playerHealth != null)
            {
                DamageInfo hit = new DamageInfo();
                hit.amount = damage;
                hit.attacker = this;
                hit.attackID = attackID;
                hit.sourcePosition = body.position;
                playerHealth.TakeDamage(hit);
            }
            else
            {
                Debug.Log("Axe warrior hit Ryu for " + damage, this);
                OnHitPlayer?.Invoke(damage);
            }
            AudioManager.Play(Sfx.SwordHit);
            OnAttackHit?.Invoke();
            break;
        }
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!ready || state == State.Dead || info.amount <= 0)
            return;
        if (info.attackID != 0 && lastIncoming == info.attackID)
            return;
        lastIncoming = info.attackID;
        float damageTaken = info.amount;
        if (state == State.Stagger)
            damageTaken *= staggerDamageMultiplier;
        health -= damageTaken;
        AudioManager.Play(Sfx.GuardArmor, 0.75f);
        if (health <= 0)
        {
            ChangeState(State.Dead);
            anim.Update(0);
            sprite.color = tint;
            solid.enabled = false;
            hurtbox.enabled = false;
            body.simulated = false;
            OnDied?.Invoke();
            return;
        }
        recoil = Mathf.Sign(body.position.x - info.sourcePosition.x) * knockback;
        flashUntil = Time.time + flinch;
        OnHurt?.Invoke();
        if (info.staggers && Time.time >= immuneUntil && state != State.Stagger)
            Stun(stun);
        else if (state == State.WindUp && hitInterruptsWindUp)
            Stun(flinch);
    }

    public void OnParried(bool perfect)
    {
        if (!ready || (state != State.Attack && state != State.WindUp))
            return;
        struck = true;
        if (perfect)
        {
            Stun(stun);
            return;
        }
        ChangeState(State.Recovery);
        flashUntil = Time.time + flinch;
        recoil = 0;
    }

    void Stun(float seconds)
    {
        staggerTime = seconds;
        immuneUntil = Time.time + seconds + immunity;
        nextAttack = Time.time + seconds + cooldown;
        ChangeState(State.Stagger);
        OnStaggered?.Invoke();
    }
}
