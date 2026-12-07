using System.Collections;
using TMPro;
using UnityEngine;

namespace Level3Bamboo
{
    // A trigger that covers the whole cave (and the hole above it). It also owns the cave "reset".
    // While Ryu is inside: Shift walks a little slower, the camera may follow him below the forest
    // floor, and the cave instruction shows. His respawn point is the Retry Point ABOVE the cave,
    // just before the cracked ground.
    // The cave resets (bear asleep at home, torch back on its bracket, cracked ground whole again,
    // introduction ready) when Ryu dies, and when he climbs out of the escape shaft.
    // The cave holds two logs behind the bear family. Each one is "pending" from the moment Ryu picks it up
    // until he climbs out of the shaft. If he dies, every pending cave log goes back to its spot and the
    // counter drops by one for each of them (only for those). Logs he already carried out stay collected.
    // Every other log is left alone.
    // (The team's PlayerMovement already walks slowly with Left Shift everywhere; the cave only lowers that speed.)
    // It also runs the cave's pieces: the wall torch Ryu picks up (F toggles it), the cracked ground that
    // drops him in, the camera introduction of the sleeping family, and wall-jumping in the escape shaft.
    // Runs after the team's PlayerMovement, so the shaft's velocity change is the one that counts.
    [DefaultExecutionOrder(50)]
    public class CaveZone : MonoBehaviour
    {
        public BambooPlayerController player;
        public PlayerMovement movement;
        public CameraFollow2D cameraFollow;
        [Tooltip("The cave's logs. The instruction hides once all of them have been collected.")]
        public CollectibleLog[] logs;
        public LogCollection logCollection;
        public GameObject instruction;
        [Tooltip("Ryu's feet are placed here when he dies in the cave (above ground, before the cracked ground).")]
        public Transform retryPoint;
        [Tooltip("Ryu's feet are placed here if he dies after climbing out.")]
        public Transform surfaceReturn;
        [Tooltip("Forest foreground plants that would float inside the cave view. Hidden while Ryu is underground.")]
        public GameObject[] surfaceForeground;

        [Header("Reset for another try")]
        public SleepingBear bear;

        [Header("Torch: on the wall bracket, E picks it up, F switches it")]
        public Collider2D playerCollider;
        public Transform torchBracket;
        [Tooltip("The burning torch, its glow and its light mask on the bracket.")]
        public GameObject wallTorch;
        public SpriteRenderer keyPrompt;
        public float torchReach = 1.3f;
        public Vector2 promptOffset = new Vector2(0f, 0.9f);
        [Tooltip("The torch in Ryu's hand (child of Ryu) with its Lit/Unlit animator.")]
        public GameObject handTorch;
        public Animator handAnimator;
        public GameObject handGlow;
        public TMP_Text torchHint;
        public float hintSeconds = 2.5f;
        public AudioSource torchSound;
        [Tooltip("On the hand torch: plays the on/off clicks.")]
        public AudioSource toggleSound;
        public AudioClip pickupClip, onClip, offClip;

        [Header("Cracked ground over the cave")]
        public PlayerTriggerZone crackTrigger;
        public Collider2D groundSupport;
        public Animator groundAnimator;
        public SpriteRenderer groundArt;
        public Sprite wholeGround;
        public AudioSource crackSound;
        public AudioClip collapseClip;
        public float crackSeconds = 0.3f;
        public float dropSeconds = 0.4f;

        [Header("Introduction: camera shows the sleeping family after each fall")]
        public Transform family;
        public GameObject caption;
        public float zoomSize = 3.6f;
        public float moveSeconds = 1.3f;
        public float holdSeconds = 2.4f;
        public float settleSeconds = 0.8f;

        [Header("Escape shaft: wall-slide and wall-jump on these walls only")]
        public PlayerTriggerZone shaft;
        public Rigidbody2D body;
        public Collider2D[] climbWalls;
        public float slideSpeed = 1.6f;
        public Vector2 jumpVelocity = new Vector2(6.5f, 13f);
        public float pushSeconds = 0.18f;
        public float wallCheckDistance = 0.12f;

