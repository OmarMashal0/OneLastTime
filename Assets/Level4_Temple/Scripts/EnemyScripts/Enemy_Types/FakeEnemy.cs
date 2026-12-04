using UnityEngine;
using UnityEngine.Events;

// The hallucinated enemy. It walks at Ryu and swipes at him like a normal enemy,
// but the hits are ghost hits that never take his last health. Three distinct hits dissolve it.
public class FakeEnemy : Enemy, IDamageable
{
    [Header("Scene references")]
    [SerializeField] BoxCollider2D hitbox;
    [SerializeField] BoxCollider2D hurtbox;
    [SerializeField] LayerMask ground;

    [Header("Ghost damage")]
    [SerializeField] float ghostDamage = 2f;

    [Header("Ghost look")]
    [SerializeField, Range(0f, 1f), Tooltip("How solid the vision looks. 1 is the original sprite; lower lets the room show through it.")]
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
    [SerializeField] float stuckLimit = 2f;
    [SerializeField] float walkSpeed = 2.5f;
    [SerializeField] float roamRange = 8f;
    [SerializeField] bool spriteFacesRight = true;

    [Header("Attack animation (normalised clip time)")]
    [SerializeField, Range(0f, 1f), Tooltip("Sword attacks: frame held during the wind-up, where the strike starts and where the swing ends.")]
    float swordWindUpPose = .40f;
    [SerializeField, Range(0f, 1f)] float swordStrikePose = .62f;
    [SerializeField, Range(0f, 1f)] float swordEndPose = .97f;
    [SerializeField, Range(0f, 1f), Tooltip("Control reversal: frame held during the wind-up, where the gesture starts and where it settles.")]
    float reversalWindUpPose = .25f;
    [SerializeField, Range(0f, 1f)] float reversalStrikePose = .50f;
    [SerializeField, Range(0f, 1f)] float reversalEndPose = .90f;

    [Header("Attack choice")]
    [SerializeField, Tooltip("Lets the ghost pick the control reversal gesture as one of its attacks.")]
    bool allowControlReversal = true;
    [SerializeField, Range(0f, 1f), Tooltip("Chance that the next attack is the control reversal instead of a sword swing.")]
    float controlReversalChance = .35f;

    [Header("Control reversal hallucination")]
    [SerializeField, Tooltip("Found in the scene when left empty.")] HallucinationSystem hallucinations;
    [SerializeField] bool invertControls = true;
    [SerializeField, Range(0f, 1f), Tooltip("How far into the gesture the warning sign appears, as a fraction of its lead-in. 0 shows it the instant the gesture starts.")]
    float reversalWarningPose = .35f;
    [SerializeField, Tooltip("Shows the same sign again just before Ryu's controls come back.")]
    bool warnBeforeControlsReturn = true;
    [SerializeField, Tooltip("Seconds Ryu's left and right stay swapped after the gesture.")]
    float invertedControlTime = 3f;
    [SerializeField, Tooltip("Seconds after the gesture before the hallucination starts to fade in.")]
    float hallucinationDelay = .6f;
    [SerializeField] float hallucinationFadeIn = 1.5f;
    [SerializeField] float hallucinationHold = 3f;
    [SerializeField] float hallucinationFadeOut = 2f;
    [SerializeField, Range(0f, 1f)] float hallucinationIntensity = .75f;

    [Header("Events")]
    public UnityEvent<int> OnGhostHit;
    public UnityEvent OnDissolved;
    public UnityEvent OnControlReversalAttack;

    [Header("Appearance and hits")]
    [SerializeField] int hitsToKill = 3;
    [SerializeField] float appearanceTime = .3f, dissolveTime = .4f, flinchTime = .15f;
    [SerializeField] bool interruptWindUp;
    public UnityEvent OnFakeEnemyHit = new UnityEvent();
    public UnityEvent OnFakeEnemyDied = new UnityEvent();
    Color baseTint;
    float appearedAt, nextHit, flinchUntil, dissolveAlpha;
    public bool ReversalPending => attacking && attackKind == AttackKind.ControlReversal;

    const string IdlePose = "FakeEnemy_idle";
    const string RunPose = "FakeEnemy_run";
    const string AttackPose = "FakeEnemy_attack";
    const string ReversalPose = "FakeEnemy_ControlReversal";

    enum AttackKind { Sword, ControlReversal }

    Animator anim;
    SpriteRenderer sprite;
    Rigidbody2D player;
    PlayerMovement playerMovement;
    Collider2D[] playerShapes;
    Vector2 spawn;
    Vector3 spawnScale;
    string movementPose;
    bool ready, awake, struck, attacking;
    bool controlsInvertedByGhost, ownsSurge;
    AttackKind attackKind;
    float attackClipLength = 1f;
    float reversalWindUp;   // length of the gesture's animated lead-in, so the swing starts on the strike frame
    float invertedUntil;
    float reversalWarningAt, swapAt;
    bool reversalWarningAsked, swapPending, returnWarned;
    float wakeAt, dissolveAt, nextAttack, stuckSince;
    int lastHit;

