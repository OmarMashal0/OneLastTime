using System.Collections;
using OneLastTime.Effects;
using OneLastTime.Player;
using OneLastTime.Systems;
using UnityEngine;
using UnityEngine.Events;

public class Reina : Enemy, ILevel4Damageable
{
    public Collider2D CounterHurtbox => hurtbox;
    public Collider2D DashBody => solid;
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
    [SerializeField] float reach = 2.15f;
    [SerializeField] float attackRange = 0.55f;
    [SerializeField] float stopDistance = 0.05f;
    [SerializeField] float damage = 10f;
    [SerializeField] float windUp = 0.6f;
    [SerializeField] float recovery = 0.8f;
    [SerializeField] Transform arenaLeft;
    [SerializeField] Transform arenaRight;
    public UnityEvent OnDefeated;
    public UnityEvent<float> OnHitPlayer;

    [Header("Phase II")]
    [SerializeField] AudioClip phaseTwoVoice;
    [SerializeField] AudioClip phaseOneMusic, phaseTwoMusic;
    [SerializeField] Material phaseTwoEmberMaterial;
    public bool IsPhaseTwo { get; private set; }
    public bool IsPhaseTransition => response == Response.PhaseChange;
    float DuelSpeed => IsPhaseTwo ? 1.36f : 1.07f;
    public override float WindUp => Mathf.Max(0.32f, (thrust ? windUp + 0.12f : windUp) / DuelSpeed);
    public override bool InCombatStance => anim.GetCurrentAnimatorStateInfo(0).IsName("unsheathed_idle_reina");
    public override float Recovery => (thrust ? recovery + 0.08f : recovery) / DuelSpeed;
    enum Response { Advance, Guard, Backstep, Open, Reeling, PhaseChange, DodgeReady, Dodge }
    Response response;
    float responseUntil, guardImpactUntil, nextAttack;
    bool drawSoundPlayed, swingSoundPlayed;
    float defeatAt, retreatDirection, dodgeTarget, nextDodge;
    ParticleSystem phaseTwoEmbers;
    Coroutine phaseTwoTransition;
    ReinaDialoguePanel phaseTwoDialogue;
    AudioSource phaseTwoAudio;
    PlayerMovement phaseTwoMovement;
    bool phaseTwoCanMove, phaseTwoCombatLocked;
    bool IsInvulnerable => response == Response.PhaseChange || response == Response.Dodge;
    static readonly Color EmberGold = new Color(1f, 0.49f, 0.19f);
    Vector2 previousPlayerPosition;
    [Header("Arena greeting")]
    [SerializeField] TempleSubtitles subtitles;
    [SerializeField] string greeting = "Ryūnosuke, we finally meet.";
    [SerializeField] float greetingDuration = 3f;
    [SerializeField] AudioClip greetingVoice;
    Coroutine intro;
    AudioSource introVoice;
    public bool IsIntroPlaying => intro != null;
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
        StopDuelMusic();
        StopPhaseTwoEffects();
        IsPhaseTwo = false;
        nextDodge = 0f;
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
        if (IsPhaseTransition)
            return;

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
        StateMachine?.CurrentEnemyState?.PhysicsUpdate();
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
        float runStride = walkSpeed * 1.25f * Time.fixedDeltaTime;
        float runUntil = Time.time + 3f;
        while (Mathf.Abs(stopX - RB.position.x) > 0.05f && Time.time < runUntil)
        {
            float step = Mathf.Clamp(stopX - RB.position.x, -runStride, runStride);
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

        response = Response.Backstep;
        float retreatEnd = Mathf.Clamp(RB.position.x + side * 0.9f, Left, Right);
        while (Mathf.Abs(retreatEnd - RB.position.x) > 0.05f)
        {
            float stride = walkSpeed * 0.35f * Time.fixedDeltaTime;
            if (!MoveInArena(Mathf.Clamp(retreatEnd - RB.position.x, -stride, stride)))
                break;
            yield return physicsStep;
        }
        StopWalking();
        response = Response.Advance;
        PlayChasePose();
        float duration = greetingDuration;
        introDialogue = FindObjectOfType<ReinaDialoguePanel>();
        if (introDialogue)
        {
            if (!introVoice && greetingVoice)
            {
                introVoice = gameObject.AddComponent<AudioSource>();
                introVoice.playOnAwake = false;
            }
            duration = introDialogue.Show(greeting + "\n<size=65%>Enter or Space to skip</size>",
                greetingDuration, greetingVoice, voiceSource: introVoice);
        }
        else if (subtitles)
            duration = subtitles.Show(this, greeting, greetingDuration, greetingVoice);
        yield return new WaitForSeconds(duration);

        intro = null;
        StartFight();
    }

