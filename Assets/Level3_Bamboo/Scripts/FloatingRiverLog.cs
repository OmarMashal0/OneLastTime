using UnityEngine;

namespace Level3Bamboo.River
{
    // One mossy log in the river, built from two Lab 5 scripts:
    //   - RisingPlatform: the log moves back and forth between two waypoints, PointA and PointB (empty
    //     GameObjects in the scene, so the path can be seen and dragged in the Scene view).
    //     Vertical path = the log bobs up and down, horizontal path = it drifts left and right.
    //     The log has a Kinematic Rigidbody2D and is moved with MovePosition in FixedUpdate, so the physics
    //     engine knows it is moving (a collider moved through its Transform is treated as teleporting).
    //   - BrickBreak: OnCollisionEnter2D reads the contact point. Ryu landing on TOP breaks the log at once;
    //     touching its side does nothing.
    // Breaking: the standing collider switches off, the Break animation, sound and splash play once, the
    // ripple is hidden and the log stops moving. The picture then sinks and fades into the water.
    // Checkpoint reset (Lab 5 LevelManager.RespawnPlayer idea): when Ryu respawns, RiverCrossing calls
    // ResetLog, which puts the log back on its starting point, whole and floating.
    public class FloatingRiverLog : MonoBehaviour
    {
        public BoxCollider2D surface;
        [Tooltip("Kinematic Rigidbody2D on this log, moved with MovePosition.")]
        public Rigidbody2D body;
        [Tooltip("The Art child: SpriteRenderer + Animator with the Float and Break states.")]
        public Animator animator;
        [Tooltip("The log's SpriteRenderer (on the Art child, same object as the Animator). Faded while it sinks.")]
        public SpriteRenderer artwork;
        [Tooltip("The Ripple child: the animated ring of water around the log. Hidden when the log breaks.")]
        public GameObject ripple;
        [Tooltip("How fast the broken log sinks (units per second). It also fades out while sinking.")]
        public float sinkSpeed = 1.6f;

        [Header("Movement (Lab 5 RisingPlatform)")]
        public Transform PointA;
        public Transform PointB;
        public float speed = 0.6f;
        [Range(0f, 1f)]
        [Tooltip("Where between PointA (0) and PointB (1) the log starts, so the logs are out of step.")]
        public float startOffset;

        private bool AtoB = true;

        public bool Broken { get; private set; }
        public Vector2 Velocity { get; private set; }   // how fast the log is moving right now
        public Transform art => animator.transform;

        private RiverCrossing crossing;

        // Called once by RiverCrossing when the scene starts.
        public void Initialize(RiverCrossing owner)
        {
            crossing = owner;
            ResetLog(false);
        }

        // deployed = false: the log is hidden (logs not placed yet). true: it floats, ready to land on.
        public void ResetLog(bool deployed)
        {
            Vector3 start = Vector3.Lerp(PointA.position, PointB.position, startOffset);
            transform.position = start;
            body.position = start;
            AtoB = true;
            Velocity = Vector2.zero;
            artwork.color = Color.white;
            art.localPosition = Vector3.zero;
            Broken = false;
            surface.enabled = deployed;
            gameObject.SetActive(deployed);
            ripple.SetActive(true);
            if (deployed)
                animator.Play("Float", 0, Random.value);
        }

        void OnCollisionEnter2D(Collision2D other)
        {
            CheckLanding(other);
        }

        // Also checked while touching, in case Ryu slides from the side up onto the top.
        void OnCollisionStay2D(Collision2D other)
        {
            CheckLanding(other);
        }

        // BrickBreak checks "contact point below the brick"; here the contact point must be on the log's top
        // edge and Ryu must not be moving up (brushing the top corner on the way up does nothing).
        private void CheckLanding(Collision2D other)
        {
            if (!other.gameObject.CompareTag("Player") || Broken || !crossing.ActiveAttempt)
                return;

            bool onTop = other.GetContact(0).point.y >= surface.bounds.max.y - 0.05f;
            bool notRising = other.rigidbody.velocity.y <= Velocity.y + 0.1f;   // a rising log may lift him
            if (onTop && notRising)
                Break();
        }

        // Runs once per log: collider off, Break animation, ripple hidden, sound and splash.
        private void Break()
        {
            Broken = true;
            Velocity = Vector2.zero;
            surface.enabled = false;
            animator.Play("Break");
            ripple.SetActive(false);
            crossing.PlayBreak(transform.position);
        }

        // RisingPlatform's movement, in FixedUpdate because it moves a Rigidbody2D (stops by itself when paused).
        void FixedUpdate()
        {
            if (Broken || !crossing.ActiveAttempt)
                return;

            Vector2 target = AtoB ? PointB.position : PointA.position;
            Vector2 next = Vector2.MoveTowards(body.position, target, speed * Time.fixedDeltaTime);
            Velocity = (next - body.position) / Time.fixedDeltaTime;
            body.MovePosition(next);
            if (Vector2.Distance(next, target) < 0.01f)
                AtoB = !AtoB;
        }

        // Once broken, the log sinks and fades out (while the short Break clip plays).
        void Update()
        {
            if (!Broken || art.localPosition.y <= -1.2f)
                return;
            art.localPosition += Vector3.down * sinkSpeed * Time.deltaTime;
            float fade = Mathf.InverseLerp(-1.2f, -0.2f, art.localPosition.y);
            artwork.color = new Color(1f, 1f, 1f, fade);
        }
    }
}