    string CurrentAttackPose => attackKind == AttackKind.ControlReversal ? ReversalPose : AttackPose;
    float CurrentWindUpPose => attackKind == AttackKind.ControlReversal ? reversalWindUpPose : swordWindUpPose;

    // A reversal plays its gesture at natural speed and holds Ryu's attention for that lead-in.
    public override float WindUp => reversalWindUp > 0f ? reversalWindUp : Mathf.Max(.4f, windUp);
    public override float Recovery => recovery;

    void Start()
    {
        RB = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sprite = GetComponent<SpriteRenderer>();
        PlayerMovement movement = FindObjectOfType<PlayerMovement>();
        if (!RB || !anim || !sprite || !hitbox || !hurtbox || !movement || !movement.TryGetComponent(out player))
        {
            Debug.LogWarning("FakeEnemy needs a Rigidbody2D, an Animator, two trigger boxes and Ryu's body.", this);
            enabled = false;
            return;
        }
        playerMovement = movement;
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

        StepReversal();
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

        RestoreControls();
        if (hallucinations)
            hallucinations.EndReversalWarning();
        gameObject.SetActive(true);
        MaxHealth = Mathf.Max(1, hitsToKill);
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
        stuckSince = Time.time;
        lastHit = 0;
        dissolveAt = 0f;
        reversalWindUp = 0f;
        reversalWarningAt = swapAt = 0f;
        reversalWarningAsked = swapPending = returnWarned = false;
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
        if (gap <= attackRange && Time.time >= nextAttack)
        {
            TryStartAttack();
            return;
        }

        float step = 0f;
        if (gap > stopDistance)
            step = Mathf.Min(gap - stopDistance, walkSpeed * Time.fixedDeltaTime) * Mathf.Sign(player.position.x - RB.position.x);
        float moved = MoveInRoam(step);
        if (moved != 0f || gap <= attackRange)
            stuckSince = Time.time;
        else if (Time.time - stuckSince >= stuckLimit)
            TryStartAttack();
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
        if (!awake)
            PlayPose(IdlePose);
        else
        {
            PlayPose(AttackPose);
            anim.speed = 0f;
        }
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
        reversalWindUp = 0f;
        reversalWarningAsked = false;
        attackKind = ChooseAttack();
        attacking = true;
        movementPose = CurrentAttackPose;
        anim.speed = 1f;
        // The reversal gesture starts from its first frame; a sword swing still waits on its raised pose.
        anim.Play(CurrentAttackPose, 0, attackKind == AttackKind.ControlReversal ? 0f : CurrentWindUpPose);
        anim.Update(0f);
        attackClipLength = Mathf.Max(.001f, anim.GetCurrentAnimatorStateInfo(0).length);

        if (attackKind == AttackKind.ControlReversal)
        {
            // The ghost gestures first. The sign joins it partway through, and the controls only
            // swap once the gesture is over and the sign has been read.
            reversalWindUp = Mathf.Max(.4f, reversalStrikePose * attackClipLength);
            reversalWarningAt = Time.time + reversalWarningPose * reversalWindUp;
            return SwingWindow();
        }

        // Hold the raised frame until the gameplay wind-up timer releases the swing.
        anim.speed = 0f;
        return SwingWindow();
    }

    public override void ReleaseAttack()
    {
        if (attackKind == AttackKind.ControlReversal)
        {
            // The reversal is a gesture, not a strike: no sword hitbox and no ghost damage.
            PlayAttackSegment(reversalStrikePose, reversalEndPose);
            OnControlReversalAttack?.Invoke();
            // The swap waits for the animation to finish and the warning sign to drop.
            swapAt = Time.time + SwingWindow();
            swapPending = true;
            return;
        }

        PlayAttackSegment(swordStrikePose, swordEndPose);
        hitbox.enabled = true;
    }

    // Runs the next slice of the attack clip over the gameplay swing window.
    void PlayAttackSegment(float from, float to)
    {
        float length = Mathf.Max(.001f, (to - from) * attackClipLength);
        anim.speed = length / SwingWindow();
        anim.Play(CurrentAttackPose, 0, from);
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
        float from = attackKind == AttackKind.ControlReversal ? reversalEndPose : swordEndPose;
        float tail = Mathf.Max(.001f, (1f - from) * attackClipLength);
        anim.speed = tail / Mathf.Max(.05f, Recovery);
        anim.Play(CurrentAttackPose, 0, from);
    }

