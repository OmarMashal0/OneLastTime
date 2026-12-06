using OneLastTime.Systems;
using UnityEngine;
using UnityEngine.Events;

// The hallucinated enemy. It walks at Ryu and swipes at him like a normal enemy,
// but the hits are ghost hits that never take his last health. Three distinct hits dissolve it.
public class FakeEnemy : Enemy, ILevel4Damageable
{
    public Collider2D CounterHurtbox => hurtbox;
    public float CounterReach => hitbox != null ? Vector2.Distance(transform.position, hitbox.transform.TransformPoint(hitbox.offset)) + Vector2.Scale(hitbox.size, hitbox.transform.lossyScale).magnitude * 0.5f + 1f : 2.3f;
    [Header("Scene references")]
    [SerializeField] BoxCollider2D hitbox;
    [SerializeField] BoxCollider2D hurtbox;
    [SerializeField] LayerMask ground;

    [Header("Ghost damage")]
    [SerializeField] float ghostDamage = 2f;

    [Header("Ghost look")]
    [SerializeField, Range(0f, 1f)]
    float opacity = .45f;

    [Header("Attack timing (seconds)")]
    [SerializeField] float windUp = .5f;
    [SerializeField] float active = .15f;
    [SerializeField] float recovery = .5f;
    [SerializeField] float attackCooldown = 1f;
    [SerializeField] float wakeDelay;

    [Header("Movement (world units)")]
    [SerializeField] float detectRange = 12f;
    [SerializeField] float attackRange = .2f;
    [SerializeField] float stopDistance = .05f;
    [SerializeField] float maxStepHeight = 1.25f;
    [SerializeField] float walkSpeed = 2.5f;
    [SerializeField] float roamRange = 8f;
    [SerializeField] bool spriteFacesRight = true;

    [Header("Attack animation (normalised clip time)")]
    [SerializeField, Range(0f, 1f)] float swordStrikePose = .62f;
    [SerializeField, Range(0f, 1f)] float swordEndPose = .97f;
    [SerializeField] HallucinationSystem hallucinations;
    [Header("Events")]
    public UnityEvent<int> OnGhostHit;
    public UnityEvent OnDissolved;

    [Header("Appearance and hits")]
    [SerializeField] int hitsToKill = 3;
    [SerializeField] float appearanceTime = .3f, dissolveTime = .4f, flinchTime = .15f;
    [SerializeField] bool interruptWindUp;
    public UnityEvent OnFakeEnemyHit = new UnityEvent();
    public UnityEvent OnFakeEnemyDied = new UnityEvent();
    Color baseTint;
    float appearedAt, nextHit, flinchUntil, dissolveAlpha;

    const string IdlePose = "FakeEnemy_idle";
    const string RunPose = "FakeEnemy_run";
    const string AttackPose = "FakeEnemy_attack";


    Animator anim;
    SpriteRenderer sprite;
    Rigidbody2D player;
    Collider2D[] playerShapes;
    Vector2 spawn;
    Vector3 spawnScale;
    string movementPose;
    bool ready, awake, struck, attacking;
    float attackClipLength = 1f;
    float wakeAt, dissolveAt, nextAttack;
    int lastHit;

    public override float WindUp => Mathf.Max(.4f, windUp);
    public override float Recovery => recovery;

    void Start()
    {
        RB = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sprite = GetComponent<SpriteRenderer>();
        Level4PlayerMovement movement = FindObjectOfType<Level4PlayerMovement>();
        if (!RB || !anim || !sprite || !hitbox || !hurtbox || !movement || !movement.TryGetComponent(out player))
        {
            Debug.LogWarning("FakeEnemy needs a Rigidbody2D, an Animator, two trigger boxes and Ryu's body.", this);
            enabled = false;
            return;
        }
        if (!hallucinations)
            hallucinations = FindObjectOfType<HallucinationSystem>();
        playerShapes = player.GetComponentsInChildren<Collider2D>();
        spawn = RB.position;
        spawnScale = transform.localScale;
        StateMachine = new EnemyStateMachine();
        IdleState = new EnemyIdleState(this, StateMachine);
        ChaseState = new EnemyChaseState(this, StateMachine);
        AttackState = new EnemyAttackState(this, StateMachine);
        baseTint = Color.Lerp(sprite.color, new Color(.87f, .91f, 1f), .45f);
        ready = true;
        ResetState();
    }

