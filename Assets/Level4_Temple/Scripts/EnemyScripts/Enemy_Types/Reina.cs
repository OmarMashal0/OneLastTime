using OneLastTime.Systems;
using UnityEngine;
using UnityEngine.Events;

public class Reina : Enemy, ILevel4Damageable
{
    public Collider2D CounterHurtbox => hurtbox;
    public bool IsHurtbox(Collider2D shape) => shape == hurtbox && hurtbox.enabled;
    public float CounterReach => strike != null ? Vector2.Distance(transform.position, strike.transform.TransformPoint(strike.offset)) + Vector2.Scale(strike.size, strike.transform.lossyScale).magnitude * 0.5f + 1f : 2.3f;
    [Header("Duel")]
    [SerializeField] float health = 120f;
    [SerializeField] float walkSpeed = 10f;
    [SerializeField] BoxCollider2D arenaEntry;
    [SerializeField] AudioClip unsheatheCue;
    [SerializeField] float firstAttackDelay = 0.3f;
    [SerializeField] float attackCooldown = 0.35f;
    public UnityEvent OnFightStarted;
    public UnityEvent OnFightReset;
    [SerializeField] float reach = 3f;
    [SerializeField] float attackRange = 0.25f;
    [SerializeField] float stopDistance = 0.05f;
    [SerializeField] float damage = 10f;
    [SerializeField] float windUp = 0.6f;
    [SerializeField] float recovery = 0.8f;
    [SerializeField] Transform arenaLeft;
    [SerializeField] Transform arenaRight;
    public UnityEvent OnDefeated;
    public UnityEvent<float> OnHitPlayer;

