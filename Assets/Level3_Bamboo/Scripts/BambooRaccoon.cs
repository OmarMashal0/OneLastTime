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
        public float followDistance = 1.4f;
        public float stopDistance = 0.35f;
        public float walkSpeed = 6.5f;
        public float catchUpDistance = 15f;

        private Collider2D playerBody;
        private PlayerMovement movement;
        private RaycastHit2D[] groundHits = new RaycastHit2D[8];

        private void Start()
        {
            Debug.Assert(player != null && animator != null && artwork != null);
            if (player == null)
                return;
            playerBody = player.GetComponent<Collider2D>();
            movement = player.GetComponent<PlayerMovement>();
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
            if (player.IsDead || player.ControlsLocked)
                return;

            if (Vector2.Distance(transform.position, player.transform.position) > catchUpDistance && player.IsGrounded)
            {
                SnapBehindPlayer();
                if (voice != null && catchUpSound != null)
                    voice.PlayOneShot(catchUpSound, 0.25f);
                return;
            }

            float goal = player.transform.position.x - Mathf.Sign(player.transform.localScale.x) * followDistance;
            if (Mathf.Abs(goal - transform.position.x) <= stopDistance)
                return;

            float speed = movement.IsSneaking ? movement.sneakSpeed : walkSpeed;
            float x = Mathf.MoveTowards(transform.position.x, goal, speed * Time.deltaTime);
            if (!FindGround(x, transform.position.y, out float y))
                return;

            artwork.flipX = x < transform.position.x;
            transform.position = new Vector3(x, y, transform.position.z);
            animator.SetBool("isMoving", true);
            animator.SetFloat("moveSpeed", speed);
        }

        private bool FindGround(float x, float feetY, out float groundY)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(movement.whatIsGround);
            int count = Physics2D.Raycast(new Vector2(x, feetY + 0.45f), Vector2.down, filter, groundHits, 1.0f);
            for (int i = 0; i < count; i++)
            {
                if (groundHits[i].collider == playerBody || groundHits[i].normal.y < 0.5f)
                    continue;
                groundY = groundHits[i].point.y;
                return true;
            }

            groundY = feetY;
            return false;
        }

        private void SnapBehindPlayer()
        {
            float y = playerBody.bounds.min.y;
            float x = player.transform.position.x - Mathf.Sign(player.transform.localScale.x) * followDistance;
            if (!FindGround(x, y, out float groundY))
                x = player.transform.position.x;
            transform.position = new Vector3(x, groundY, transform.position.z);
        }
    }
}