    void FixedUpdate()
    {
        StepGhost();
    }

    void StepGhost()
    {
        if (!ready)
            return;

        ApplyOpacity();

        // Vanishes a moment after the hit that dissolved it.
        if (CurrentHealth <= 0)
        {
            if (Time.time >= dissolveAt)
                gameObject.SetActive(false);
            return;
        }

        if (Time.time < appearedAt + appearanceTime || (Time.time < flinchUntil && !attacking))
            return;
        hurtbox.enabled = true;

        StepBehaviour();
    }

    void StepBehaviour()
    {
        if (!awake)
        {
            if (Time.time >= wakeAt)
                Wake();
            return;
        }

        if (!player.gameObject.activeInHierarchy)
        {
            // Ryu died or respawned mid-swing. Release the frozen attack instead of leaving
            // the Animator parked on a sword frame for the rest of the scene.
            CancelAttack();
            StopWalking();
            return;
        }

        StateMachine.CurrentEnemyState.PhysicsUpdate();
    }

    public void ResetState()
    {
        if (!ready)
            return;

        gameObject.SetActive(true);
        MaxHealth = Mathf.Max(1, hitsToKill) * 10;
        appearedAt = Time.time;
        nextHit = flinchUntil = 0f;
        CurrentHealth = MaxHealth;
        RB.simulated = true;
        RB.position = spawn;
        RB.velocity = Vector2.zero;
        RB.angularVelocity = 0f;
        transform.localScale = spawnScale;
        IsFacingRight = spawnScale.x < 0f;
        hitbox.enabled = false;
        hurtbox.enabled = false;
        ResetAttack();
    }

    void ResetAttack()
    {
        struck = false;
        attacking = false;
        movementPose = "";
        nextAttack = 0f;
        lastHit = 0;
        dissolveAt = 0f;
        awake = wakeDelay <= 0f;
        wakeAt = awake ? 0f : Time.time + wakeDelay;
        anim.speed = 1f;
        StateMachine.Initialize(IdleState);
        anim.Update(0f);
        ApplyOpacity();
    }

    // The ghost is a vision, so it keeps the ghost look instead of the solid enemy sprite.
    void ApplyOpacity()
    {
        if (!sprite)
            return;
        Color colour = Time.time < flinchUntil ? Color.white : baseTint;
        float fade = appearanceTime <= 0 ? 1f : Mathf.Clamp01((Time.time - appearedAt) / appearanceTime);
        colour.a = opacity * fade * (.95f + .05f * Mathf.Sin(Time.time * 3f));
        if (CurrentHealth <= 0)
            colour.a = dissolveAlpha * Mathf.Clamp01((dissolveAt - Time.time) / Mathf.Max(.001f, dissolveTime));
        sprite.color = colour;
    }

    public override void CheckEntry()
    {
        // Stay idle while Ryu cannot be chased, so an aborted attack never turns into a walk to a corpse.
        if (!player.gameObject.activeInHierarchy)
            return;
        if (Vector2.Distance(player.position, RB.position) <= detectRange)
            StateMachine.ChangeState(ChaseState);
    }

