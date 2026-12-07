using UnityEngine;

namespace Level3Bamboo
{
    // Keep the pet out of physics so it cannot push Ryu or trigger puzzles.
    public class BambooRaccoon : MonoBehaviour
    {
        public BambooPlayerController player;
        public Animator animator;
        public SpriteRenderer artwork;
        public AudioSource voice;
        public AudioClip catchUpSound;
        public CaveZone caveZone;
        public float followDistance = 1.4f;
        public float stopDistance = 0.35f;
        public float walkSpeed = 6.5f;
        public float catchUpDistance = 15f;

        private Collider2D playerBody;
        private Rigidbody2D motion;
        private float followFacing = 1f;
        private PlayerMovement movement;
        private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
        private ContactFilter2D groundFilter;

        private void Start()
        {
            Debug.Assert(player != null && animator != null && artwork != null);
            if (player == null)
                return;
            playerBody = player.GetComponent<Collider2D>();
            motion = player.GetComponent<Rigidbody2D>();
            movement = player.GetComponent<PlayerMovement>();
            groundFilter.SetLayerMask(movement.whatIsGround);
            groundFilter.useTriggers = false;
            player.Respawned += SnapBehindPlayer;
            SnapBehindPlayer();
        }

        private void OnDestroy()
        {
            if (player != null)
                player.Respawned -= SnapBehindPlayer;
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f || player == null)
                return;

            animator.SetBool("isMoving", false);
            animator.SetFloat("moveSpeed", 0f);
            if (caveZone != null && caveZone.PlayerInside)
            {
                artwork.enabled = false;
                return;
            }
            if (!artwork.enabled)
            {
                if (!player.IsGrounded || !TrySnapBehindPlayer()) return;
                artwork.enabled = true;
            }
            if (player.IsDead || player.ControlsLocked)
                return;

            float velocity = motion.velocity.x;
            if (Mathf.Abs(velocity) < 0.12f) return;
            if (Mathf.Abs(velocity) > 0.5f) followFacing = Mathf.Sign(velocity);

            if (Vector2.Distance(transform.position, player.transform.position) > catchUpDistance
                && player.IsGrounded && TrySnapBehindPlayer())
            {
                if (voice != null && catchUpSound != null)
                    voice.PlayOneShot(catchUpSound, 0.25f);
                return;
            }

            float goal = player.transform.position.x - followFacing * followDistance;
            float gap = goal - transform.position.x;
            if (Mathf.Abs(gap) <= stopDistance)
                return;

            float speed = movement.IsSneaking ? movement.sneakSpeed : walkSpeed;
            float step = Mathf.Min(Mathf.Abs(gap) - stopDistance, speed * Time.deltaTime);
            float x = transform.position.x + Mathf.Sign(gap) * step;
            if (!FindGround(x, transform.position.y, out float y))
                return;

            artwork.flipX = x < transform.position.x;
            float feet = Mathf.MoveTowards(transform.position.y, y, 6f * Time.deltaTime);
            transform.position = new Vector3(x, feet, transform.position.z);
            animator.SetBool("isMoving", true);
            animator.SetFloat("moveSpeed", step / Time.deltaTime);
        }

        private bool FindGround(float x, float feetY, out float groundY)
        {
            int count = Physics2D.Raycast(new Vector2(x, feetY + 0.45f), Vector2.down, groundFilter, groundHits, 1.0f);
            for (int i = 0; i < count; i++)
            {
                if (groundHits[i].fraction <= 0f || groundHits[i].rigidbody == motion || groundHits[i].normal.y < 0.5f)
                    continue;
                groundY = groundHits[i].point.y;
                return true;
            }

            groundY = feetY;
            return false;
        }

        private void SnapBehindPlayer()
        {
            TrySnapBehindPlayer();
        }

        private bool TrySnapBehindPlayer()
        {
            float y = playerBody.bounds.min.y;
            followFacing = player.transform.localScale.x >= 0f ? 1f : -1f;
            float x = player.transform.position.x - followFacing * followDistance;
            if (!FindGround(x, y, out float groundY))
                return false;
            transform.position = new Vector3(x, groundY, transform.position.z);
            return true;
        }
    }
}