        public bool InShaft => shaft != null && shaft.PlayerInside;
        // the bear listens for running only after the introduction, once left/right was let go
        public bool Listening { get; private set; }

        bool torchHeld, torchLit;
        float hintTimer;
        bool cracking, collapsed, wasOnCrack;
        float crackTimer;
        bool introPlayed, introPlaying, introLockedControls;
        float normalZoom, normalLookAhead;
        int queuedJumpSide, pushSide;
        float pushTimer;

        public float caveSneakSpeed = 2.2f;
        [Tooltip("The lowest point the camera may show while Ryu is in the cave.")]
        public float caveCameraBottom = -14.2f;
        [Tooltip("How fast (units per second) the camera's floor limit moves down or back up.")]
        public float cameraLimitSpeed = 9f;

        public bool PlayerInside { get; private set; }

        private bool[] pending;     // per cave log: collected, but Ryu has not reached the surface with it yet
        private bool[] carriedOut;  // per cave log: he reached the surface with it, never return it again
        private float normalSneakSpeed;
        private float normalCameraBottom;

        void Start()
        {
            pending = new bool[logs.Length];
            carriedOut = new bool[logs.Length];
            normalSneakSpeed = movement.sneakSpeed;
            normalCameraBottom = cameraFollow.groundBottomY;
            instruction.SetActive(false);
            keyPrompt.enabled = false;
            handTorch.SetActive(false);
            caption.SetActive(false);
            groundAnimator.Play("Intact");
            player.Respawned += OnRespawned;
        }

        void OnDestroy()
        {
            if (player != null)
                player.Respawned -= OnRespawned;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (other != playerCollider || PlayerInside || player.IsDead)
                return;
            PlayerInside = true;
            player.SetCheckpoint(retryPoint.position);
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (other != playerCollider || !PlayerInside || player.IsDead)
                return;
            PlayerInside = false;
            // Climbed out of the shaft: later deaths respawn on the far side, and the cave is reset.
            if (InShaft)
            {
                player.SetCheckpoint(surfaceReturn.position);
                for (int i = 0; i < logs.Length; i++)
                {
                    if (pending[i])
                        carriedOut[i] = true;   // safe on the surface: kept for the rest of the run
                    pending[i] = false;
                }
            }
            ResetCave();
        }

        // Ryu respawned (he is now above the cave): reset the cave, put the forest settings back at once,
        // and snap the camera onto Ryu.
        private void OnRespawned()
        {
            PlayerInside = false;
            for (int i = 0; i < logs.Length; i++)
            {
                if (pending[i])
                    logCollection.Uncollect(logs[i]);   // back to its spot, counter -1 (only once per log)
                pending[i] = false;
            }
            ResetCave();
            movement.sneakSpeed = normalSneakSpeed;
            cameraFollow.groundBottomY = normalCameraBottom;
            cameraFollow.Target = player.transform;
            cameraFollow.ResetPositionImmediate();
        }

        // The one reset for another try (the cave logs are handled in OnRespawned).
        public void ResetCave()
        {
            // introduction ready again (if stopped half way: camera back on Ryu, controls back)
            StopAllCoroutines();
            if (introPlaying) GiveCameraBack();
            caption.SetActive(false);
            ReleaseIntroControls();
            introPlaying = introPlayed = Listening = false;

            bear.ResetBear();

            // torch back on the bracket, nothing in Ryu's hand
            torchHeld = false;
            keyPrompt.enabled = false;
            wallTorch.SetActive(true);
            SetLit(false);
            handTorch.SetActive(false);

            // cracked ground whole again
            cracking = collapsed = false;
            crackTimer = 0f;
            groundSupport.enabled = true;
            groundArt.sprite = wholeGround;
            groundArt.transform.localPosition = Vector3.zero;
            groundArt.color = Color.white;
            groundAnimator.Play("Intact", 0, 0f);
            groundAnimator.Update(0f);
        }