    public override void CloseHitbox()
    {
        hitbox.enabled = false;
    }

    public override void FinishRecovery()
    {
        attacking = false;
        reversalWindUp = 0f;
        anim.speed = 1f;
        // Clear the cached pose so the next idle or run pose is always played.
        movementPose = "";
        nextAttack = Time.time + attackCooldown;
    }

    // The gesture swaps Ryu's controls and starts the hallucination surge after its delay.
    void BeginReversalEffect()
    {
        ownsSurge = hallucinations && hallucinations.isActiveAndEnabled;
        if (ownsSurge)
            hallucinations.Surge(hallucinationIntensity, hallucinationDelay, hallucinationFadeIn, hallucinationHold, hallucinationFadeOut);

        if (invertControls && playerMovement)
        {
            if (!controlsInvertedByGhost)
                ControlReversalZone.GhostReversal(playerMovement, true);
            controlsInvertedByGhost = true;
            returnWarned = false;
            invertedUntil = Time.time + Mathf.Max(.1f, invertedControlTime);
            // Long enough that the closing warning still fits before the controls come back.
            if (hallucinations)
                invertedUntil = Mathf.Max(invertedUntil, Time.time + hallucinations.WarningDuration);
        }
    }

    // Runs every frame: raises the sign during the gesture, swaps the controls once the gesture
    // and the sign are both done, then warns again before handing the controls back.
    void StepReversal()
    {
        if (attacking && attackKind == AttackKind.ControlReversal && !reversalWarningAsked && Time.time >= reversalWarningAt)
        {
            reversalWarningAsked = true;
            RequestWarning();
        }

        if (swapPending && Time.time >= swapAt && !WarningShowing)
        {
            swapPending = false;
            BeginReversalEffect();
        }

        if (!controlsInvertedByGhost)
            return;

        if (warnBeforeControlsReturn && !returnWarned && Time.time >= invertedUntil - WarningDuration && Time.time < invertedUntil)
        {
            returnWarned = true;
            RequestWarning();
        }

        if (Time.time >= invertedUntil)
            RestoreControls();
    }

    float WarningDuration => hallucinations ? hallucinations.WarningDuration : 0f;
    bool WarningShowing => hallucinations && hallucinations.ReversalWarningShowing;

    void RequestWarning()
    {
        if (hallucinations && hallucinations.isActiveAndEnabled)
            hallucinations.BeginReversalWarning();
    }

    void RestoreControls()
    {
        if (!controlsInvertedByGhost)
            return;
        controlsInvertedByGhost = false;
        if (playerMovement)
            ControlReversalZone.GhostReversal(playerMovement, false);
    }

    // Drops the hallucination and the control swap without waiting for their timers.
    void EndReversalEffect()
    {
        if (hallucinations)
            hallucinations.EndReversalWarning();
        reversalWindUp = 0f;
        reversalWarningAsked = swapPending = returnWarned = false;
        if (ownsSurge && hallucinations && hallucinations.isActiveAndEnabled)
            hallucinations.EndSurge(hallucinationFadeOut);
        ownsSurge = false;
        RestoreControls();
    }

    AttackKind ChooseAttack()
    {
        if (!allowControlReversal || ControlReversalZone.Busy || playerMovement.controlsInverted || controlReversalChance <= 0f)
            return AttackKind.Sword;
        return Random.value < controlReversalChance ? AttackKind.ControlReversal : AttackKind.Sword;
    }

    // Drops an in-flight attack without finishing it: used when Ryu leaves the fight mid-swing.
    void CancelAttack()
    {
        if (!attacking)
            return;

        attacking = false;
        CloseHitbox();
        EndReversalEffect();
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
        OnGhostHit?.Invoke(Mathf.RoundToInt(ghostDamage));
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!ready || !hurtbox.enabled || CurrentHealth <= 0 || info.amount <= 0 || (info.attackID != 0 && info.attackID == lastHit))
            return;
        if (info.attackID != 0)
            lastHit = info.attackID;
        if (info.attackID == 0)
            TakeHit();
        else
            CountHit();
    }

    [ContextMenu("Take Hit")]
    public void TakeHit()
    {
        if (!ready || !hurtbox.enabled || Time.time < nextHit)
            return;
        nextHit = Time.time + .2f;
        CountHit();
    }

    public override void Damage(float amount)
    {
        if (amount > 0)
            TakeHit();
    }

    void CountHit()
    {
        OnFakeEnemyHit?.Invoke();
        if (CurrentHealth <= 1)
        {
            OnFakeEnemyDied?.Invoke();
            Die();
            return;
        }
        CurrentHealth--;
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
        EndReversalEffect();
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
        EndReversalEffect();
    }
}