    public override void DecideMovement()
    {
        if (Vector2.Distance(player.position, RB.position) > detectRange)
        {
            StateMachine.ChangeState(IdleState);
            return;
        }

        FacePlayer();
        float gap = GapToPlayer();
        if (gap <= attackRange && hurtbox.bounds.min.y <= player.position.y + hurtbox.bounds.size.y &&
            hurtbox.bounds.max.y >= player.position.y && Time.time >= nextAttack)
        {
            TryStartAttack();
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
        MoveInRoam(step);
    }

    void TryStartAttack()
    {
        if (!hallucinations || hallucinations.CanStartWindUp())
            StateMachine.ChangeState(AttackState);
    }

    // Distance between the ghost's edge and Ryu's edge, not between their centres.
    float GapToPlayer()
    {
        float playerHalf = 0f;
        foreach (Collider2D shape in playerShapes)
            if (!shape.isTrigger)
                playerHalf = Mathf.Max(playerHalf, shape.bounds.extents.x);
        return Mathf.Max(0f, Mathf.Abs(player.position.x - RB.position.x) - hurtbox.bounds.extents.x - playerHalf);
    }

    void MoveInRoam(float step)
    {
        float nextX = RB.position.x + step;
        if (step == 0f || Mathf.Abs(nextX - spawn.x) > roamRange)
        {
            StopWalking();
            PlayIdlePose();
            return;
        }

        // Probe above the next tread so a raised step can be found from below.
        Vector2 origin = new Vector2(nextX, RB.position.y + maxStepHeight + .05f);
        RaycastHit2D floor = Physics2D.Raycast(origin, Vector2.down, maxStepHeight + .85f, ground);
        if (!floor || floor.normal.y < .5f)
        {
            StopWalking();
            PlayIdlePose();
            return;
        }
        RB.MovePosition(new Vector2(nextX, floor.point.y + .04f));
        PlayChasePose();
    }

    // Points the ghost at a world x. Used once, right after it appears beside Ryu.
    public void FaceTowards(float x)
    {
        Vector3 scale = transform.localScale;
        bool faceRight = spriteFacesRight ? x >= transform.position.x : x < transform.position.x;
        scale.x = Mathf.Abs(scale.x) * (faceRight ? 1f : -1f);
        transform.localScale = scale;
    }

    public override void FacePlayer()
    {
        float direction = player.position.x - RB.position.x;
        if (direction == 0f)
            return;

        bool facingRight = direction > 0f;
        if (!spriteFacesRight)
            facingRight = !facingRight;

        IsFacingRight = facingRight;
        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x);
        if (!facingRight)
            scale.x = -scale.x;
        transform.localScale = scale;
    }

    public override void StopWalking()
    {
        RB.velocity = Vector2.zero;
    }

    public override void PlayIdlePose()
    {
        PlayPose(IdlePose);
    }

    public override void PlayChasePose()
    {
        PlayPose(RunPose);
    }

    void PlayPose(string pose)
    {
        if (movementPose == pose)
            return;
        movementPose = pose;
        anim.speed = 1f;
        anim.Play(pose, 0, 0f);
    }

    public override float PrepareAttack()
    {
        StopWalking();
        FacePlayer();
        struck = false;
        hitbox.enabled = false;
        attacking = true;
        movementPose = AttackPose;
        anim.speed = 1f;
        anim.Play(AttackPose, 0, 0f);
        anim.Update(0f);
        attackClipLength = Mathf.Max(.001f, anim.GetCurrentAnimatorStateInfo(0).length);

        // Play the wind-up frames before the hitbox opens.
        anim.speed = swordStrikePose * attackClipLength / WindUp;
        return SwingWindow();
    }

    public override void ReleaseAttack()
    {
        PlayAttackSegment(swordStrikePose, swordEndPose);
        AudioManager.Play(Sfx.SwordSwing, 0.65f);
        hitbox.enabled = true;
    }

    // Runs the next slice of the attack clip over the gameplay swing window.
    void PlayAttackSegment(float from, float to)
    {
        float length = Mathf.Max(.001f, (to - from) * attackClipLength);
        anim.speed = length / SwingWindow();
        anim.Play(AttackPose, 0, from);
    }

    float SwingWindow()
    {
        return Mathf.Max(.1f, active) * 2f;
    }

    public override void BeginRecovery()
    {
        if (!attacking)
            return;

        CloseHitbox();
        // Ease through the clip's closing frames for the whole recovery instead of letting the
        // clip loop back into the wind-up, which read as the ghost being stuck mid-swing.
        float from = swordEndPose;
        float tail = Mathf.Max(.001f, (1f - from) * attackClipLength);
        anim.speed = tail / Mathf.Max(.05f, Recovery);
        anim.Play(AttackPose, 0, from);
    }