        void Update()
        {
            movement.sneakSpeed = PlayerInside ? caveSneakSpeed : normalSneakSpeed;

            float bottom = PlayerInside ? caveCameraBottom : normalCameraBottom;
            cameraFollow.groundBottomY = Mathf.MoveTowards(cameraFollow.groundBottomY, bottom, cameraLimitSpeed * Time.deltaTime);

            // Picked up in the cave (and not yet carried out): remember it, so a death can return it.
            bool anyLogLeft = false;
            for (int i = 0; i < logs.Length; i++)
            {
                bool collected = !logs[i].gameObject.activeSelf;
                if (PlayerInside && collected && !player.IsDead && !carriedOut[i])
                    pending[i] = true;
                if (!collected)
                    anyLogLeft = true;
            }

            bool showInstruction = PlayerInside && anyLogLeft && !caption.activeSelf && Time.timeScale > 0f;
            if (instruction.activeSelf != showInstruction) instruction.SetActive(showInstruction);
            foreach (GameObject plant in surfaceForeground)
                if (plant != null && plant.activeSelf == PlayerInside) plant.SetActive(!PlayerInside);

            UpdateTorch();
            UpdateCrack();
            UpdateIntro();
            if (CanClimb() && (Input.GetKeyDown(KeyCode.Space) || Input.GetButtonDown("Jump")))
            {
                int side = TouchingWallSide();
                if (side != 0) queuedJumpSide = side;
            }
        }

        // ---------- torch ----------
        void UpdateTorch()
        {
            if (Time.timeScale <= 0f) return;
            if (!torchHeld)
            {
                bool near = !player.IsDead && !logCollection.BusyWithLog
                    && Vector2.Distance(playerCollider.bounds.center, torchBracket.position) <= torchReach;
                keyPrompt.enabled = near;
                if (!near) return;
                logCollection.OtherInteractionInRange = true;   // stops the camera's E zoom
                keyPrompt.transform.position = torchBracket.position + (Vector3)promptOffset;
                if (!Input.GetKeyDown(KeyCode.E)) return;
                torchHeld = true;
                keyPrompt.enabled = false;
                wallTorch.SetActive(false);
                handTorch.SetActive(true);
                SetLit(true);
                ShowHint();
                if (torchSound != null && pickupClip != null) torchSound.PlayOneShot(pickupClip, 0.6f);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F))
            {
                SetLit(!torchLit);
                ShowHint();
                var clip = torchLit ? onClip : offClip;
                if (toggleSound != null && clip != null) toggleSound.PlayOneShot(clip, 0.5f);
            }
            if (hintTimer > 0f)
            {
                hintTimer -= Time.deltaTime;
                torchHint.enabled = hintTimer > 0f;
            }
        }

        void SetLit(bool on)
        {
            torchLit = on;
            handGlow.SetActive(on);
            if (handTorch.activeInHierarchy) handAnimator.Play(on ? "Lit" : "Unlit");
            if (!on && !torchHeld && torchHint != null) torchHint.enabled = false;
        }

        void ShowHint()
        {
            torchHint.text = "F \u2014 Torch";
            torchHint.enabled = true;
            hintTimer = hintSeconds;
        }

        // ---------- cracked ground ----------
        void UpdateCrack()
        {
            bool onCrack = crackTrigger.PlayerInside;
            if (onCrack && !wasOnCrack && !cracking && !collapsed)
            {
                cracking = true;
                crackTimer = 0f;
                groundAnimator.Play("Crack");
                if (crackSound != null) crackSound.Play();
            }
            wasOnCrack = onCrack;
            // deltaTime is 0 while paused, so the countdowns wait
            if (cracking)
            {
                crackTimer += Time.deltaTime;
                if (crackTimer < crackSeconds) return;
                cracking = false;
                collapsed = true;
                crackTimer = 0f;
                groundSupport.enabled = false;
                groundAnimator.Play("Collapse");
                if (crackSound != null && collapseClip != null) crackSound.PlayOneShot(collapseClip, 0.8f);
                // Lose the running momentum once; Ryu keeps control during the fall.
                body.velocity = new Vector2(0f, body.velocity.y);
            }
        }

