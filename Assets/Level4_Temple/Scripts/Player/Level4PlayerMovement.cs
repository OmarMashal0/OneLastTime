using OneLastTime.Systems;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Level4PlayerMovement : MonoBehaviour
{



    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float jumpForce = 12f;
    [SerializeField] private float slopeCheckDistance = 0.5f;
    [SerializeField] private float maxSlopeAngle = 50f;

    [SerializeField] private PhysicsMaterial2D noFriction;
    [SerializeField] private PhysicsMaterial2D fullFriction;


    [Header("Ground check")]
    public Transform groundCheck;       // empty child object at the player's feet
    public float groundCheckRadius = 0.15f;
    [SerializeField] public LayerMask whatIsGround;

    [Header("State flags")]
    public bool canMove = true;           // dash, parry recovery, turn this off
    public bool controlsInverted = false; // hallucination mirrored controls

    private bool grounded;
    private bool canJump;
    private bool isJumping;
    private float nextFootstep;

    private float xInput; // Horizontal input recorded;

    private int facingDirection = 1;


    private Rigidbody2D rb;

    private Vector2 groundNormal;
    private readonly ContactPoint2D[] contacts = new ContactPoint2D[8];
    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[4];

    private Animator anim;
    private ContactFilter2D walkableGround;





    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();

        walkableGround.SetLayerMask(whatIsGround);
        walkableGround.SetNormalAngle(90f - maxSlopeAngle, 90f + maxSlopeAngle);
    }

    void Update()
    {
        // Reading input
       readInput();
    }

    void FixedUpdate()
    {
        checkGround();
        movement();
    }

    void checkGround()
    {
        if (rb.velocity.y <= 0f)
            isJumping = false;
        bool wasGrounded = grounded;
        float fallSpeed = -rb.velocity.y;
        groundNormal = Vector2.zero;

        if (!isJumping)
        {
            int count = rb.GetContacts(walkableGround, contacts);
            for (int i = 0; i < count; i++)
                if (contacts[i].normal.y > groundNormal.y)
                    groundNormal = contacts[i].normal;

            if (groundNormal == Vector2.zero && wasGrounded)
            {
                float step = Mathf.Abs(moveSpeed * xInput) * Time.fixedDeltaTime;
                float drop = step * Mathf.Tan(maxSlopeAngle * Mathf.Deg2Rad);
                float reach = drop + Physics2D.defaultContactOffset;
                if (reach > slopeCheckDistance)
                    reach = slopeCheckDistance;
                if (rb.Cast(Vector2.down, walkableGround, groundHits, reach) > 0)
                {
                    groundNormal = groundHits[0].normal;
                    rb.position += Vector2.down * Mathf.Max(0f, groundHits[0].distance - Physics2D.defaultContactOffset);
                }
            }
        }

        grounded = groundNormal.y > 0f;
        canJump = grounded;
        if (grounded && !wasGrounded && fallSpeed > 1.5f)
        {
            AudioManager.Play(Sfx.Land);
            nextFootstep = Time.time + 0.24f;
        }
    }

    private void movement()
    {
        if (!canMove)
            return;
        float speed = moveSpeed * xInput;
        if (grounded)
        {
            Vector2 tangent = new Vector2(groundNormal.y, -groundNormal.x);
            rb.velocity = tangent * speed;
            if (Mathf.Abs(speed) > 0.1f && Time.time >= nextFootstep)
            {
                AudioManager.Play(Sfx.Footstep);
                nextFootstep = Time.time + 0.32f;
            }
            rb.sharedMaterial = speed == 0f ? fullFriction : noFriction;
            if (speed == 0f)
                rb.AddForce(-tangent * Vector2.Dot(Physics2D.gravity, tangent) * rb.gravityScale * rb.mass);
        }
        else
        {
            rb.sharedMaterial = noFriction;
            rb.velocity = new Vector2(speed, rb.velocity.y);
        }
    }

    void readInput()
    {
        // Parry/dash/slash disable movement so this flag is important.
        if (canMove)
        {
            xInput = Input.GetAxisRaw("Horizontal");
            // Hallucination: swap left and right before facing and movement read the input.
            if (controlsInverted)
                xInput = -xInput;
            if (xInput == 1 && facingDirection == -1)
                Flip();
            else if (xInput == -1 && facingDirection == 1)
                Flip();
            if (Input.GetButtonDown("Jump"))
                Jump();
        }


   

        if (anim != null)
        {
            anim.SetFloat("moveSpeed", xInput == 0f ? 0f : Mathf.Abs(rb.velocity.x));
            anim.SetFloat("jumpHeight", rb.velocity.y);
            anim.SetBool("grounded", grounded && !isJumping);
        }

    }

    void Jump()
    {
        if (canJump)
        {
            canJump = false;
            isJumping = true;
            grounded = false;
            rb.velocity = Vector2.up * (jumpForce / rb.mass);
            AudioManager.Play(Sfx.Jump);
        }
    }

    void Flip()
    {
        facingDirection *= -1;
        transform.Rotate(0.0f, 180.0f, 0.0f);
    }

}
