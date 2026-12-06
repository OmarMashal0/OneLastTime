using OneLastTime.Systems;
using UnityEngine;
using UnityEngine.Events;

public class Reina : Enemy, ILevel4Damageable
{
    public Collider2D CounterHurtbox => hurtbox;
    public float CounterReach => strike != null ? Vector2.Distance(transform.position, strike.transform.TransformPoint(strike.offset)) + Vector2.Scale(strike.size, strike.transform.lossyScale).magnitude * 0.5f + 1f : 2.3f;
    [Header("Duel")]
    [SerializeField] float health = 120f;
    [SerializeField] float walkSpeed = 10f;
    [SerializeField] BoxCollider2D arenaEntry;
    [SerializeField] float firstAttackDelay = 0.3f;
    [SerializeField] float attackCooldown = 0.35f;
    public UnityEvent OnFightStarted;
    public UnityEvent OnFightReset;
    [SerializeField] float reach = 3f;
    [SerializeField] float attackRange = 0.25f;
    [SerializeField] float stopDistance = 0.05f;
    [SerializeField] float stuckLimit = 2f;
    [SerializeField] float damage = 10f;
    [SerializeField] float windUp = 0.6f;
    [SerializeField] float recovery = 0.8f;
    [SerializeField] Transform arenaLeft;
    [SerializeField] Transform arenaRight;
    public UnityEvent OnDefeated;
    public UnityEvent<float> OnHitPlayer;

    public override float WindUp => Mathf.Max(0.4f, windUp);
    public override bool InCombatStance => anim.GetCurrentAnimatorStateInfo(0).IsName("unsheathed_idle_reina");
    public override float Recovery => Mathf.Max(0.4f, recovery);
    float nextAttack;
    Vector2 previousPlayerPosition;
    [Header("Arena greeting")]
    [SerializeField] TempleSubtitles subtitles;
    [SerializeField] string greeting = "Ryūnosuke, we finally meet.";
    [SerializeField] float greetingDuration = 3f;
    [SerializeField] AudioClip greetingVoice;
    float drawAt;
    bool greetingStarted;
    bool drawing;
    string movementPose;
    Animator anim;
    SpriteRenderer sprite;
    BoxCollider2D solid, strike, hurtbox;
    Rigidbody2D player;
    Collider2D[] playerShapes;
    ILevel4Damageable playerHealth;
    Vector2 spawn;
    Vector3 initialScale;
    Color tint;
    bool pierceNext, hit, ready;
    float staggerUntil, immuneUntil, flashUntil, stuckSince;
    int lastHit, attackID;
    float Left => arenaLeft ? arenaLeft.position.x : spawn.x - 20f;
    float Right => arenaRight ? arenaRight.position.x : spawn.x + 14f;

