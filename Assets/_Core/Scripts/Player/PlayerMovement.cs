using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using OneLastTime.Interaction;
using OneLastTime.UI;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 7.5f;
    public float acceleration = 60f;
    public float deceleration = 80f;
    public float jumpVelocity = 14.5f;

    [Header("Dash")]
    [SerializeField] private Texture2D dashSheet;
    [SerializeField] private float dashSpeed = 18f;
    [SerializeField] private float dashDuration = 0.24f;
    [SerializeField] private float dashCooldown = 0.35f;
    public bool IsDashing { get; private set; }
    public bool IsSpecialDashing { get; set; }
    public bool DashRecharging => Time.time < nextDashTime;
    public float DashRecharge => Mathf.Clamp01(1f - (nextDashTime - Time.time) / Mathf.Max(0.01f, dashDuration + dashCooldown));
    private float dashElapsed, nextDashTime, dashGravity, dashDirection;
    private float nextDashEcho;
    private float dashGroundGrace;
    private Sprite[] dashFrames;
    private SpriteRenderer dashRenderer;
    private SpriteRenderer dashPose;
    private bool rendererBeforeDash;
    private Sprite spriteBeforeDash;
    private bool animatorBeforeDash;
    private readonly RaycastHit2D[] dashHits = new RaycastHit2D[8];
    private readonly List<Collider2D> dashPassThrough = new List<Collider2D>();

    [Header("Sneak")]
    public float sneakSpeed = 3.2f;
    public KeyCode sneakKey = KeyCode.LeftShift;

    [Header("Jump Physics")]
    public float fallMultiplier = 2.2f;
    public float lowJumpMultiplier = 2.5f;

    [Header("Slopes")]
    public float maxSlopeAngle = 60f;

    [Header("Ground Check")]
    public Transform groundCheck;
    public float groundCheckDistance = 0.1f;
    public LayerMask whatIsGround;

    [Header("Jump Timers")]
    public float coyoteTime = 0.15f;
    public float jumpBufferTime = 0.2f;

    [Header("Wall Mechanics")]
    public float wallSlideSpeed = 2.5f;
    public Vector2 wallJumpForce = new Vector2(9.5f, 14.5f);
    public float wallJumpDuration = 0.2f;
    public float wallCheckDistance = 0.2f;

    public bool canMove = true;
    public bool CombatActionLocked { get; set; }
    public bool controlsInverted = false;
    public bool SneakOnStairs;
    private bool onStairs;

    private OneLastTime.Player.PlayerHealing healing;
    public bool IsHealing => healing != null && healing.IsHealing;
    private OneLastTime.Player.PlayerParry parry;
    public bool IsParrying => parry != null && parry.IsBusy;
    private Rigidbody2D rb;
    private Collider2D col;
    private Animator anim;
    private OneLastTime.Player.PlayerAttack playerAttack;
    private bool grounded;
    private float moveInput;
    private float coyoteCounter;
    private bool airJumpAvailable = true;
    [Header("Double-jump flip")]
    [SerializeField] private Sprite[] frontFlipFrames;
    [SerializeField] private float frontFlipDuration = 0.48f;
    private bool frontFlipActive;
    private float frontFlipElapsed;
    private float jumpBufferCounter;

    private bool isTouchingWall;
    private int wallDirection;
    private bool isWallSliding;
    private float wallJumpTimer;
    private RaycastHit2D wallContact;

    private const float ClimbDuration = 0.64f;
    private float climbElapsed;
    private float gravityBeforeClimb;
    private Vector2 climbStart;
    private Vector2 climbEnd;
    private readonly Collider2D[] climbOverlapBuffer = new Collider2D[8];

    public bool IsTouchingWall => isTouchingWall;
    public bool IsWallSliding => isWallSliding;
    public bool IsGrounded => grounded;
    public bool IsClimbing { get; private set; }

    private bool isSneaking;
    public bool IsSneaking => isSneaking;
    public bool IsMakingFootstepNoise => grounded && Mathf.Abs(rb != null ? rb.velocity.x : 0f) > 0.5f && !isSneaking;

    private Vector2 slopeNormal = Vector2.up;
    private float slopeAngle;
    private bool isOnSlope;

    void Start()
    {
        healing = GetComponent<OneLastTime.Player.PlayerHealing>();
        parry = GetComponent<OneLastTime.Player.PlayerParry>();
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        anim = GetComponent<Animator>();

        if (rb != null)
        {
            rb.freezeRotation = true;
            if (rb.gravityScale > 4f)
            {
                rb.gravityScale = 3f;
            }
        }

        dashRenderer = GetComponent<SpriteRenderer>();
        if (dashSheet != null)
        {
            dashFrames = new Sprite[8];
            for (int i = 0; i < dashFrames.Length; i++)
                dashFrames[i] = Sprite.Create(dashSheet, new Rect(i * 96, 0, 96, 96),
                    new Vector2(0.5f, 0.33f), 16f, 0, SpriteMeshType.FullRect);
        }
        playerAttack = GetComponent<OneLastTime.Player.PlayerAttack>();
        if (playerAttack == null)
        {
            playerAttack = gameObject.AddComponent<OneLastTime.Player.PlayerAttack>();
        }
    }

    void Update()
    {
        if (OneLastTime.UI.GameMenu.IsPaused) return;
        if (IsDashing && (!canMove || OneLastTime.GameInput.Blocked)) EndDash();
        bool dashPressed = OneLastTime.GameInput.Down(OneLastTime.GameInput.Action.Dash);
        if (dashPressed && !IsDashing && !IsClimbing) CheckGroundedRays();
        if (canMove && !CombatActionLocked && !IsHealing && !IsParrying && !IsClimbing && !IsDashing && Time.timeScale > 0f &&
            Time.time >= nextDashTime && dashFrames != null && grounded && !(SneakOnStairs && onStairs) &&
            (playerAttack == null || !playerAttack.IsAttacking) &&
            dashPressed)
            BeginDash();
        // check sneak input
        isSneaking = canMove && (OneLastTime.GameInput.Held(OneLastTime.GameInput.Action.Sneak) || (SneakOnStairs && onStairs));

        // horizontal input
        bool attacking = playerAttack != null && playerAttack.IsAttacking;
        moveInput = canMove && !CombatActionLocked && !IsParrying && !IsHealing && !attacking ? OneLastTime.GameInput.Horizontal : 0f;
        if (controlsInverted) moveInput = -moveInput;

        // jump buffer lets players press jump slightly before hitting the ground
        bool spacePressed = OneLastTime.GameInput.Down(OneLastTime.GameInput.Action.Jump);
        bool jumpPressed = !(spacePressed && ConfrontationOverlay.SpaceAdvancesDialogue)
            && spacePressed;
        if (canMove && !CombatActionLocked && !IsHealing && !IsParrying && !IsClimbing && !attacking && jumpPressed)
        {
            jumpBufferCounter = jumpBufferTime;
        }
        else
        {
            jumpBufferCounter -= Time.deltaTime;
        }

        // coyote time lets players jump briefly after stepping off an edge
        if (grounded)
        {
            coyoteCounter = coyoteTime;
        }
        else
        {
            coyoteCounter -= Time.deltaTime;
        }

        // wall jump timer countdown
        if (wallJumpTimer > 0f)
        {
            wallJumpTimer -= Time.deltaTime;
        }

        if (anim != null && rb != null)
        {
            float animSpeed = (isOnSlope && grounded) ? rb.velocity.magnitude : Mathf.Abs(rb.velocity.x);
            anim.SetFloat("moveSpeed", animSpeed);
            anim.SetFloat("jumpHeight", rb.velocity.y);
            anim.SetBool("grounded", grounded);
            anim.SetBool("isWalking", isSneaking && animSpeed > 0.1f);
            bool showWallPose = canMove && !IsClimbing && wallJumpTimer <= 0f;
            anim.SetBool("isClimbing", IsClimbing);
            anim.SetBool("isWallSliding", showWallPose && isWallSliding);
            anim.SetBool("isWallContact", showWallPose && isTouchingWall && !isWallSliding && !grounded);
        }
    }

    void FixedUpdate()
    {
        if (rb == null) return;
        if (!IsDashing) RestoreDashCollisions(false);

        if (IsParrying || IsHealing || CombatActionLocked) { rb.velocity = new Vector2(0f, rb.velocity.y); jumpBufferCounter = 0f; return; }
        if (playerAttack != null && playerAttack.IsAttacking)
        {
            rb.velocity = new Vector2(0f, rb.velocity.y);
            jumpBufferCounter = 0f;
            CheckGrounded();
            ApplyJumpGravity();
            return;
        }
        if (IsDashing)
        {
            if (!canMove || OneLastTime.GameInput.Blocked) { EndDash(); return; }
            // Complete the last physics step before ending; clear Yami if the endpoint falls inside him.
            if (dashElapsed >= dashDuration && (!OverlapsDashEnemy() || dashElapsed >= dashDuration + .5f))
            { EndDash(); return; }
            foreach (var enemy in dashPassThrough)
                if (enemy != null && !Physics2D.GetIgnoreCollision(col, enemy)) Physics2D.IgnoreCollision(col, enemy, true);
            CheckGroundedRays();
            dashGroundGrace = grounded ? .08f : dashGroundGrace - Time.fixedDeltaTime;
            if (dashGroundGrace <= 0) { EndDash(); return; }
            float distance = dashSpeed * Time.fixedDeltaTime;
            var filter = new ContactFilter2D();
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
            filter.useTriggers = false;
            int count = rb.Cast(Vector2.right * dashDirection, filter, dashHits, distance + 0.04f);
            for (int i = 0; i < count; i++)
                if (dashHits[i].collider && dashHits[i].collider.attachedRigidbody != rb && !IsDashEnemy(dashHits[i].collider) &&
                    !Physics2D.GetIgnoreCollision(col, dashHits[i].collider) &&
                    !(dashHits[i].distance < .001f && dashHits[i].collider.bounds.max.y <= col.bounds.min.y + .1f) &&
                    Vector2.Dot(dashHits[i].normal, Vector2.right * dashDirection) < -0.5f)
                { EndDash(); return; }
            rb.velocity = new Vector2(dashDirection * dashSpeed, 0);
            dashElapsed += Time.fixedDeltaTime;
            if (dashElapsed >= nextDashEcho)
            {
                nextDashEcho = dashElapsed + 0.05f;
                OneLastTime.Effects.ActionFeedback.Afterimage(dashPose);
            }
            return;
        }
        if (IsClimbing)
        {
            if (canMove) AdvanceClimb();
            else EndClimb();
            return;
        }

        CheckGrounded();
        CheckWall();

        if (canMove)
        {
            if (jumpBufferCounter <= 0f && TryStartClimb()) return;

            float currentMaxSpeed = (isSneaking ? sneakSpeed : moveSpeed) * OneLastTime.PlayerProgression.SpeedMultiplier;
            float targetSpeed = moveInput * currentMaxSpeed;
            float rate = (moveInput != 0f) ? acceleration : deceleration;

            // normal jump or wall jump
            if (jumpBufferCounter > 0f)
            {
                if (coyoteCounter > 0f)
                {
                    rb.velocity = new Vector2(rb.velocity.x, jumpVelocity);
                    OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.Jump);
                    jumpBufferCounter = 0f;
                    coyoteCounter = 0f;
                    grounded = false;
                    isOnSlope = false;
                }
                else if (isTouchingWall && !grounded)
                {
                    // wall jump pushes up and away from the wall
                    wallJumpTimer = wallJumpDuration;
                    rb.velocity = new Vector2(-wallDirection * wallJumpForce.x, wallJumpForce.y);
                    OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.WallJump);
                    jumpBufferCounter = 0f;
                    grounded = false;
                    isWallSliding = false;

                    // face jump direction
                    Vector3 s = transform.localScale;
                    s.x = -Mathf.Abs(s.x) * wallDirection;
                    transform.localScale = s;

                    if (anim != null)
                    {
                        anim.SetTrigger("wallJump");
                    }
                }
                else if (!grounded && airJumpAvailable && OneLastTime.PlayerProgression.HasDoubleJump)
                {
                    airJumpAvailable = false;
                    frontFlipActive = frontFlipFrames != null && frontFlipFrames.Length > 0;
                    frontFlipElapsed = 0f;
                    rb.velocity = new Vector2(rb.velocity.x, jumpVelocity);
                    jumpBufferCounter = 0f;
                    coyoteCounter = 0f;
                    isWallSliding = false;
                    OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.Jump);
                    OneLastTime.Effects.ActionFeedback.Burst(transform.position + Vector3.down * 0.4f,
                        new Color(0.8f, 0.87f, 0.95f), 6);
                }
            }
            else if (grounded && isOnSlope)
            {
                if (moveInput != 0f)
                {
                    Vector2 slopeDir = new Vector2(slopeNormal.y, -slopeNormal.x).normalized;
                    float currentSpeed = Vector2.Dot(rb.velocity, slopeDir);
                    float newSpeed = Mathf.MoveTowards(currentSpeed, moveInput * currentMaxSpeed, rate * Time.fixedDeltaTime);
                    rb.velocity = slopeDir * newSpeed;
                }
                else
                {
                    // stop sliding on stairs when idle
                    rb.velocity = Vector2.zero;
                }
            }
            else
            {
                // carry wall jump impulse before restoring horizontal steering
                if (wallJumpTimer <= 0f)
                {
                    float newX = Mathf.MoveTowards(rb.velocity.x, targetSpeed, rate * Time.fixedDeltaTime);
                    rb.velocity = new Vector2(newX, rb.velocity.y);
                }

                if (isWallSliding)
                {
                    // gently slide down the wall
                    if (rb.velocity.y < -wallSlideSpeed)
                    {
                        rb.velocity = new Vector2(rb.velocity.x, -wallSlideSpeed);
                    }
                }
                else
                {
                    ApplyJumpGravity();
                }
            }

            // flip sprite based on movement or wall contact
            if (isTouchingWall && !grounded && wallJumpTimer <= 0f)
            {
                // when on a right wall face left, when on a left wall face right
                Vector3 s = transform.localScale;
                s.x = -Mathf.Abs(s.x) * wallDirection;
                transform.localScale = s;
            }
            else if (moveInput != 0f && wallJumpTimer <= 0f)
            {
                Vector3 s = transform.localScale;
                s.x = Mathf.Abs(s.x) * Mathf.Sign(moveInput);
                transform.localScale = s;
            }
        }
    }

    private bool TryStartClimb()
    {
        if (grounded || !isTouchingWall || wallJumpTimer > 0f || col == null
            || (playerAttack != null && playerAttack.IsAttacking)) return false;
        if (!CanClimbSurface(wallContact.collider)) return false;

        Bounds body = col.bounds;
        float landingX = wallContact.point.x + wallDirection * (body.extents.x + 0.12f);
        float reach = body.extents.y + 0.75f;
        Vector2 probe = new Vector2(landingX, body.center.y + reach);
        RaycastHit2D surface = RaycastValidWall(probe, Vector2.down, reach);
        if (!CanClimbSurface(surface.collider) || surface.normal.y < 0.9f) return false;

        const float clearance = 0.06f;
        float landingCenterY = surface.point.y + body.extents.y + clearance;
        float rise = landingCenterY - body.center.y;
        float horizontalTravel = Mathf.Abs(landingX - body.center.x);
        if (rise < 0.06f || horizontalTravel > body.size.x + wallCheckDistance + 0.25f) return false;

        Vector2 aboveHead = new Vector2(body.center.x, body.max.y + rise * 0.5f);
        if (!ClimbAreaIsClear(aboveHead, new Vector2(body.size.x * 0.9f, rise))) return false;

        Vector2 aboveLedge = new Vector2((body.center.x + landingX) * 0.5f, landingCenterY);
        if (!ClimbAreaIsClear(aboveLedge, new Vector2(horizontalTravel + body.size.x * 0.94f, body.size.y * 0.96f)))
            return false;

        climbStart = rb.position;
        climbEnd = climbStart + new Vector2(landingX - body.center.x, rise);
        climbElapsed = 0f;
        gravityBeforeClimb = rb.gravityScale;
        rb.gravityScale = 0f;
        rb.velocity = Vector2.zero;
        IsClimbing = true;
        OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.Climb);
        isWallSliding = false;
        jumpBufferCounter = 0f;
        coyoteCounter = 0f;

        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * wallDirection;
        transform.localScale = scale;
        return true;
    }

    private static bool CanClimbSurface(Collider2D surface)
    {
        return surface != null
            && surface.GetComponentInParent<NoClimbSurface>() == null
            && surface.GetComponentInParent<BreakableBarricade>() == null
            && surface.GetComponentInParent<JailBarLeverPuzzle>() == null;
    }

    private bool ClimbAreaIsClear(Vector2 center, Vector2 size)
    {
        int collisionMask = Physics2D.GetLayerCollisionMask(gameObject.layer);
        int hits = Physics2D.OverlapBoxNonAlloc(center, size, 0f, climbOverlapBuffer, collisionMask);
        for (int i = 0; i < hits; i++)
        {
            Collider2D obstacle = climbOverlapBuffer[i];
            if (obstacle != null && !obstacle.isTrigger && obstacle.attachedRigidbody != rb) return false;
        }
        return hits < climbOverlapBuffer.Length;
    }

    private void AdvanceClimb()
    {
        climbElapsed += Time.fixedDeltaTime;
        float progress = Mathf.Clamp01(climbElapsed / ClimbDuration);
        float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.64f, progress));
        float over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.64f, 1f, progress));
        rb.position = new Vector2(Mathf.Lerp(climbStart.x, climbEnd.x, over), Mathf.Lerp(climbStart.y, climbEnd.y, up));
        rb.velocity = Vector2.zero;
        if (progress < 1f) return;

        EndClimb();
        grounded = true;
        isOnSlope = false;
        isTouchingWall = false;
    }

    private void EndClimb()
    {
        if (!IsClimbing) return;
        IsClimbing = false;
        if (rb != null) rb.gravityScale = gravityBeforeClimb;
        if (anim != null) anim.SetBool("isClimbing", false);
    }

    private void OnDisable()
    {
        if (playerAttack != null) playerAttack.CancelAttack();
        if (healing != null) healing.Cancel();
        if (parry != null) parry.Cancel();
        frontFlipActive = false;
        EndDash();
        RestoreDashCollisions(true);
        EndClimb();
    }

    private void LateUpdate()
    {
        if (frontFlipActive && Time.timeScale > 0f)
        {
            if (!canMove || CombatActionLocked || IsClimbing || IsDashing || IsParrying || IsHealing ||
                (grounded && rb.velocity.y <= 0f) || (playerAttack != null && playerAttack.IsAttacking))
                frontFlipActive = false;
            else
            {
                frontFlipElapsed += Time.deltaTime;
                if (frontFlipElapsed >= frontFlipDuration) frontFlipActive = false;
                else if (dashRenderer != null)
                    dashRenderer.sprite = frontFlipFrames[Mathf.Min(frontFlipFrames.Length - 1,
                        (int)(frontFlipElapsed / frontFlipDuration * frontFlipFrames.Length))];
            }
        }
        if (IsDashing && dashPose != null)
        {
            float progress = Mathf.Clamp01(dashElapsed / dashDuration);
            float pose = Mathf.SmoothStep(0f, 1f, Mathf.Min(progress / 0.15f, (1f - progress) / 0.2f));
            float height = Mathf.Lerp(1f, 0.84f, pose);
            dashPose.sprite = dashFrames[Mathf.Min(7, (int)(progress * 8))];
            dashPose.color = dashRenderer.color;
            dashPose.transform.localScale = new Vector3(Mathf.Lerp(1f, 1.05f, pose), height, 1f);
            float feet = spriteBeforeDash != null ? spriteBeforeDash.bounds.min.y : -1f;
            dashPose.transform.localPosition = new Vector3(0.06f * pose, feet * (1f - height), 0f);
            dashPose.transform.localRotation = Quaternion.Euler(0f, 0f, -10f * pose);
        }
    }

    private void BeginDash()
    {
        if (!grounded) return;
        IsDashing = true;
        OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.Dash);
        foreach (var boss in FindObjectsOfType<Level5Hideout.Enemies.Yami>())
            {
                foreach (var shape in boss.GetComponentsInChildren<Collider2D>()) IgnoreDuringDash(shape);
                if (boss.shield != null) IgnoreDuringDash(boss.shield.barrier);
            }
        dashElapsed = 0f;
        dashGroundGrace = .08f;
        nextDashEcho = 0f;
        OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordSwing, 0.55f);   // airy whoosh
        OneLastTime.Effects.ActionFeedback.Burst(transform.position + Vector3.up * 0.2f, new Color(0.85f, 0.8f, 0.7f, 0.8f), 6, 1f);
        nextDashTime = Time.time + dashDuration + dashCooldown;
        dashDirection = Mathf.Sign(transform.localScale.x);
        dashGravity = rb.gravityScale;
        rb.gravityScale = 0f;
        jumpBufferCounter = 0f;
        spriteBeforeDash = dashRenderer.sprite;
        rendererBeforeDash = dashRenderer.enabled;
        if (dashPose == null)
        {
            dashPose = new GameObject("DashPose").AddComponent<SpriteRenderer>();
            dashPose.transform.SetParent(transform, false);
        }
        dashPose.sortingLayerID = dashRenderer.sortingLayerID;
        dashPose.sortingOrder = dashRenderer.sortingOrder;
        dashPose.sharedMaterial = dashRenderer.sharedMaterial;
        dashPose.flipX = dashRenderer.flipX;
        dashPose.flipY = dashRenderer.flipY;
        dashPose.color = dashRenderer.color;
        dashPose.sprite = dashFrames[0];
        dashPose.transform.localPosition = Vector3.zero;
        dashPose.transform.localScale = Vector3.one;
        dashPose.transform.localRotation = Quaternion.identity;
        dashPose.enabled = true;
        dashRenderer.enabled = false;
        animatorBeforeDash = anim != null && anim.enabled;
        if (animatorBeforeDash) anim.enabled = false;
    }

    private bool IsDashEnemy(Collider2D shape)
    {
        return shape != null && ((shape.TryGetComponent<Reina>(out var reina) && shape == reina.DashBody) ||
            shape.GetComponentInParent<Level5Hideout.Enemies.Yami>() != null ||
            shape.GetComponentInParent<Level5Hideout.Enemies.YamiShield>() != null);
    }

    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[16];
    private RaycastHit2D GroundRay(Vector2 origin, float distance)
    {
        int count = Physics2D.RaycastNonAlloc(origin, Vector2.down, groundHits, distance, whatIsGround);
        RaycastHit2D best = default(RaycastHit2D);
        for (int i = 0; i < count; i++)
        {
            var hit = groundHits[i];
            if (hit.collider == null || hit.collider.isTrigger || hit.collider.gameObject == gameObject || IsDashEnemy(hit.collider)) continue;
            if (best.collider == null || hit.distance < best.distance) best = hit;
        }
        return best;
    }

    private void IgnoreDuringDash(Collider2D shape)
    {
        if (col == null || shape == null || shape.isTrigger || dashPassThrough.Contains(shape) || Physics2D.GetIgnoreCollision(col, shape)) return;
        Physics2D.IgnoreCollision(col, shape, true);
        dashPassThrough.Add(shape);
    }

    private void EndDash()
    {
        if (!IsDashing) return;
        IsDashing = false;
        RestoreDashCollisions(false);
        nextDashTime = Mathf.Max(nextDashTime, Time.time + dashCooldown);
        if (rb != null) { rb.gravityScale = dashGravity; rb.velocity = new Vector2(dashDirection * moveSpeed, 0f); }   // carry into a run instead of stopping dead
        if (dashPose != null) dashPose.enabled = false;
        if (dashRenderer != null)
        {
            dashRenderer.sprite = spriteBeforeDash;
            dashRenderer.enabled = rendererBeforeDash;
        }
        if (anim != null && animatorBeforeDash) anim.enabled = true;
    }

    private bool OverlapsDashEnemy()
    {
        foreach (var enemy in dashPassThrough)
            if (enemy != null && enemy.enabled && col != null && col.Distance(enemy).distance <= .05f) return true;
        return false;
    }

    private void RestoreDashCollisions(bool force)
    {
        for (int i = dashPassThrough.Count - 1; i >= 0; i--)
        {
            var enemy = dashPassThrough[i];
            if (!force && enemy != null && enemy.enabled && col != null && col.Distance(enemy).distance <= .05f) continue;
            if (enemy != null && col != null) Physics2D.IgnoreCollision(col, enemy, false);
            dashPassThrough.RemoveAt(i);
        }
    }

    private void OnDestroy()
    {
        if (dashFrames != null)
            foreach (var frame in dashFrames) Destroy(frame);
    }

    private readonly RaycastHit2D[] wallHitBuffer = new RaycastHit2D[8];

    private bool IsValidWallCollider(Collider2D c)
    {
        if (c == null || c.gameObject == gameObject || c.isTrigger) return false;
        // ignore colliders marked with no wall slide or non-wall props like props (2)_4
        if (c.GetComponent<NoWallSlide>() != null || c.GetComponentInParent<NoWallSlide>() != null) return false;
        if (c.name.IndexOf("Props (2)_4", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        return true;
    }

    private RaycastHit2D RaycastWall(Vector2 origin, Vector2 direction, float checkDist, float vOffset)
    {
        RaycastHit2D hit = RaycastValidWall(origin, direction, checkDist);
        if (hit.collider == null)
        {
            hit = RaycastValidWall(origin + Vector2.up * vOffset, direction, checkDist);
            if (hit.collider == null)
            {
                hit = RaycastValidWall(origin + Vector2.down * vOffset, direction, checkDist);
            }
        }
        return hit;
    }

    private RaycastHit2D RaycastValidWall(Vector2 rayOrigin, Vector2 direction, float distance)
    {
        int hitCount = Physics2D.RaycastNonAlloc(rayOrigin, direction, wallHitBuffer, distance, whatIsGround);
        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hitCol = wallHitBuffer[i].collider;
            if (IsValidWallCollider(hitCol))
            {
                return wallHitBuffer[i];
            }
        }
        return default;
    }

    void CheckWall()
    {
        if (grounded)
        {
            isTouchingWall = false;
            wallDirection = 0;
            isWallSliding = false;
            return;
        }

        Vector2 origin = (col != null) ? (Vector2)col.bounds.center : (Vector2)transform.position;
        float halfWidth = (col != null) ? col.bounds.extents.x : 0.425f;
        float checkDist = halfWidth + wallCheckDistance;
        float vOffset = (col != null) ? (col.bounds.extents.y * 0.5f) : 0.5f;

        // check right side
        RaycastHit2D hitRight = RaycastWall(origin, Vector2.right, checkDist, vOffset);

        // check left side
        RaycastHit2D hitLeft = RaycastWall(origin, Vector2.left, checkDist, vOffset);

        bool rightValid = hitRight.collider != null;
        bool leftValid = hitLeft.collider != null;

        if (rightValid)
        {
            isTouchingWall = true;
            wallDirection = 1;
            wallContact = hitRight;
        }
        else if (leftValid)
        {
            isTouchingWall = true;
            wallDirection = -1;
            wallContact = hitLeft;
        }
        else
        {
            isTouchingWall = false;
            wallDirection = 0;
            isWallSliding = false;
        }

        if (isTouchingWall)
        {
            if (rb.velocity.y <= 0.1f)
            {
                isWallSliding = true;
            }
            else
            {
                isWallSliding = false;
            }
        }
        else
        {
            isWallSliding = false;
        }
    }

    float stepDistance;


    // footsteps while walking on the ground; quieter and slower while sneaking
    Collider2D footstepGround;
    OneLastTime.Systems.FootstepSurface footstepSurface;

    void UpdateFootsteps()
    {
        // a steady step rhythm (the original feel): 0.3 s apart, 0.5 s while sneaking
        bool moving = canMove && grounded && !IsDashing && !IsClimbing && rb != null && Mathf.Abs(rb.velocity.x) > 0.5f;
        if (!moving)
        {
            footstepTimer = 0.05f;
            OneLastTime.Systems.AudioManager.StopFootstepLayer();
            return;
        }
        footstepTimer -= Time.fixedDeltaTime;
        if (footstepTimer > 0f)
            return;
        footstepTimer = isSneaking ? 0.5f : 0.3f;
        OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.Footstep, isSneaking ? 0.35f : 1f);
    }

    float footstepTimer;

    void ApplyJumpGravity()
    {
        bool jumpHeld = OneLastTime.GameInput.Held(OneLastTime.GameInput.Action.Jump);
        if (rb.velocity.y < 0)
            rb.velocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1f) * Time.fixedDeltaTime;
        else if (rb.velocity.y > 0 && !jumpHeld)
            rb.velocity += Vector2.up * Physics2D.gravity.y * (lowJumpMultiplier - 1f) * Time.fixedDeltaTime;
    }

    void CheckGrounded()
    {
        bool wasGrounded = grounded;
        CheckGroundedRays();
        UpdateFootsteps();
        if (grounded) airJumpAvailable = true;
        if (grounded && !wasGrounded && Time.time - lastGroundedTime > 0.25f) OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.Land);
        if (grounded) lastGroundedTime = Time.time;
    }

    float lastGroundedTime;

    void CheckGroundedRays()
    {
        Vector2 checkOrigin = (col != null) ? (Vector2)col.bounds.center : (Vector2)transform.position;
        float rayDistance = (col != null) ? (col.bounds.extents.y + groundCheckDistance) : (1.025f + groundCheckDistance);

        RaycastHit2D hit = GroundRay(checkOrigin, rayDistance);

        // probe sides if center ray misses near edges
        if (hit.collider == null || hit.collider.gameObject == gameObject || hit.collider.isTrigger)
        {
            float probeOffset = (col != null) ? (col.bounds.extents.x * 0.6f) : 0.25f;
            RaycastHit2D hitL = GroundRay(checkOrigin + Vector2.left * probeOffset, rayDistance);
            RaycastHit2D hitR = GroundRay(checkOrigin + Vector2.right * probeOffset, rayDistance);

            if (hitL.collider != null && hitL.collider.gameObject != gameObject && !hitL.collider.isTrigger)
                hit = hitL;
            else if (hitR.collider != null && hitR.collider.gameObject != gameObject && !hitR.collider.isTrigger)
                hit = hitR;
        }

        if (hit.collider != null && hit.collider.gameObject != gameObject && !hit.collider.isTrigger)
        {
            if (hit.collider != footstepGround)
            {
                OneLastTime.Systems.AudioManager.StopFootstepLayer();
                footstepGround = hit.collider;
                footstepSurface = footstepGround.GetComponentInParent<OneLastTime.Systems.FootstepSurface>();
            }
            onStairs = SneakOnStairs && (Vector2.Angle(hit.normal, Vector2.up) > 5f || hit.collider.name.ToLowerInvariant().Contains("stair"));
            slopeNormal = hit.normal;
            slopeAngle = Vector2.Angle(slopeNormal, Vector2.up);

            if (slopeAngle <= maxSlopeAngle)
            {
                grounded = true;
                isOnSlope = slopeAngle > 0.1f;
            }
            else
            {
                grounded = false;
                isOnSlope = false;
            }
        }
        else
        {
            grounded = false;
            onStairs = false;
            isOnSlope = false;
            slopeNormal = Vector2.up;
            slopeAngle = 0f;
        }
    }
}
