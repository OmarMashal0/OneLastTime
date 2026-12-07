using System.Collections;
using OneLastTime.Player;
using OneLastTime.Systems;
using UnityEngine;
using UnityEngine.Events;

public class Reina : Enemy, ILevel4Damageable
{
    public Collider2D CounterHurtbox => hurtbox;
    public bool IsHurtbox(Collider2D shape) =>
        hurtbox.enabled && (shape == hurtbox || (shape == guardBlade && IsGuarding));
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
    [SerializeField] float reach = 2.5f;
    [SerializeField] float attackRange = 0.7f;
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
    Coroutine intro;
    ReinaDialoguePanel introDialogue;
    PlayerMovement introMovement;
    PlayerParry introParry;
    Level3Bamboo.CameraFollow2D introCamera;
    Transform introFraming, previousOverviewCenter;
    float? previousOverviewZoom;
    float previousOverviewBlend;
    bool restoreMovement, restoreCombatLock;
    bool drawing;
    string movementPose;
    Animator anim;
    SpriteRenderer sprite;
    BoxCollider2D solid, strike, hurtbox, guardBlade;
    Rigidbody2D player;
    Collider2D[] playerShapes;
    Collider2D playerBody;
    ILevel4Damageable playerHealth;
    Vector2 spawn;
    Vector3 initialScale;
    Color tint;
    int attackIndex, nextAttackIndex;
    int consecutiveGuards;
    bool thrust => attackIndex == 2;
    bool quickSlash => attackIndex == 3;
    bool hit, ready;
    float crowdedTime;
    float flashUntil;
    float parryCueUntil;
    bool IsGuarding => response == Response.Guard && Time.time < responseUntil;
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
        playerBody = player.GetComponent<Collider2D>();
        playerHealth = player.GetComponent<ILevel4Damageable>();
        spawn = RB.position;
        initialScale = transform.localScale;
        tint = sprite.color;
        PlayPose("cautionIdle_reina");
        anim.Update(0f);
        // Keep the collider bottom at the boots when the sprite changes pose.
        solid.offset = new Vector2(0f, sprite.sprite.bounds.min.y + solid.size.y * 0.5f);
        hurtbox = MakeTrigger("Hurtbox", solid.size, solid.offset);
        float guardReach = 0.8f / Mathf.Abs(transform.lossyScale.x);
        guardBlade = MakeTrigger("Guard blade", new Vector2(guardReach, solid.size.y * 0.55f),
            solid.offset + Vector2.left * ((solid.size.x + guardReach) * 0.5f));
        strike = MakeTrigger("Sword hitbox", new Vector2(reach, 2f), Vector2.left * reach * 0.5f);
        StateMachine = new EnemyStateMachine();
        IdleState = new EnemyIdleState(this, StateMachine);
        ChaseState = new EnemyChaseState(this, StateMachine);
        AttackState = new DuelAttackState(this, StateMachine);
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
        EndIntro();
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
        guardBlade.enabled = false;
        drawing = false;
        if (subtitles)
            subtitles.Hide(this);
        nextAttack = 0;
        previousPlayerPosition = player.position;
        foreach (Collider2D shape in playerShapes)
            if (!shape.isTrigger)
                Physics2D.IgnoreCollision(solid, shape);
        CloseHitbox();
        attackIndex = nextAttackIndex = 0;
        consecutiveGuards = 0;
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
        guardBlade.enabled = IsGuarding;
        if (Time.time < parryCueUntil)
            sprite.color = new Color(0.65f, 1f, 1f, tint.a);
        else if (Time.time >= flashUntil)
            sprite.color = tint;
        StateMachine.CurrentEnemyState.PhysicsUpdate();
    }

    public override void CheckEntry()
    {
        if (intro != null)
            return;
        Vector2 position = player.position;
        bool entered = arenaEntry.OverlapPoint(position);
        if (!entered && previousPlayerPosition != position)
            entered = CrossedEntry(position);
        previousPlayerPosition = position;
        if (!entered || player.tag != "Player")
            return;
        intro = StartCoroutine(PlayIntro());
    }

    IEnumerator PlayIntro()
    {
        introMovement = player.GetComponent<PlayerMovement>();
        introParry = player.GetComponent<PlayerParry>();
        restoreMovement = introMovement.canMove;
        restoreCombatLock = introMovement.CombatActionLocked;
        introMovement.canMove = false;
        introMovement.CombatActionLocked = true;
        player.velocity = Vector2.zero;
        if (introParry)
            introParry.Cancel();

        Vector3 scale = player.transform.localScale;
        scale.x = Mathf.Abs(scale.x) * Mathf.Sign(RB.position.x - player.position.x);
        player.transform.localScale = scale;
        FacePlayer();
        FrameIntro();

        drawing = true;
        PlayPose("unsheath_reina", 0f, 1.5f);
        PlayUnsheatheCue();
        yield return new WaitForSeconds(0.32f);

        const float swordGap = 2.7f;
        float side = Mathf.Sign(RB.position.x - player.position.x);
        float stopX = Mathf.Clamp(player.position.x + side * swordGap, Left, Right);
        var physicsStep = new WaitForFixedUpdate();
        float runUntil = Time.time + 3f;
        while (Mathf.Abs(stopX - RB.position.x) > 0.05f && Time.time < runUntil)
        {
            float step = Mathf.Clamp(stopX - RB.position.x, -walkSpeed * Time.fixedDeltaTime,
                walkSpeed * Time.fixedDeltaTime);
            if (!MoveInArena(step))
                break;
            yield return physicsStep;
        }
        StopWalking();
        FacePlayer();
        PlayPose("duel_slash_one_reina", 0.24f, 1.15f);
        yield return new WaitForSeconds(0.08f);

        if (introParry)
            introParry.SetCinematicParry(true);
        Vector3 impact = Vector3.Lerp(sprite.bounds.center, player.position, 0.48f);
        Color spark = new Color(1f, 0.9f, 0.65f);
        OneLastTime.Effects.ActionFeedback.Burst(impact, spark, 8);
        OneLastTime.Effects.ActionFeedback.Ring(impact, spark, 0.8f);
        OneLastTime.Effects.ActionFeedback.HitStop(0.07f);
        if (introCamera)
            introCamera.Shake(0.15f, 0.15f);
        PlayPose("hurt_reina");
        yield return new WaitForSeconds(0.36f);
        if (introParry)
            introParry.SetCinematicParry(false);

        PlayChasePose();
        float duration = greetingDuration;
        introDialogue = FindObjectOfType<ReinaDialoguePanel>();
        if (introDialogue)
            duration = introDialogue.Show(greeting, greetingDuration, greetingVoice);
        else if (subtitles)
            duration = subtitles.Show(this, greeting, greetingDuration, greetingVoice);
        yield return new WaitForSeconds(duration);

        intro = null;
        EndIntro();
        hurtbox.enabled = true;
        nextAttack = Time.time + firstAttackDelay;
        StateMachine.ChangeState(ChaseState);
        OnFightStarted?.Invoke();
    }

    void Update()
    {
        if (intro != null && playerHealth is PlayerHealth health && health.IsDead)
            EndIntro();
    }

    void OnDisable() => EndIntro();

    void EndIntro()
    {
        if (intro != null)
        {
            StopCoroutine(intro);
            intro = null;
        }
        if (introDialogue)
            introDialogue.Hide();
        introDialogue = null;
        if (introParry)
            introParry.SetCinematicParry(false);
        introParry = null;
        if (introMovement)
        {
            StopWalking();
            var health = playerHealth as PlayerHealth;
            if (!health || !health.IsDead)
                introMovement.canMove = restoreMovement;
            introMovement.CombatActionLocked = restoreCombatLock;
            anim.enabled = true;
            sprite.color = tint;
        }
        introMovement = null;
        if (introCamera)
        {
            introCamera.OverviewCenter = previousOverviewCenter;
            introCamera.OverviewZoom = previousOverviewZoom;
            introCamera.OverviewBlend = previousOverviewBlend;
        }
        if (introFraming)
            Destroy(introFraming.gameObject);
        introFraming = null;
        introCamera = null;
        drawing = false;
    }

    void FrameIntro()
    {
        Camera camera = Camera.main;
        if (!camera || !camera.TryGetComponent(out introCamera))
            return;

        previousOverviewCenter = introCamera.OverviewCenter;
        previousOverviewZoom = introCamera.OverviewZoom;
        previousOverviewBlend = introCamera.OverviewBlend;
        introFraming = new GameObject("Reina Intro Framing").transform;
        introFraming.SetParent(transform, true);
        introCamera.OverviewCenter = introFraming;
        introCamera.OverviewBlend = 1f;
        introCamera.OverviewZoom = camera.orthographicSize;
        UpdateIntroFraming();
    }

    void LateUpdate()
    {
        if (introCamera)
            UpdateIntroFraming();
    }

    void UpdateIntroFraming()
    {
        Bounds framing = solid.bounds;
        if (playerBody)
            framing.Encapsulate(playerBody.bounds);
        introFraming.position = framing.center + Vector3.up * 0.2f;
        float zoom = Mathf.Max(4.2f, framing.extents.y + 0.8f,
            (framing.extents.x + 0.8f) / Camera.main.aspect);
        introCamera.OverviewZoom = Mathf.MoveTowards(introCamera.OverviewZoom.Value, zoom, 7f * Time.deltaTime);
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
        if (CanStartSwing(gap) && Time.time >= nextAttack)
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

    float BladeReach(int index) => reach + (index == 2 ? 0.35f : 0f);

    bool CanStartSwing(float gap)
    {
        float worldReach = BladeReach(nextAttackIndex) * Mathf.Abs(strike.transform.lossyScale.x);
        float forwardSpace = worldReach - solid.bounds.extents.x;
        float extraRange = nextAttackIndex == 2 ? 0.35f : 0f;
        if (gap > Mathf.Min(attackRange + extraRange, Mathf.Max(0f, forwardSpace - 0.15f)))
            return false;

        float bladeY = strike.transform.TransformPoint(strike.offset).y;
        float bladeHalfHeight = strike.size.y * Mathf.Abs(strike.transform.lossyScale.y) * 0.5f;
        return !playerBody || (playerBody.bounds.min.y < bladeY + bladeHalfHeight &&
            playerBody.bounds.max.y > bladeY - bladeHalfHeight);
    }

    float GapToPlayer()
    {
        Bounds body = solid.bounds;
        if (!playerBody)
            return Mathf.Max(0f, Mathf.Abs(player.position.x - body.center.x) - body.extents.x);
        Bounds target = playerBody.bounds;
        return Mathf.Max(0f, Mathf.Max(target.min.x - body.max.x, body.min.x - target.max.x));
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
        if (consecutiveGuards < 2 && choice < 0.6f)
            response = Response.Guard;
        else if (crowdedTime >= 0.35f || (consecutiveGuards < 2 && choice < 0.8f))
            response = Response.Backstep;
        else
            response = Response.Open;
        consecutiveGuards = response == Response.Guard ? consecutiveGuards + 1 : 0;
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
        guardBlade.enabled = true;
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
        nextAttackIndex = (nextAttackIndex + 1) % 4;
        float bladeReach = BladeReach(attackIndex);
        strike.size = new Vector2(bladeReach, strike.size.y);
        strike.offset = Vector2.left * (bladeReach * 0.5f);
        string pose = attackIndex switch
        {
            0 => "duel_slash_one_reina",
            1 => "duel_slash_two_reina",
            2 => "pierece_reina",
            _ => "duel_quick_slash_reina"
        };
        PlayPose(pose, WindupFrame, 0f);
        attackID = DamageInfo.NewAttackID();
        hit = swingSoundPlayed = false;
        return (1f - WindupFrame) * AttackClipLength / SwingSpeed;
    }

    float SwingSpeed => thrust || quickSlash ? 1.6f : 1.45f;
    float WindupFrame => quickSlash ? 0.35f : thrust ? 0.23f : 0.24f;
    float AttackClipLength => thrust ? 1.0666667f : 0.85f;
    float ContactDelay => (ContactFrame - WindupFrame) * AttackClipLength / SwingSpeed;
    float ContactFrame => quickSlash ? 0.53f : thrust ? 0.32f : attackIndex == 0 ? 0.35f : 0.41f;

    public override void ReleaseAttack()
    {
        anim.speed = SwingSpeed;
        strike.enabled = true;
    }

    public override void CloseHitbox()
    {
        strike.enabled = false;
        parryCueUntil = 0f;
    }

    public override void CheckHit()
    {
        if (hit || !strike.enabled)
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
        if (IsGuarding && front >= -0.05f)
        {
            PlayPose("block_reina", 0.49f, 1.5f);
            guardImpactUntil = Time.time + 0.09f;
            var point = guardBlade.ClosestPoint(info.sourcePosition);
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
        guardBlade.enabled = false;
        RB.simulated = false;
        sprite.color = tint;
        PlayPose("defeated_reina");
        anim.Update(0);
        defeatAt = Time.time + anim.GetCurrentAnimatorStateInfo(0).length;
    }

    // The animator displays the attack. The duel owns when it can hit and when it must end.
    sealed class DuelAttackState : EnemyAttackState
    {
        enum Phase { Windup, Swing, Recovery }

        readonly Reina reina;
        readonly EnemyStateMachine machine;
        Phase phase;
        float elapsed, swingDuration;
        bool showedParryCue;

        public DuelAttackState(Reina reina, EnemyStateMachine machine) : base(reina, machine)
        {
            this.reina = reina;
            this.machine = machine;
        }

        public override void EnterState()
        {
            phase = Phase.Windup;
            elapsed = 0f;
            showedParryCue = false;
            swingDuration = reina.PrepareAttack();
        }

        public override void PhysicsUpdate()
        {
            elapsed += Time.fixedDeltaTime;
            switch (phase)
            {
                case Phase.Windup:
                    // Give Ryu a beat to press parry before the sword reaches contact.
                    if (!showedParryCue && elapsed >= reina.WindUp + reina.ContactDelay - 0.12f)
                    {
                        reina.parryCueUntil = Time.time + 0.16f;
                        showedParryCue = true;
                    }
                    if (elapsed < reina.WindUp)
                        return;
                    reina.ReleaseAttack();
                    phase = Phase.Swing;
                    elapsed = 0f;
                    break;

                case Phase.Swing:
                    float contact = reina.ContactDelay;
                    if (elapsed >= contact && elapsed < contact + 0.12f)
                        reina.CheckHit();
                    else if (elapsed >= contact + 0.12f)
                        reina.CloseHitbox();
                    if (machine.CurrentEnemyState != this || reina.CurrentHealth <= 0f || elapsed < swingDuration)
                        return;
                    reina.BeginRecovery();
                    phase = Phase.Recovery;
                    elapsed = 0f;
                    break;

                case Phase.Recovery:
                    if (elapsed < reina.Recovery)
                        return;
                    reina.FinishRecovery();
                    machine.ChangeState(reina.ChaseState);
                    break;
            }
        }
    }
}