    void StartFight()
    {
        EndIntro();
        StopWalking();
        FacePlayer();
        response = Response.Advance;
        hurtbox.enabled = true;
        nextAttack = Time.time + firstAttackDelay;
        StateMachine.ChangeState(ChaseState);
        if (AudioManager.Instance)
            AudioManager.Instance.PlayMusicImmediately(phaseOneMusic);
        OnFightStarted?.Invoke();
    }

    void Update()
    {
        if (intro != null)
        {
            if (playerHealth is PlayerHealth health && health.IsDead)
                EndIntro();
            else if (Time.timeScale > 0f && RyuDialoguePanel.AdvancePressed)
                StartFight();
        }
        if (phaseTwoTransition != null && playerHealth is PlayerHealth phaseHealth && phaseHealth.IsDead)
            StopPhaseTwoEffects();
    }

    void OnDisable()
    {
        EndIntro();
        StopPhaseTwoEffects();
    }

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
        if (introVoice)
            introVoice.Stop();
        if (subtitles)
            subtitles.Hide(this);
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
            if (IsPhaseTwo && Time.time >= nextDodge && TryPrepareDodge())
                return;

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
            float stride = walkSpeed * DuelSpeed * Time.fixedDeltaTime;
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
        if (response == Response.DodgeReady && Time.time >= responseUntil)
        {
            if (TryGetDodgeTarget(out dodgeTarget))
            {
                response = Response.Dodge;
                responseUntil = Time.time + 0.28f;
                CheckForLeftOrRightFacing(Vector2.right * (dodgeTarget - RB.position.x));
            }
            else
            {
                response = Response.Guard;
                responseUntil = Time.time + 0.24f;
                HoldGuard();
            }
        }
        if (response == Response.Dodge)
        {
            float remaining = dodgeTarget - RB.position.x;
            float stride = walkSpeed * 2.9f * Time.fixedDeltaTime;
            if (Time.time < responseUntil && Mathf.Abs(remaining) > 0.05f &&
                MoveInArena(Mathf.Clamp(remaining, -stride, stride)))
                return true;

            StopWalking();
            FacePlayer();
            response = Response.Open;
            responseUntil = Time.time + 0.32f;
            crowdedTime = 0f;
            PlayChasePose();
            return true;
        }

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

    bool TryPrepareDodge()
    {
        if (!TryGetDodgeTarget(out dodgeTarget))
            return false;

        nextDodge = Time.time + 2.6f;
        crowdedTime = 0f;
        response = Response.DodgeReady;
        responseUntil = Time.time + 0.18f;
        StopWalking();
        FacePlayer();
        PlayPose("block_reina", 0.12f, 0f);
        ActionFeedback.Burst(sprite.bounds.center, EmberGold, 5, 0.8f, true);
        return true;
    }

    bool TryGetDodgeTarget(out float target)
    {
        target = RB.position.x;
        float distance = player.position.x - RB.position.x;
        if (Mathf.Abs(distance) < 0.05f || Mathf.Abs(distance) > 3.8f)
            return false;

        float side = Mathf.Sign(distance);
        float clearance = solid.bounds.extents.x + (playerBody ? playerBody.bounds.extents.x : 0f) + 0.55f;
        target = player.position.x + side * clearance;
        return HasArenaFloor(target, side) && Mathf.Abs(target - RB.position.x) <= walkSpeed * 2.9f * 0.24f;
    }

    float BladeReach(int index) => reach + (index == 2 ? 0.25f : 0f);

