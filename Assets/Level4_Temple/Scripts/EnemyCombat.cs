using UnityEngine;
using UnityEngine.Events;

public class EnemyCombat : MonoBehaviour, IDamageable
{
    enum State { Idle, Chase, WindUp, Attack, Recovery, Stagger, Dead }
    [Header("Scene references")]
    [SerializeField, Tooltip("Ryu's physics body.")] Rigidbody2D player;
    [SerializeField, Tooltip("Front strike trigger.")] BoxCollider2D hitbox;
    [SerializeField, Tooltip("Body damage trigger.")] BoxCollider2D hurtbox;
    [SerializeField, Tooltip("Solid terrain for sight and ledge checks.")] LayerMask ground;
    [Header("Movement and reach (world units)")]
    [SerializeField, Tooltip("Start chasing within this distance.")] float detectionRange = 14;
    [SerializeField, Tooltip("Stop chasing beyond this distance.")] float loseInterestRange = 20;
    [SerializeField, Tooltip("Start a swing within this distance.")] float attackRange = 4.5f;
    [SerializeField, Tooltip("Horizontal chase speed.")] float speed = 3;
    [SerializeField, Tooltip("Idle chest center minus pivot, in local units (one pixel at 15 PPU).")] float chestOffset = 1f / 15f;
    [Header("Attack timing (seconds)")]
    [SerializeField, Min(.4f), Tooltip("Anticipation time.")] float windUp = .5f;
    [SerializeField, Min(.02f), Tooltip("Time the strike can deal damage.")] float active = .15f;
    [SerializeField, Min(.02f), Tooltip("Vulnerable follow-through.")] float recovery = .5f;
    [SerializeField, Tooltip("Delay after recovery.")] float cooldown = 1;
    [Header("Damage and reactions")]
    [SerializeField, Tooltip("Health at spawn.")] float maxHealth = 3;
    [SerializeField, Tooltip("Damage per axe strike.")] float damage = 10;
    [SerializeField, Tooltip("Horizontal hit recoil speed.")] float knockback = 2;
    [SerializeField, Tooltip("Normal hits can interrupt anticipation.")] bool hitInterruptsWindUp;
    [SerializeField, Tooltip("Hurt flash and normal parry duration.")] float flinch = .15f;
    [SerializeField, Tooltip("Perfect parry or heavy-hit stun duration.")] float stun = .8f;
    [SerializeField, Min(1), Tooltip("Incoming damage multiplier while staggered.")] float staggerDamageMultiplier = 1;
    [SerializeField, Tooltip("Protection from repeated heavy-hit stuns.")] float immunity = 1;
    [Header("Feedback")]
    public UnityEvent OnHurt, OnStaggered, OnDied, OnWindUpStarted, OnAttackHit;
    public UnityEvent<float> OnHitPlayer;