        // ---------- introduction ----------
        void UpdateIntro()
        {
            if (!introPlayed && PlayerInside && !player.IsDead
                && player.transform.position.y < family.position.y + 2f && Time.timeScale > 0f)
            {
                introPlayed = true;
                StartCoroutine(Introduce());
            }
        }

        IEnumerator Introduce()
        {
            introPlaying = true;
            normalZoom = cameraFollow.TargetZoom;
            normalLookAhead = cameraFollow.lookAhead;
            // Let the camera follow Ryu's drop before gliding to the sleeping family.
            yield return Wait(settleSeconds);
            if (!player.ControlsLocked && !player.IsDead)
            {
                player.LockControls(true);
                introLockedControls = true;
            }
            cameraFollow.Target = family;
            cameraFollow.lookAhead = 0f;
            cameraFollow.SetZoom(zoomSize);
            instruction.SetActive(false);
            caption.SetActive(true);
            yield return Wait(moveSeconds);
            yield return Wait(holdSeconds);
            caption.SetActive(false);
            GiveCameraBack();
            yield return Wait(moveSeconds);
            introPlaying = false;
            ReleaseIntroControls();
            Listening = true;
        }

        void ReleaseIntroControls()
        {
            if (!introLockedControls) return;
            introLockedControls = false;
            if (!player.IsDead) player.LockControls(false);
        }

        void GiveCameraBack()
        {
            cameraFollow.Target = player.transform;
            cameraFollow.lookAhead = normalLookAhead;
            if (normalZoom > 0f) cameraFollow.SetZoom(normalZoom);
        }

        static IEnumerator Wait(float seconds)   // freezes while paused
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        // ---------- escape shaft ----------
        void FixedUpdate()
        {
            if (!CanClimb()) { queuedJumpSide = 0; pushTimer = 0f; return; }
            if (queuedJumpSide != 0)
            {
                pushSide = -queuedJumpSide;
                body.velocity = new Vector2(pushSide * jumpVelocity.x, jumpVelocity.y);
                var scale = player.transform.localScale;
                scale.x = Mathf.Abs(scale.x) * pushSide;
                player.transform.localScale = scale;
                pushTimer = pushSeconds;
                queuedJumpSide = 0;
                return;
            }
            if (pushTimer > 0f)
            {
                pushTimer -= Time.fixedDeltaTime;
                body.velocity = new Vector2(pushSide * jumpVelocity.x, body.velocity.y);
                return;
            }
            int side = TouchingWallSide();
            if (side != 0 && Input.GetAxisRaw("Horizontal") * side > 0f && body.velocity.y < -slideSpeed)
                body.velocity = new Vector2(body.velocity.x, -slideSpeed);
        }

        bool CanClimb() => InShaft && Time.timeScale > 0f && !player.IsDead && !player.ControlsLocked && !player.IsGrounded;

        int TouchingWallSide() => IsClimbWall(Vector2.left) ? -1 : IsClimbWall(Vector2.right) ? 1 : 0;

        bool IsClimbWall(Vector2 direction)
        {
            Bounds b = playerCollider.bounds;
            foreach (float h in new[] { 0f, b.extents.y * 0.5f, -b.extents.y * 0.5f })
                foreach (var hit in Physics2D.RaycastAll((Vector2)b.center + Vector2.up * h, direction, b.extents.x + wallCheckDistance))
                    if (System.Array.IndexOf(climbWalls, hit.collider) >= 0) return true;
            return false;
        }
    }
}