    bool CanStartSwing(float gap)
    {
        float worldReach = BladeReach(nextAttackIndex) * Mathf.Abs(strike.transform.lossyScale.x);
        float forwardSpace = worldReach - solid.bounds.extents.x;
        float extraRange = nextAttackIndex == 2 ? 0.25f : 0f;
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
        if (!HasArenaFloor(nextX, Mathf.Sign(step)))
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

    bool HasArenaFloor(float x, float direction)
    {
        Vector2 foot = new Vector2(x + direction * solid.bounds.extents.x, solid.bounds.min.y + 0.2f);
        return x >= Left && x <= Right &&
            Physics2D.Raycast(foot, Vector2.down, 0.8f, LayerMask.GetMask("Ground", "ground"));
    }

    public override void BeginRecovery()
    {
        CloseHitbox();
        PlayChasePose();
    }

    public override void FinishRecovery()
    {
        nextAttack = Time.time + attackCooldown / DuelSpeed;
        guardImpactUntil = 0f;
        if (IsPhaseTwo && Time.time >= nextDodge && Random.value < 0.32f && TryPrepareDodge())
        {
            consecutiveGuards = 0;
            return;
        }
        float choice = Random.value;
        if (consecutiveGuards < (IsPhaseTwo ? 5 : 4) && choice < (IsPhaseTwo ? 0.99f : 0.94f))
            response = Response.Guard;
        else if (crowdedTime >= 0.35f || (consecutiveGuards < 2 && choice < 0.8f))
            response = Response.Backstep;
        else
            response = Response.Open;
        consecutiveGuards = response == Response.Guard ? consecutiveGuards + 1 : 0;
        if (response == Response.Backstep)
            BeginBackstep();
        else
            responseUntil = Time.time + (response == Response.Open ? 0.55f : 0.42f);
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
        if (response == Response.DodgeReady)
            return;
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

    float SwingSpeed => (thrust || quickSlash ? 1.6f : 1.45f) * DuelSpeed;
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
        float forward = IsFacingRight ? 1f : -1f;
        if (!playerBody || !playerBody.enabled ||
            (playerBody.bounds.center.x - solid.bounds.center.x) * forward < -0.05f ||
            !strike.Distance(playerBody).isOverlapped)
            return;

        hit = true;
        float strikeDamage = IsPhaseTwo ? damage * 1.2f : damage;
        if (playerHealth != null)
        {
            var health = playerHealth as OneLastTime.Player.PlayerHealth;
            int before = health ? health.CurrentHealth : 0;
            Vector2 source = RB.position;
            if (Mathf.Abs(source.x - player.position.x) < 0.15f)
                source.x = player.position.x - forward * 0.15f;
            playerHealth.TakeDamage(new DamageInfo { amount = strikeDamage, attacker = this, attackID = attackID, sourcePosition = source });
            if (!health || health.CurrentHealth < before)
                AudioManager.Play(Sfx.SwordHit);
        }
        else
        {
            OnHitPlayer?.Invoke(strikeDamage);
            Debug.Log("Reina hit Ryu for " + strikeDamage, this);
        }
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!ready || !hurtbox.enabled || CurrentHealth <= 0 || info.amount <= 0 || (info.attackID != 0 && info.attackID == lastHit))
            return;
        lastHit = info.attackID;
        if (IsInvulnerable)
        {
            if (response == Response.Dodge)
                OneLastTime.Effects.ActionFeedback.Popup(sprite.bounds.center, "DODGE", EmberGold);
            return;
        }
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
        if (!ready || !hurtbox.enabled || CurrentHealth <= 0 || amount <= 0 || IsInvulnerable)
            return;
        float phaseThreshold = MaxHealth * 0.5f;
        if (!IsPhaseTwo && CurrentHealth - amount <= phaseThreshold)
        {
            base.Damage(CurrentHealth - phaseThreshold);
            BeginPhaseTwo();
            return;
        }
        sprite.color = Color.Lerp(tint, Color.red, 0.5f);
        flashUntil = Time.time + 0.15f;
        base.Damage(amount);
    }

    void BeginPhaseTwo()
    {
        StateMachine.ChangeState(ChaseState);
        CloseHitbox();
        StopWalking();
        guardBlade.enabled = false;
        crowdedTime = consecutiveGuards = 0;
        response = Response.PhaseChange;
        phaseTwoTransition = StartCoroutine(PlayPhaseTwoTransition());
    }