    Rigidbody2D body;
    BoxCollider2D solid;
    Animator anim;
    SpriteRenderer sprite;
    Collider2D[] playerShapes;
    IDamageable playerHealth;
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
    int attackID, lastIncoming;
    bool struck, ready;
    public bool IsHurtbox(Collider2D shape) => shape == hurtbox;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        solid = GetComponent<BoxCollider2D>();
        anim = GetComponent<Animator>();
        sprite = GetComponent<SpriteRenderer>();
        if (!player || !solid || !body || !anim || !sprite || !hitbox || !hurtbox)
        {
            Debug.LogWarning("EnemyCombat needs its body, animator, sprite, player and two trigger boxes.", this);
            enabled = false;
            return;
        }
        playerShapes = player.GetComponentsInChildren<Collider2D>(true);
        playerHealth = player.GetComponentInParent<IDamageable>();
        spawn = transform.position;
        rotation = transform.rotation;
        scale = transform.localScale;
        tint = sprite.color;
        ready = true;
        ResetState();
    }

    public void ResetState()
    {
        if (!ready) return;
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
            if (shape && !shape.isTrigger && shape.enabled)
                Physics2D.IgnoreCollision(solid, shape);
        }
        sprite.color = tint;
        health = maxHealth;
        nextAttack = immuneUntil = flashUntil = recoil = 0;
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
                OnWindUpStarted?.Invoke();
                break;
            case State.Attack:
                AttackPose(StrikeStart);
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
        if (state == State.Dead) return;
        if (!player || !player.gameObject.activeInHierarchy)
        {
            if (state != State.Idle) ChangeState(State.Idle);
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
                float duration = Mathf.Max(.4f, windUp);
                if (elapsed < duration / 2) Face(direction);
                AttackPose(Mathf.Lerp(0, .7f, elapsed / duration));
                if (elapsed >= duration) ChangeState(State.Attack);
                break;
            case State.Attack:
                AttackPose(Mathf.Lerp(StrikeStart, StrikeEnd, elapsed / active));
                CheckStrike();
                if (state == State.Attack && elapsed >= active) ChangeState(State.Recovery);
                break;
            case State.Recovery:
                body.velocity = new Vector2(0, body.velocity.y);
                AttackPose(Mathf.Lerp(StrikeEnd, 1.84f, elapsed / recovery));
                if (elapsed >= recovery)
                {
                    nextAttack = Time.time + cooldown;
                    ChangeState(State.Chase);
                }
                break;
            case State.Stagger:
                body.velocity = new Vector2(0, body.velocity.y);
                HurtPose(Mathf.Min(elapsed, LastHurtPose));
                if (elapsed >= staggerTime) ChangeState(State.Chase);
                break;
        }
        if (flashing && state != State.WindUp && state != State.Dead) body.velocity = new Vector2(recoil, body.velocity.y);
    }

    void UpdateChase(float distance, float direction)
    {
        float range = state == State.Idle ? detectionRange : loseInterestRange;
        if (distance > range || Physics2D.Linecast(hurtbox.bounds.center, player.worldCenterOfMass, ground))
        {
            if (state != State.Idle) ChangeState(State.Idle);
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
    }

    void Face(float direction)
    {
        if (Mathf.Sign(transform.localScale.x) == direction) return;
        body.position += Vector2.right * (2 * chestOffset * transform.lossyScale.x);
        transform.localScale = new Vector3(Mathf.Abs(scale.x) * direction, scale.y, scale.z);
    }

    void CheckStrike()
    {
        if (struck) return;
        foreach (Collider2D shape in playerShapes)
        {
            if (!shape || shape.isTrigger || !shape.enabled || !hitbox.IsTouching(shape)) continue;
            struck = true;
            if (playerHealth != null)
            {
                DamageInfo hit = new DamageInfo();
                hit.amount = damage;
                hit.attackID = attackID;
                hit.sourcePosition = body.position;
                playerHealth.TakeDamage(hit);
            }
            else
            {
                Debug.Log("Axe warrior hit Ryu for " + damage, this);
                OnHitPlayer?.Invoke(damage);
            }
            OnAttackHit?.Invoke();
            break;
        }
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!ready || state == State.Dead || info.amount <= 0) return;
        if (info.attackID != 0 && lastIncoming == info.attackID) return;
        lastIncoming = info.attackID;
        health -= info.amount * (state == State.Stagger ? staggerDamageMultiplier : 1);
        if (health <= 0)
        {
            ChangeState(State.Dead);
            anim.Update(0);
            sprite.color = tint;
            solid.enabled = hurtbox.enabled = false;
            body.simulated = false;
            OnDied?.Invoke();
            return;
        }
        recoil = Mathf.Sign(body.position.x - info.sourcePosition.x) * knockback;
        flashUntil = Time.time + flinch;
        OnHurt?.Invoke();
        if (info.staggers && Time.time >= immuneUntil && state != State.Stagger) Stun(stun);
        else if (state == State.WindUp && hitInterruptsWindUp) Stun(flinch);
    }

    public void OnParried(bool perfect)
    {
        if (!ready || (state != State.Attack && state != State.WindUp)) return;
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