    public override float WindUp => thrust ? windUp + 0.12f : windUp;
    public override bool InCombatStance => anim.GetCurrentAnimatorStateInfo(0).IsName("unsheathed_idle_reina");
    public override float Recovery => thrust ? recovery + 0.08f : recovery;
    enum Response { Advance, Guard, Backstep, Open, Reeling }
    Response response;
    float responseUntil, guardImpactUntil, nextAttack;
    bool drawSoundPlayed, swingSoundPlayed;
    float defeatAt, retreatDirection;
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
    int attackIndex, nextAttackIndex;
    bool thrust => attackIndex == 2;
    bool hit, ready;
    float crowdedTime;
    float flashUntil;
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
        defeatAt = 0f;
        response = Response.Advance;
        responseUntil = guardImpactUntil = 0f;
        drawSoundPlayed = false;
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
        previousPlayerPosition = player.position;
        foreach (Collider2D shape in playerShapes)
            if (!shape.isTrigger)
                Physics2D.IgnoreCollision(solid, shape);
        CloseHitbox();
        attackIndex = nextAttackIndex = 0;
        crowdedTime = 0f;
        flashUntil = 0;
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
        {
            if (defeatAt > 0f && Time.time >= defeatAt)
            {
                defeatAt = 0f;
                OnDefeated?.Invoke();
            }
            return;
        }
        if (hurtbox.enabled && response != Response.Reeling && response != Response.Backstep)
            crowdedTime = BodiesOverlap() ? crowdedTime + Time.fixedDeltaTime : 0f;
        if (Time.time >= flashUntil)
            sprite.color = tint;
        StateMachine.CurrentEnemyState.PhysicsUpdate();
    }

    public override void CheckEntry()
    {
        if (drawing)
        {
            if (InCombatStance)
            {
                PlayUnsheatheCue();
                hurtbox.enabled = true;
                nextAttack = Time.time + firstAttackDelay;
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
        var dialogue = FindObjectOfType<ReinaDialoguePanel>();
        if (dialogue)
            duration = dialogue.Show(greeting, greetingDuration, greetingVoice);
        else if (subtitles)
            duration = subtitles.Show(this, greeting, greetingDuration, greetingVoice);
        drawAt = Time.time + duration;
    }

    public void PlayUnsheatheCue()
    {
        if (!drawing || drawSoundPlayed)
            return;
        drawSoundPlayed = true;
        AudioManager.Play(unsheatheCue);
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
        if (StepResponse())
            return;
        FacePlayer();
        float gap = GapToPlayer();
        if (crowdedTime >= 0.35f)
        {
            BeginBackstep();
            if (StepResponse())
                return;
            FacePlayer();
        }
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
        MoveInArena(step);
    }

    bool BodiesOverlap()
    {
        foreach (Collider2D shape in playerShapes)
            if (shape && shape.enabled && !shape.isTrigger && solid.bounds.Intersects(shape.bounds))
                return true;
        return false;
    }

    bool StepResponse()
    {
        if (response == Response.Reeling && Time.time >= responseUntil)
            BeginBackstep();

        if (response == Response.Backstep)
        {
            if (Time.time < responseUntil && MoveInArena(retreatDirection * walkSpeed * 0.48f * Time.fixedDeltaTime))
                return true;

            crowdedTime = 0f;
            response = Response.Advance;
            return false;
        }

        if (response == Response.Advance)
            return false;
        if (Time.time >= responseUntil)
        {
            response = Response.Advance;
            return false;
        }

        StopWalking();
        if (response == Response.Guard)
        {
            FacePlayer();
            if (movementPose != "block_reina" || (guardImpactUntil > 0f && Time.time >= guardImpactUntil))
            {
                guardImpactUntil = 0f;
                HoldGuard();
            }
        }
        return true;
    }

    void BeginBackstep()
    {
        FacePlayer();
        retreatDirection = IsFacingRight ? -1f : 1f;
        response = Response.Backstep;
        responseUntil = Time.time + 0.26f;
        crowdedTime = 0f;
    }

    float GapToPlayer()
    {
        float otherHalf = 0f;
        foreach (Collider2D shape in playerShapes)
            if (!shape.isTrigger)
                otherHalf = Mathf.Max(otherHalf, shape.bounds.extents.x);
        return Mathf.Max(0f, Mathf.Abs(player.position.x - RB.position.x) - solid.bounds.extents.x - otherHalf);
    }

    bool MoveInArena(float step)
    {
        float nextX = RB.position.x + step;
        Vector2 foot = new Vector2(nextX + Mathf.Sign(step) * solid.bounds.extents.x, solid.bounds.min.y + 0.2f);
        if (nextX < Left || nextX > Right || !Physics2D.Raycast(foot, Vector2.down, 0.8f, LayerMask.GetMask("Ground", "ground")))
            step = 0;
        float speed = step / Time.fixedDeltaTime;
        RB.velocity = new Vector2(speed, RB.velocity.y);
        string pose = step == 0 ? "unsheathed_idle_reina" :
            response == Response.Backstep ? "unsheathed_walk_Reina" : "unsheathed_run_reina";
        if (movementPose != pose)
            PlayPose(pose);
        if (step != 0)
            anim.speed = Mathf.Max(0.8f, Mathf.Abs(speed) / 9.86f);
        return step != 0f;
    }

    public override void BeginRecovery()
    {
        CloseHitbox();
        PlayChasePose();
    }

    public override void FinishRecovery()
    {
        nextAttack = Time.time + attackCooldown;
        guardImpactUntil = 0f;
        float choice = Random.value;
        response = crowdedTime >= 0.35f ? Response.Backstep :
            choice < 0.4f ? Response.Guard : choice < 0.7f ? Response.Backstep : Response.Open;
        if (response == Response.Backstep)
            BeginBackstep();
        else
            responseUntil = Time.time + (response == Response.Open ? 0.55f : 0.36f);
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
        if (response == Response.Guard && Time.time < responseUntil)
            HoldGuard();
        else
            PlayPose("unsheathed_idle_reina");
    }

    void HoldGuard()
    {
        // The raised blade precedes the impact spark in the block clip.
        PlayPose("block_reina", 0.30f, 0f);
    }

    public void PlayPose(string state) => PlayPose(state, 0f, 1f);

    void PlayPose(string state, float normalizedTime, float speed)
    {
        anim.Play(state, 0, normalizedTime);
        anim.speed = speed;
        anim.Update(0f);
        movementPose = state;
    }

    public override float PrepareAttack()
    {
        StopWalking();
        CheckForLeftOrRightFacing(Vector2.right * (player.position.x - RB.position.x));
        attackIndex = nextAttackIndex;
        nextAttackIndex = (nextAttackIndex + 1) % 3;
        string pose = thrust ? "pierece_reina" : attackIndex == 0 ? "duel_slash_one_reina" : "duel_slash_two_reina";
        float windupFrame = thrust ? 0.23f : 0.24f;
        PlayPose(pose, windupFrame, 0f);
        float swing = anim.GetCurrentAnimatorStateInfo(0).length * (1f - windupFrame);
        attackID = DamageInfo.NewAttackID();
        hit = swingSoundPlayed = false;
        return Mathf.Max(0.2f, swing / SwingSpeed);
    }

    float SwingSpeed => thrust ? 1.6f : 1.45f;
    float ContactFrame => thrust ? 0.32f : attackIndex == 0 ? 0.35f : 0.41f;

    public override void ReleaseAttack()
    {
        anim.speed = SwingSpeed;
        strike.enabled = true;
    }

    public override void CloseHitbox()
    {
        strike.enabled = false;
    }

    public override void CheckHit()
    {
        if (hit || !strike.enabled || anim.GetCurrentAnimatorStateInfo(0).normalizedTime < ContactFrame)
            return;
        if (!swingSoundPlayed)
        {
            swingSoundPlayed = true;
            AudioManager.Play(Sfx.SwordSwing);
        }
        foreach (Collider2D shape in playerShapes)
        {
            if (shape.isTrigger || !shape.enabled || !strike.Distance(shape).isOverlapped)
                continue;
            hit = true;
            if (playerHealth != null)
            {
                var health = playerHealth as OneLastTime.Player.PlayerHealth;
                int before = health ? health.CurrentHealth : 0;
                Vector2 source = RB.position;
                if (solid.bounds.Intersects(shape.bounds))
                    source.x = player.position.x + (IsFacingRight ? -0.35f : 0.35f);
                playerHealth.TakeDamage(new DamageInfo { amount = damage, attacker = this, attackID = attackID, sourcePosition = source });
                if (!health || health.CurrentHealth < before)
                    AudioManager.Play(Sfx.SwordHit);
            }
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
        float front = (info.sourcePosition.x - RB.position.x) * (IsFacingRight ? 1f : -1f);
        if (response == Response.Guard && Time.time < responseUntil && front > 0f)
        {
            PlayPose("block_reina", 0.49f, 1.5f);
            guardImpactUntil = Time.time + 0.09f;
            var point = hurtbox.ClosestPoint(info.sourcePosition);
            OneLastTime.Effects.ActionFeedback.Popup(point + Vector2.up * 0.8f, "BLOCK", new Color(0.8f, 0.9f, 1f));
            AudioManager.Play(Sfx.SwordHit, 0.65f);
            return;
        }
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
        CloseHitbox();
        crowdedTime = 0f;
        guardImpactUntil = 0f;
        response = Response.Reeling;
        responseUntil = Time.time + (perfect ? 0.65f : 0.15f);
        nextAttack = responseUntil;
        PlayPose("hurt_reina");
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
        PlayPose("defeated_reina");
        anim.Update(0);
        defeatAt = Time.time + anim.GetCurrentAnimatorStateInfo(0).length;
    }
}