    public override void CloseHitbox()
    {
        hitbox.enabled = false;
    }

    public override void FinishRecovery()
    {
        attacking = false;
        anim.speed = 1f;
        // Clear the cached pose so the next idle or run pose is always played.
        movementPose = "";
        nextAttack = Time.time + attackCooldown;
    }

    // Drops an in-flight attack without finishing it: used when Ryu leaves the fight mid-swing.
    void CancelAttack()
    {
        if (!attacking)
            return;

        attacking = false;
        CloseHitbox();
        anim.speed = 1f;
        movementPose = "";
        StateMachine.ChangeState(IdleState);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        CheckTrigger(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        CheckTrigger(other);
    }

    void CheckTrigger(Collider2D other)
    {
        if (!ready || CurrentHealth <= 0)
            return;

        if (other.tag == "Player" && !other.isTrigger)
        {
            HitPlayer(other);
            return;
        }

    }

    public bool IsHurtbox(Collider2D shape)
    {
        return shape == hurtbox;
    }

    void HitPlayer(Collider2D other)
    {
        if (struck || !hitbox.IsTouching(other))
            return;
        struck = true;
        int damage = Mathf.RoundToInt(ghostDamage);
        var parry = player != null ? player.GetComponent<OneLastTime.Player.PlayerParry>() : null;
        if (parry != null)
        {
            damage = parry.ResolveHit(damage, transform.position, out bool perfect);
            if (perfect)
            {
                parry.Counter(this);
                if (hallucinations != null) hallucinations.PerfectParry();
            }
        }
        if (damage > 0) OnGhostHit?.Invoke(damage);
    }

    public void TakeDamage(DamageInfo info)
    {
        if (info.amount > 0)
            TakeHit(info.attackID);
    }

    public void TakeHit(int swingId)
    {
        if (!ready || !hurtbox.enabled || CurrentHealth <= 0)
            return;
        if (swingId != 0 && swingId == lastHit)
            return;
        if (swingId == 0 && Time.time < nextHit)
            return;
        if (swingId != 0)
            lastHit = swingId;
        nextHit = Time.time + .2f;
        CountHit();
    }

    [ContextMenu("Take Hit")]
    void TestHit() { TakeHit(0); }

    public override void Damage(float amount)
    {
        if (amount > 0)
            TakeHit(0);
    }

    void CountHit()
    {
        AudioManager.Play(Sfx.SwordHit, 0.65f);
        OnFakeEnemyHit?.Invoke();
        if (CurrentHealth <= 10)
        {
            OnFakeEnemyDied?.Invoke();
            Die();
            return;
        }
        CurrentHealth -= 10;
        flinchUntil = Time.time + flinchTime;
        if (interruptWindUp && attacking)
            CancelAttack();
        StopWalking();
    }

    public override void Die()
    {
        if (!ready || CurrentHealth <= 0f)
            return;
        dissolveAlpha = sprite.color.a;
        CurrentHealth = 0f;
        attacking = false;
        anim.speed = 1f;
        StopWalking();
        CloseHitbox();
        hurtbox.enabled = false;
        dissolveAt = Time.time + dissolveTime;
        OnDissolved?.Invoke();
    }

    [ContextMenu("Wake")]
    public void Wake()
    {
        if (!ready || CurrentHealth <= 0)
            return;
        awake = true;
        StateMachine.ChangeState(IdleState);
    }

    [ContextMenu("Dissolve")]
    public void Dissolve()
    {
        if (!ready)
        {
            gameObject.SetActive(false);
            return;
        }
        Die();
    }

    [ContextMenu("Reset State")]
    void ContextResetState()
    {
        ResetState();
    }

    void OnDisable()
    {
        if (hitbox)
            hitbox.enabled = false;
        if (hurtbox)
            hurtbox.enabled = false;
    }
}
