using System.Collections.Generic;
using UnityEngine;
using OneLastTime.Systems;

[RequireComponent(typeof(Rigidbody2D))]
public class VillagePlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 8f;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private LevelManager levelManager;
    [SerializeField] private float groundCheckDistance = 0.15f;
    [SerializeField] private LayerMask groundLayer = ~0;
    [SerializeField] private float slideSpeed = 10f;
    [SerializeField] private BoxCollider2D climbableWall;
    private const float ClimbDuration = 0.64f;
    private const float ClimbClearance = 0.06f;
    [SerializeField, Min(0f)] private float climbReachAboveHead = 1.8f;
    private Vector2 climbStart;
    private Vector2 climbEnd;
    private float climbElapsed;
    private float savedGravity;
    private readonly Collider2D[] climbObstacles = new Collider2D[16];
    private const float SlideDuration = 10f / 18f;
    private const float AttackDuration = 12f / 18f;
    private enum Action { Free, Slide, Attack, Climb }
    private Action action;
    private float actionStart;
    private readonly HashSet<VillageEnemy> struckThisAttack = new HashSet<VillageEnemy>();
    private bool grounded;
    private float facing = 1f;
    private float nextFootstep;
    public float Facing => facing;

    private Rigidbody2D body;
    private BoxCollider2D playerCollider;
    private Vector2 standingSize;
    private Vector2 standingOffset;
    private Animator animator;
    private float moveInput;
    private bool jumpRequested;
    private Vector2 initialSpawn;
    private SpriteRenderer playerSprite;
    private Color normalColor;
    private float flashEnds;
    private bool movementLocked;
    public bool IsMovementLocked => movementLocked;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        playerCollider = GetComponent<BoxCollider2D>();
        standingSize = playerCollider.size;
        standingOffset = playerCollider.offset;
        animator = GetComponentInChildren<Animator>();
        playerSprite = GetComponentInChildren<SpriteRenderer>();
        normalColor = playerSprite.color;
        initialSpawn = body.position;
        Respawn();
    }

    public void Respawn()
    {
        EndClimb();
        action = Action.Free;
        RestoreHitbox();
        levelManager.Respawn(initialSpawn);
        body.velocity = Vector2.zero;
        body.angularVelocity = 0f;
        jumpRequested = false;
    }

    private void Update()
    {
        if (movementLocked)
        {
            moveInput = 0f;
            jumpRequested = false;
            return;
        }

        if (action == Action.Climb) return;

        moveInput = Input.GetAxisRaw("Horizontal");

        float elapsed = Time.time - actionStart;
        if (action == Action.Slide && elapsed >= SlideDuration)
        {
            action = Action.Free;
            RestoreHitbox();
        }
        if (action == Action.Attack && elapsed >= AttackDuration) action = Action.Free;

        if (action == Action.Free && moveInput != 0f)
        {
            facing = Mathf.Sign(moveInput);
            playerSprite.flipX = facing < 0f;
        }

        if (action == Action.Free)
        {
            if (Input.GetMouseButtonDown(0))
            {
                action = Action.Attack;
                struckThisAttack.Clear();
                actionStart = Time.time;
                animator.SetTrigger("Strike");
                AudioManager.Play(Sfx.SwordSwing);
            }
            else if (grounded && (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)))
            {
                action = Action.Slide;
                actionStart = Time.time;
                playerCollider.size = new Vector2(standingSize.x, standingSize.y * 0.5f);
                playerCollider.offset = standingOffset + Vector2.down * (standingSize.y * 0.25f);
                animator.SetTrigger("Slide");
            }
            else
            {
                if (Input.GetButtonDown("Jump")) jumpRequested = true;
            }
        }
        UpdateAnimator();
        if (action == Action.Attack)
        {
            float frame = (Time.time - actionStart) * 18f;
            if ((frame >= 2f && frame < 6f) || (frame >= 8f && frame < 11f)) Strike();
        }
    }

    public void SetMovementLocked(bool locked)
    {
        movementLocked = locked;
        if (!locked) return;

        EndClimb();

        moveInput = 0f;
        jumpRequested = false;
        body.velocity = Vector2.zero;
        body.angularVelocity = 0f;
        action = Action.Free;
        RestoreHitbox();
        animator.ResetTrigger("Strike");
        animator.ResetTrigger("Slide");
        UpdateAnimator();
    }

    public void HitByCarrot()
    {
        if (IsMovementLocked) return;

        playerSprite.color = Color.red;
        flashEnds = Time.time + 0.25f;
    }

    private void LateUpdate()
    {
        if (flashEnds <= 0f) return;
        float remaining = Mathf.Clamp01((flashEnds - Time.time) / 0.25f);
        playerSprite.color = Color.Lerp(normalColor, Color.red, remaining);
        if (remaining == 0f) flashEnds = 0f;
    }

    private void RestoreHitbox()
    {
        playerCollider.size = standingSize;
        playerCollider.offset = standingOffset;
    }

    private void Strike()
    {
        Bounds bounds = playerCollider.bounds;
        Vector2 center = (Vector2)bounds.center + Vector2.right * (facing * 1.1f);
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, new Vector2(2.3f, bounds.size.y), 0f))
        {
            VillageEnemy enemy = hit.GetComponentInParent<VillageEnemy>();
            if (enemy != null && struckThisAttack.Add(enemy)) enemy.TakeHit();
        }
    }

    private void UpdateAnimator()
    {
        animator.SetFloat("Height", body.velocity.y);
        animator.SetFloat("Speed", Mathf.Abs(body.velocity.x));
        animator.SetBool("Grounded", movementLocked || grounded);
        animator.SetInteger("Action", (int)action);
    }

    private void FixedUpdate()
    {
        if (action == Action.Climb)
        {
            AdvanceClimb();
            return;
        }

        bool wasGrounded = grounded;
        grounded = IsGrounded();
        if (grounded && !wasGrounded && body.velocity.y < -2f) AudioManager.Play(Sfx.Land);
        if (movementLocked)
        {
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            return;
        }

        if (TryStartClimb()) return;

        float speed = action == Action.Slide ? facing * slideSpeed : action == Action.Attack ? 0f : moveInput * moveSpeed;
        body.velocity = new Vector2(speed, body.velocity.y);

        if (grounded && action == Action.Free && moveInput != 0f && Time.time >= nextFootstep)
        {
            AudioManager.Play(Sfx.Footstep);
            nextFootstep = Time.time + 0.28f;
        }

        if (jumpRequested && grounded)
        {
            body.velocity = new Vector2(body.velocity.x, jumpForce);
            AudioManager.Play(Sfx.Jump);
        }

        jumpRequested = false;
    }

    private bool TryStartClimb()
    {
        if (action != Action.Free || climbableWall == null || !climbableWall.isActiveAndEnabled)
            return false;

        bool climbPressed = Input.GetAxisRaw("Vertical") > 0f;
        if (grounded && !jumpRequested && !climbPressed) return false;

        Bounds player = playerCollider.bounds;
        Bounds wall = climbableWall.bounds;
        bool fromLeft = player.center.x < wall.min.x;
        bool fromRight = player.center.x > wall.max.x;
        if (!fromLeft && !fromRight) return false;

        float direction = fromLeft ? 1f : -1f;
        if (moveInput * direction <= 0f && !(moveInput == 0f && (climbPressed || jumpRequested)))
            return false;

        float edge = fromLeft ? wall.min.x : wall.max.x;
        float front = fromLeft ? player.max.x : player.min.x;
        float rise = wall.max.y - player.min.y + ClimbClearance;
        if (Mathf.Abs(edge - front) > 0.3f || rise <= 0f || wall.max.y - player.max.y > climbReachAboveHead)
            return false;

        float landingX = edge + direction * (player.extents.x + 0.12f);
        float travel = landingX - player.center.x;
        Vector2 verticalSweep = (Vector2)player.center + Vector2.up * ((rise + ClimbClearance) * 0.5f);
        Vector2 topSweep = (Vector2)player.center + new Vector2(travel * 0.5f, rise);
        if (!ClimbPathIsClear(verticalSweep, new Vector2(player.size.x - ClimbClearance, player.size.y + rise - ClimbClearance)) ||
            !ClimbPathIsClear(topSweep, new Vector2(player.size.x + Mathf.Abs(travel), player.size.y)))
            return false;

        facing = direction;
        playerSprite.flipX = facing < 0f;
        climbStart = body.position;
        climbEnd = climbStart + new Vector2(travel, rise);
        climbElapsed = 0f;
        savedGravity = body.gravityScale;
        body.gravityScale = 0f;
        body.velocity = Vector2.zero;
        jumpRequested = false;
        action = Action.Climb;
        UpdateAnimator();
        AudioManager.Play(Sfx.Climb);
        return true;
    }

    private bool ClimbPathIsClear(Vector2 center, Vector2 size)
    {
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
        int count = Physics2D.OverlapBox(center, size, 0f, filter, climbObstacles);
        for (int i = 0; i < count; i++)
        {
            if (climbObstacles[i].attachedRigidbody != body) return false;
        }
        return count < climbObstacles.Length;
    }

    private void AdvanceClimb()
    {
        climbElapsed += Time.fixedDeltaTime;
        float progress = Mathf.Clamp01(climbElapsed / ClimbDuration);
        float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.64f, progress));
        float over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.64f, 1f, progress));
        body.position = new Vector2(Mathf.Lerp(climbStart.x, climbEnd.x, over),
            Mathf.Lerp(climbStart.y, climbEnd.y, up));
        body.velocity = Vector2.zero;
        if (progress < 1f) return;

        EndClimb();
        grounded = true;
        UpdateAnimator();
    }

    private void EndClimb()
    {
        if (action != Action.Climb) return;
        body.gravityScale = savedGravity;
        action = Action.Free;
    }

    private void OnDisable() => EndClimb();

    private bool IsGrounded()
    {
        Vector2 feet = groundCheck.position;
        if (climbableWall != null && climbableWall.isActiveAndEnabled)
        {
            Bounds wall = climbableWall.bounds;
            if (feet.x >= wall.min.x && feet.x <= wall.max.x &&
                Mathf.Abs(feet.y - wall.max.y) <= groundCheckDistance && body.velocity.y <= 0f)
                return true;
        }

        return Physics2D.OverlapCircle(feet, groundCheckDistance, groundLayer) != null;
    }
}