    void Start()
    {
        RB = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sprite = GetComponent<SpriteRenderer>();
        solid = GetComponent<BoxCollider2D>();
        Level4PlayerMovement movement = FindObjectOfType<Level4PlayerMovement>();
        if (!movement || !RB || !anim || !sprite || !solid || !arenaEntry || !movement.TryGetComponent(out player))
        {
            Debug.LogWarning("Reina needs her animator, sprite, body, collider, arena entry and Ryu's movement and body.", this);
            enabled = false;
            return;
        }
        playerShapes = player.GetComponentsInChildren<Collider2D>();
        playerHealth = player.GetComponent<ILevel4Damageable>();
        spawn = RB.position;
        initialScale = transform.localScale;
        tint = sprite.color;
        PlayPose("cautionIdle_reina");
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
        RB.angularVelocity = 0;
        RB.velocity = Vector2.zero;
        solid.enabled = true;
        hurtbox.enabled = false;
        drawing = false;
        greetingStarted = false;
        if (subtitles)
            subtitles.Hide(this);
        nextAttack = 0;
        stuckSince = Time.time;
        previousPlayerPosition = player.position;
        foreach (Collider2D shape in playerShapes)
            if (!shape.isTrigger)
                Physics2D.IgnoreCollision(solid, shape);
        CloseHitbox();
        pierceNext = false;
        staggerUntil = immuneUntil = flashUntil = 0;
        lastHit = 0;
        sprite.color = tint;
        StateMachine.Initialize(IdleState);
        anim.Update(0f);
        OnFightReset?.Invoke();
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

    public override void CheckEntry()
    {
        if (drawing)
        {
            if (InCombatStance)
            {
                hurtbox.enabled = true;
                nextAttack = Time.time + firstAttackDelay;
                staggerUntil = nextAttack;
                StateMachine.ChangeState(ChaseState);
                OnFightStarted?.Invoke();
            }
            return;
        }

        if (greetingStarted)
        {
            if (Time.time >= drawAt)
            {
                drawing = true;
                PlayPose("unsheath_reina");
            }
            return;
        }
        Vector2 position = player.position;
        bool entered = arenaEntry.OverlapPoint(position);
        if (!entered && previousPlayerPosition != position)
            entered = CrossedEntry(position);
        previousPlayerPosition = position;
        if (!entered || player.tag != "Player")
            return;
        FacePlayer();
        greetingStarted = true;
        float duration = greetingDuration;
        if (subtitles)
            duration = subtitles.Show(this, greeting, greetingDuration, greetingVoice);
        drawAt = Time.time + duration;
    }

    bool CrossedEntry(Vector2 position)
    {
        Vector2 delta = position - previousPlayerPosition;
        Ray path = new Ray(new Vector3(previousPlayerPosition.x, previousPlayerPosition.y, arenaEntry.bounds.center.z), delta);
        float distance;
        return arenaEntry.bounds.IntersectRay(path, out distance) && distance <= delta.magnitude;
    }

    public override void FacePlayer()
    {
        CheckForLeftOrRightFacing(Vector2.right * (player.position.x - RB.position.x));
    }

    public override void DecideMovement()
    {
        FacePlayer();
        float gap = GapToPlayer();
        if (gap <= attackRange && Time.time >= nextAttack)
        {
            StateMachine.ChangeState(AttackState);
            return;
        }
        float step = 0f;
        if (gap > stopDistance)
        {
            float stride = walkSpeed * Time.fixedDeltaTime;
            if (gap - stopDistance < stride)
                stride = gap - stopDistance;
            step = stride * Mathf.Sign(player.position.x - RB.position.x);
        }
        float moved = MoveInArena(step);
        if (moved != 0f || gap <= attackRange)
            stuckSince = Time.time;
        else if (Time.time - stuckSince >= stuckLimit)
            StateMachine.ChangeState(AttackState);
    }

    float GapToPlayer()
    {
        float otherHalf = 0f;
        foreach (Collider2D shape in playerShapes)
            if (!shape.isTrigger)
                otherHalf = Mathf.Max(otherHalf, shape.bounds.extents.x);
        return Mathf.Max(0f, Mathf.Abs(player.position.x - RB.position.x) - solid.bounds.extents.x - otherHalf);
    }

    float MoveInArena(float step)
    {
        float nextX = RB.position.x + step;
        Vector2 foot = new Vector2(nextX + Mathf.Sign(step) * solid.bounds.extents.x, solid.bounds.min.y + 0.2f);
        if (nextX < Left || nextX > Right || !Physics2D.Raycast(foot, Vector2.down, 0.8f, LayerMask.GetMask("ground")))
            step = 0;
        float speed = step / Time.fixedDeltaTime;
        RB.velocity = new Vector2(speed, RB.velocity.y);
        string pose = step == 0 ? "unsheathed_idle_reina" : "unsheathed_run_reina";
        if (movementPose != pose)
            PlayPose(pose);
        if (step != 0)
            anim.speed = Mathf.Abs(speed) / 9.86f;
        return step;
    }

    public override void FinishRecovery()
    {
        nextAttack = Time.time + attackCooldown;
    }

    public override void StopWalking()
    {
        RB.velocity = new Vector2(0, RB.velocity.y);
    }

    public override void PlayIdlePose()
    {
        PlayPose("cautionIdle_reina");
    }

    public override void PlayChasePose()
    {
        PlayPose("unsheathed_idle_reina");
    }

    public void PlayPose(string state)
    {
        anim.speed = 1;
        anim.Play(state, 0, 0);
        movementPose = state;
    }

    public override float PrepareAttack()
    {
        StopWalking();
        CheckForLeftOrRightFacing(Vector2.right * (player.position.x - RB.position.x));
        string pose = pierceNext ? "pierece_reina" : "slash_reina";
        pierceNext = !pierceNext;
        movementPose = pose;
        anim.Play(pose, 0, 0.15f);
        anim.Update(0);
        // Read the swing length while the clip still runs at speed 1, then freeze on the wind-up frame.
        float swing = anim.GetCurrentAnimatorStateInfo(0).length * 0.85f;
        anim.speed = 0;
        attackID = DamageInfo.NewAttackID();
        hit = false;
        return Mathf.Max(0.4f, swing);
    }

    public override void ReleaseAttack()
    {
        anim.speed = 1;
        strike.enabled = true;
        AudioManager.Play(Sfx.SwordSwing);
    }

    public override void CloseHitbox()
    {
        strike.enabled = false;
    }

    public override void CheckHit()
    {
        if (hit)
            return;
        foreach (Collider2D shape in playerShapes)
        {
            if (shape.isTrigger || !shape.enabled || !strike.Distance(shape).isOverlapped)
                continue;
            hit = true;
            AudioManager.Play(Sfx.SwordHit);
            if (playerHealth != null)
                playerHealth.TakeDamage(new DamageInfo { amount = damage, attacker = this, attackID = attackID, sourcePosition = RB.position });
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
        if (!ready || !hurtbox.enabled || CurrentHealth <= 0 || info.amount <= 0 || (info.attackID != 0 && info.attackID == lastHit))
            return;
        lastHit = info.attackID;
        Damage(info.amount);
    }

    public override void Damage(float amount)
    {
        if (!ready || !hurtbox.enabled || CurrentHealth <= 0 || amount <= 0)
            return;
        sprite.color = Color.Lerp(tint, Color.red, 0.5f);
        flashUntil = Time.time + 0.15f;
        AudioManager.Play(Sfx.SwordHit);
        base.Damage(amount);
    }

    public void OnParried(bool perfect)
    {
        if (!ready || !strike.enabled || CurrentHealth <= 0)
            return;
        StateMachine.ChangeState(ChaseState);
        anim.Play("block_reina", 0, 0.5f);
        anim.Update(0f);
        anim.speed = 0;
        movementPose = "block_reina";
        FinishRecovery();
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
        if (!ready || !hurtbox.enabled)
            return;
        CurrentHealth = 0;
        StopWalking();
        CloseHitbox();
        solid.enabled = hurtbox.enabled = false;
        RB.simulated = false;
        sprite.color = tint;
        anim.speed = 1;
        anim.Play("block_reina", 0, 0.999f);
        anim.Update(0);
        anim.speed = 0;
        OnDefeated?.Invoke();
    }
}
