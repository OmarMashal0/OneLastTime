using UnityEngine;
using UnityEngine.Events;

// The hallucinated enemy. It walks at Ryu and swipes at him like a normal enemy,
// but the hits are ghost hits that never take his last health. One swing dissolves it.
public class FakeEnemy : Enemy, IDamageable
{
    [Header("Scene references")]
    [SerializeField] BoxCollider2D hitbox;
    [SerializeField] BoxCollider2D hurtbox;
    [SerializeField] LayerMask ground;

    [Header("Ghost damage")]
    [SerializeField] float ghostDamage = 2f;
    [SerializeField] int minHealthLeft = 1;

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
    [SerializeField] float stuckLimit = 2f;
    [SerializeField] float walkSpeed = 2.5f;
    [SerializeField] float roamRange = 8f;
    [SerializeField] bool spriteFacesRight = true;

    [Header("Events")]
    public UnityEvent<int> OnGhostHit;
    public UnityEvent OnDissolved;

    const string IdlePose = "FakeEnemy_idle";
    const string RunPose = "FakeEnemy_run";
    const string AttackPose = "FakeEnemy_attack";

    // Seconds into the attack clip where the arm is raised, strikes and finishes.
    const float WindUpPose = .40f;
    const float StrikePose = .62f;
    const float EndPose = .97f;

    Animator anim;
    Rigidbody2D player;
    Collider2D[] playerShapes;
    Vector2 spawn;
    Vector3 spawnScale;
    string movementPose;
    bool ready, awake, struck;
    float wakeAt, dissolveAt, nextAttack, stuckSince;
    int lastHit;

    public override float WindUp => Mathf.Max(.4f, windUp);
    public override float Recovery => recovery;

    void Start()
    {
        RB = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        PlayerMovement movement = FindObjectOfType<PlayerMovement>();
        if (!RB || !anim || !hitbox || !hurtbox || !movement || !movement.TryGetComponent(out player))
        {
            Debug.LogWarning("FakeEnemy needs a Rigidbody2D, an Animator, two trigger boxes and Ryu's body.", this);
            enabled = false;
            return;
        }
        playerShapes = player.GetComponentsInChildren<Collider2D>();
        spawn = RB.position;
        spawnScale = transform.localScale;
        StateMachine = new EnemyStateMachine();
        IdleState = new EnemyIdleState(this, StateMachine);
        ChaseState = new EnemyChaseState(this, StateMachine);
        AttackState = new EnemyAttackState(this, StateMachine);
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

        // Vanishes a moment after the hit that dissolved it.
        if (CurrentHealth <= 0)
        {
            if (Time.time >= dissolveAt)
                gameObject.SetActive(false);
            return;
        }

        if (!awake)
        {
            if (Time.time >= wakeAt)
                Wake();
            return;
        }

        if (!player.gameObject.activeInHierarchy)
        {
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
        MaxHealth = 1;
        CurrentHealth = MaxHealth;
        RB.simulated = true;
        RB.position = spawn;
        RB.velocity = Vector2.zero;
        RB.angularVelocity = 0f;
        transform.localScale = spawnScale;
        IsFacingRight = spawnScale.x < 0f;
        hitbox.enabled = false;
        hurtbox.enabled = true;
        struck = false;
        movementPose = "";
        nextAttack = 0f;
        stuckSince = Time.time;
        lastHit = 0;
        dissolveAt = 0f;
        awake = wakeDelay <= 0f;
        wakeAt = awake ? 0f : Time.time + wakeDelay;
        anim.speed = 1f;
        StateMachine.Initialize(IdleState);
        anim.Update(0f);
    }

    public override void CheckEntry()
    {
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
        if (gap <= attackRange && Time.time >= nextAttack)
        {
            StateMachine.ChangeState(AttackState);
            return;
        }

        float step = 0f;
        if (gap > stopDistance)
            step = Mathf.Min(gap - stopDistance, walkSpeed * Time.fixedDeltaTime) * Mathf.Sign(player.position.x - RB.position.x);
        float moved = MoveInRoam(step);
        if (moved != 0f || gap <= attackRange)
            stuckSince = Time.time;
        else if (Time.time - stuckSince >= stuckLimit)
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

    float MoveInRoam(float step)
    {
        float nextX = RB.position.x + step;
        Vector2 foot = new Vector2(nextX + Mathf.Sign(step) * hurtbox.bounds.extents.x, hurtbox.bounds.min.y + .2f);
        if (nextX < spawn.x - roamRange || nextX > spawn.x + roamRange || !Physics2D.Raycast(foot, Vector2.down, .8f, ground))
            step = 0f;

        RB.velocity = new Vector2(step / Time.fixedDeltaTime, 0f);
        if (step == 0f)
            PlayIdlePose();
        else
            PlayChasePose();
        return step;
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
        movementPose = AttackPose;
        anim.speed = 1f;
        anim.Play(AttackPose, 0, WindUpPose);
        anim.Update(0f);
        anim.speed = 0f;
        struck = false;
        return Mathf.Max(.1f, active) * 2f;
    }

    public override void ReleaseAttack()
    {
        // Run the rest of the clip at the speed that fills the active window.
        float remaining = anim.GetCurrentAnimatorStateInfo(0).length * (EndPose - StrikePose);
        anim.speed = remaining / (Mathf.Max(.1f, active) * 2f);
        anim.Play(AttackPose, 0, StrikePose);
        hitbox.enabled = true;
    }

    public override void CloseHitbox()
    {
        hitbox.enabled = false;
    }

    public override void FinishRecovery()
    {
        nextAttack = Time.time + attackCooldown;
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

        // Ryu's swing box only exists while he attacks, so touching it is a hit on the ghost.
        if (other.GetComponentInParent<PlayerAttackPlaceholder>() != null)
            Dissolve();
    }

    void HitPlayer(Collider2D other)
    {
        if (struck || !hitbox.IsTouching(other))
            return;
        struck = true;
        Debug.Log("Ghost hit on player for " + ghostDamage + " (never below " + minHealthLeft + " health)", this);
        OnGhostHit?.Invoke(Mathf.RoundToInt(ghostDamage));
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!ready || !hurtbox.enabled || CurrentHealth <= 0 || info.amount <= 0 || (info.attackID != 0 && info.attackID == lastHit))
            return;
        lastHit = info.attackID;
        Damage(info.amount);
    }

    public override void Die()
    {
        CurrentHealth = 0f;
        StopWalking();
        CloseHitbox();
        hurtbox.enabled = false;
        dissolveAt = Time.time + .3f;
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

    [ContextMenu("Dissolve (one hit)")]
    public void Dissolve()
    {
        if (!ready || CurrentHealth <= 0)
            return;
        Damage(MaxHealth);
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
    }
}