    IEnumerator PlayPhaseTwoTransition()
    {
        phaseTwoMovement = player.GetComponent<PlayerMovement>();
        phaseTwoCanMove = phaseTwoMovement.canMove;
        phaseTwoCombatLocked = phaseTwoMovement.CombatActionLocked;
        phaseTwoMovement.canMove = false;
        phaseTwoMovement.CombatActionLocked = true;
        player.velocity = new Vector2(0f, player.velocity.y);

        FacePlayer();
        float away = IsFacingRight ? -1f : 1f;
        var ryuScale = player.transform.localScale;
        ryuScale.x = Mathf.Abs(ryuScale.x) * away;
        player.transform.localScale = ryuScale;
        var fixedStep = new WaitForFixedUpdate();
        float retreatUntil = Time.time + 0.16f;
        while (Time.time < retreatUntil)
        {
            float step = 3.5f * Time.fixedDeltaTime;
            float reinaX = RB.position.x + away * step;
            if (HasArenaFloor(reinaX, away))
            {
                if (movementPose != "unsheathed_walk_Reina")
                    PlayPose("unsheathed_walk_Reina");
                RB.MovePosition(new Vector2(reinaX, RB.position.y));
            }
            float ryuX = player.position.x - away * step;
            Vector2 foot = new Vector2(ryuX - away * playerBody.bounds.extents.x, playerBody.bounds.min.y + 0.2f);
            if (ryuX >= Left && ryuX <= Right &&
                Physics2D.Raycast(foot, Vector2.down, 0.4f, LayerMask.GetMask("Ground", "ground")))
                player.MovePosition(new Vector2(ryuX, player.position.y));
            yield return fixedStep;
        }

        StopWalking();
        FacePlayer();
        PlayPose("unsheathed_idle_reina");
        IsPhaseTwo = true;
        if (AudioManager.Instance)
            AudioManager.Instance.PlayMusicAtCurrentPosition(phaseTwoMusic);
        response = Response.Advance;
        nextAttack = Time.time + 0.18f;
        nextDodge = Time.time;
        Vector3 point = sprite.bounds.center;
        ActionFeedback.Burst(point, EmberGold, 14, 1.1f, true);
        ActionFeedback.Ring(point, EmberGold, 1.1f);
        StartPhaseTwoEmbers();
        RestorePhaseTwoMovement();

        phaseTwoDialogue = FindObjectOfType<ReinaDialoguePanel>();
        if (phaseTwoDialogue)
            phaseTwoDialogue.Show("I will not fall that easily.\n<size=65%>Enter or Space to skip</size>", float.PositiveInfinity, playCue: false);
        if (phaseTwoVoice)
        {
            if (!phaseTwoAudio)
            {
                phaseTwoAudio = gameObject.AddComponent<AudioSource>();
                phaseTwoAudio.playOnAwake = false;
            }
            AudioManager.PlayDialogue(phaseTwoVoice, phaseTwoAudio);
        }
        float lineEnds = Time.time + Mathf.Max(1.8f, phaseTwoVoice ? phaseTwoVoice.length : 0f);
        yield return null;
        while (Time.time < lineEnds && !(Time.timeScale > 0f && RyuDialoguePanel.AdvancePressed))
            yield return null;
        EndPhaseTwoTransition();
    }

    void EndPhaseTwoTransition()
    {
        phaseTwoTransition = null;
        if (phaseTwoDialogue)
            phaseTwoDialogue.Hide();
        phaseTwoDialogue = null;
        if (phaseTwoAudio)
            phaseTwoAudio.Stop();
        RestorePhaseTwoMovement();
    }

    void RestorePhaseTwoMovement()
    {
        if (phaseTwoMovement)
        {
            if (!(playerHealth is PlayerHealth health) || !health.IsDead)
                phaseTwoMovement.canMove = phaseTwoCanMove;
            phaseTwoMovement.CombatActionLocked = phaseTwoCombatLocked;
        }
        phaseTwoMovement = null;
    }

    void StartPhaseTwoEmbers()
    {
        if (!phaseTwoEmberMaterial)
            return;
        if (!phaseTwoEmbers)
        {
            var host = new GameObject("Phase II Embers");
            host.SetActive(false);
            host.transform.SetParent(transform);
            host.transform.position = sprite.bounds.center;
            phaseTwoEmbers = host.AddComponent<ParticleSystem>();
            var main = phaseTwoEmbers.main;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.065f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.2f, 0.15f), EmberGold);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.maxParticles = 32;
            var shape = phaseTwoEmbers.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(sprite.bounds.size.x * 0.6f, sprite.bounds.size.y * 0.8f, 0.01f);
            var velocity = phaseTwoEmbers.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = 1.65f;
            var emission = phaseTwoEmbers.emission;
            emission.rateOverTime = 24f;
            var fade = phaseTwoEmbers.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.9f, 0.3f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = phaseTwoEmberMaterial;
            renderer.sortingLayerID = sprite.sortingLayerID;
            renderer.sortingOrder = sprite.sortingOrder + 1;
            host.SetActive(true);
        }
        phaseTwoEmbers.Play();
    }

    void StopPhaseTwoEffects()
    {
        if (phaseTwoEmbers)
            phaseTwoEmbers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (phaseTwoTransition != null)
        {
            StopCoroutine(phaseTwoTransition);
            EndPhaseTwoTransition();
        }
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

    void StopDuelMusic()
    {
        var audio = AudioManager.Instance;
        if (audio && audio.CurrentMusic &&
            (audio.CurrentMusic == phaseOneMusic || audio.CurrentMusic == phaseTwoMusic))
            audio.StopMusic();
    }

    public override void Die()
    {
        if (!ready || !hurtbox.enabled)
            return;
        CurrentHealth = 0;
        StopDuelMusic();
        StopPhaseTwoEffects();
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
                        reina.parryCueUntil = Time.time + 0.23f;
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
                    if (elapsed >= contact && elapsed < contact + 0.08f)
                        reina.CheckHit();
                    else if (elapsed >= contact + 0.08f)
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
