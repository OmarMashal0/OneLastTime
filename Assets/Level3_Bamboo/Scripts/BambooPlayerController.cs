using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Level3Bamboo
{
    // Level 3 rules for the team's Ryu (Assets/_Core/Prefabs/Characters/Ryu.prefab).
    //
    // The team's PlayerMovement script does running, jumping and facing. This component adds what
    // Level 3 needs on top: health and sanity, taking damage, the katana attack (J), death, checkpoints
    // and respawning. It never moves Ryu itself; it only switches PlayerMovement off (canMove = false)
    // while Ryu is dead, mid-swing or the game is paused.
    //
    // The shared Animator has no attack or hurt animation, so those frames are shown here: after the
    // Animator has picked its sprite for this frame, LateUpdate swaps in the right attack or hurt sprite.
    // The frames come from Level 3 copies of the team's ATTACK 1, ATTACK 2 and HURT sheets.
    // Runs before the team's PlayerMovement (order 0), so canMove is already off on the same frame Ryu
    // dies, starts a swing or the game pauses - PlayerMovement never gets one extra frame of input.
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteRenderer))]
    [RequireComponent(typeof(Animator))]
    public class BambooPlayerController : MonoBehaviour
    {
        [Header("Team character")]
        [SerializeField] private PlayerMovement movement;

        [Header("Ground Check (Lab 2)")]
        [Tooltip("An invisible point at Ryu's feet (the groundFlag child of the team prefab).")]
        public Transform groundCheck;
        [Tooltip("How big the circle around the feet is.")]
        public float groundCheckRadius = 0.15f;
        [Tooltip("Which layers count as ground. Trigger areas live on Ignore Raycast, so they are not included.")]
        public LayerMask whatIsGround = 1;

        [Header("Katana attack")]
        [SerializeField] private float attackDuration = 0.5f;
        [Tooltip("Swings alternate between these two frame lists.")]
        [SerializeField] private Sprite[] firstSwingFrames = new Sprite[0];
        [SerializeField] private Sprite[] secondSwingFrames = new Sprite[0];
        [Tooltip("Frame number where the blade lands. Enemies are hit on that frame, once per swing.")]
        [SerializeField] private int strikeFrame = 2;
        [SerializeField] private float attackFrameSeconds = 0.07f;
        [Tooltip("Played once at the start of each swing (Lab 7 style random clip, no immediate repeat).")]
        public AudioClip[] swingSounds = new AudioClip[3];
        public float swingVolume = 0.35f;

        [Header("Hurt")]
        [SerializeField] private Sprite[] hurtFrames = new Sprite[0];
        [SerializeField] private float hurtPoseSeconds = 0.24f;
        public AudioSource hurtAudio;
        public AudioClip hurtClip;
        public AudioClip jumpSound;
        public AudioClip landSound;
        public AudioClip footstepSound;
        private float airTime;
        private float nextStep;
        public float damageInvulnerability = 0.9f;

        [Header("Death & Respawn")]
        [Tooltip("Seconds from death to respawn (the death animation plays, then the screen fades to black).")]
        [SerializeField] private float respawnDelay = 2.5f;
        [SerializeField] private float fallDeathY = -12f;
        public float respawnInvulnerability = 1.5f;

        [Header("Death fade")]
        [Tooltip("One full-screen black UI Image on its own top canvas. Faded to black on death, back in after respawn.")]
        public Image fadeOverlay;
        public float fadeSeconds = 0.5f;
        [Tooltip("On in the river scene: the scene starts black and fades in (the forest exit faded it out).")]
        public bool fadeInOnStart;
        public float sceneFadeSeconds = 1f;

        [Header("Vitals")]
        public int maxHealth = 100;
        private int baseMaxHealth;
        private OneLastTime.Player.PlayerAttack sharedAttack;
        private void ApplyUpgrades()
        {
            int oldMax = maxHealth;
            maxHealth = baseMaxHealth + OneLastTime.PlayerProgression.HealthBonus;
            if (!IsDead) Health = Mathf.Clamp(Health + maxHealth - oldMax, 1, maxHealth);
        }
        private void OnDestroy()
        {
            OneLastTime.PlayerProgression.Changed -= ApplyUpgrades;
            if (sharedAttack != null) sharedAttack.SwordStruck -= SendStrike;
        }
        public int maxSanity = 100;

        public int Health { get; private set; }
        public int Sanity { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsAttacking { get; private set; }
        // True while a cutscene (the tea rest stop) has taken control: no running, jumping or attacking.
        public bool ControlsLocked { get; private set; }
        // Ryu faces left by flipping his transform (team PlayerMovement), not SpriteRenderer.flipX.
        public bool FacingLeft => transform.lossyScale.x < 0f;
        public float Facing => FacingLeft ? -1f : 1f;
        public int SwordDamage => OneLastTime.PlayerProgression.SwordDamage(sharedAttack != null ? sharedAttack.BaseAttackDamage : 1);
        // Number of the latest swing (0, 1, 2...). Read by the project's shared editor test tool.
        public int LastAttackIndex { get; private set; } = -1;

        // Other scripts listen to these: checkpoints, enemies, quests, weather and wildlife reset on Respawned;
        // enemies, the vine rack and the rope check KatanaSwung (blade position, facing direction).
        public event System.Action Respawned;
        public event System.Action<Vector2, float> KatanaSwung;

        private static readonly int DieHash = Animator.StringToHash("die");
        private static readonly int RespawnHash = Animator.StringToHash("respawn");
        private static readonly int MoveSpeedHash = Animator.StringToHash("moveSpeed");

        private Rigidbody2D rb;
        private Collider2D body;
        private SpriteRenderer spriteRenderer;
        private Animator animator;
        private Color normalColor;

        // Checkpoints store a feet position; Ryu's pivot is his body centre, so respawn lifts him by this.
        private Vector3 spawnFeetPosition;
        private float feetOffset;

        private Sprite[] currentSwing;
        private bool swingLocksFeet;
        private float attackTimer;
        private float attackClock;
        private bool strikeSent;
        private bool useSecondSwing;
        private bool testAttackQueued;
        private int lastSwingSound = -1;
        private Coroutine deathSequence;
        private float protectedUntil;
        private float hurtFlashUntil;
        private float hurtPoseUntil;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            body = GetComponent<Collider2D>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            animator = GetComponent<Animator>();
            if (movement == null)
                movement = GetComponent<PlayerMovement>();
            var parry = GetComponent<OneLastTime.Player.PlayerParry>();
            if (parry != null) parry.KatanaAvailable = true;
            baseMaxHealth = maxHealth;
            maxHealth = baseMaxHealth + OneLastTime.PlayerProgression.HealthBonus;
            OneLastTime.PlayerProgression.Changed += ApplyUpgrades;
            normalColor = spriteRenderer.color;
            Health = maxHealth;
            Sanity = maxSanity;
        }

        // Start is called before the first frame update
        void Start()
        {
            sharedAttack = GetComponent<OneLastTime.Player.PlayerAttack>();
            if (sharedAttack != null) { sharedAttack.UnlockAttacks(); sharedAttack.SwordStruck += SendStrike; }
            feetOffset = Mathf.Max(0f, transform.position.y - body.bounds.min.y);
            spawnFeetPosition = transform.position + Vector3.down * feetOffset;
            UpdateGroundCheck();
            if (fadeInOnStart)
            {
                SetFade(1f);
                StartCoroutine(SceneFadeIn());
            }
        }

        // Update is called once per frame
        void Update()
        {
            movement.CombatActionLocked = IsDead || ControlsLocked || IsAttacking;
            if (Time.timeScale <= 0f)
            {
                movement.canMove = false;
                return;
            }

            if (IsDead)
            {
                UpdateMovementLock();
                return;
            }

            // Falling out of the level kills Ryu.
            if (transform.position.y < fallDeathY)
            {
                TriggerDeath();
                return;
            }

            UpdateGroundCheck();
            if (sharedAttack != null) IsAttacking = sharedAttack.IsAttacking;
            else UpdateAttack();
            // Shared PlayerMovement owns jump, landing and footstep sounds.

            bool attackPressed = testAttackQueued || OneLastTime.GameInput.Down(OneLastTime.GameInput.Action.Attack);
            testAttackQueued = false;
            if (sharedAttack == null && attackPressed && !IsAttacking && !ControlsLocked && !movement.IsDashing && !movement.IsParrying && !movement.IsHealing)
                StartAttack();

            UpdateMovementLock();
        }

        private void UpdateMovementSounds()
        {
            if (hurtAudio == null || ControlsLocked)
                return;

            if (!IsGrounded)
            {
                if (airTime == 0f && rb.velocity.y > 2f && jumpSound != null)
                    hurtAudio.PlayOneShot(jumpSound, 0.45f);
                airTime += Time.deltaTime;
                return;
            }

            if (airTime > 0.16f && landSound != null)
                hurtAudio.PlayOneShot(landSound, 0.35f);
            airTime = 0f;

            if (footstepSound == null || Mathf.Abs(rb.velocity.x) < 0.6f || Time.time < nextStep)
                return;
            nextStep = Time.time + (movement.IsSneaking ? 0.5f : 0.3f);
            hurtAudio.PlayOneShot(footstepSound, movement.IsSneaking ? 0.09f : 0.27f);
        }

        void FixedUpdate()
        {
            // Stand still while dead or while swinging on the ground.
            if (IsDead || IsAttacking && swingLocksFeet)
                rb.velocity = new Vector2(0f, rb.velocity.y);
            // A cutscene lock slows Ryu to a stop over a few frames instead of snapping him still.
            else if (ControlsLocked)
                rb.velocity = new Vector2(Mathf.MoveTowards(rb.velocity.x, 0f, 25f * Time.fixedDeltaTime), rb.velocity.y);
            UpdateGroundCheck();
        }

        // Runs after the Animator, so the attack and hurt sprites replace whatever it chose this frame.
        void LateUpdate()
        {
            if (hurtAudio != null)
            {
                if (Time.timeScale <= 0f) hurtAudio.Pause(); else hurtAudio.UnPause();
            }

            if (!IsDead)
            {
                if (sharedAttack == null && IsAttacking)
                    ShowFrame(currentSwing, attackClock / attackFrameSeconds);
                else if (Time.time < hurtPoseUntil)
                {
                    float progress = 1f - (hurtPoseUntil - Time.time) / hurtPoseSeconds;
                    ShowFrame(hurtFrames, progress * hurtFrames.Length);
                }
            }

            // Short red flash when hit.
            float flash = IsDead ? 0f : Mathf.Clamp01((hurtFlashUntil - Time.time) / 0.22f);
            spriteRenderer.color = Color.Lerp(normalColor, new Color(1f, 0.53f, 0.43f, normalColor.a), flash);
        }

        private void ShowFrame(Sprite[] frames, float frameNumber)
        {
            if (frames.Length == 0)
                return;
            int index = Mathf.Clamp(Mathf.FloorToInt(frameNumber), 0, frames.Length - 1);
            spriteRenderer.sprite = frames[index];
        }

        // ---------- Health, sanity and checkpoints ----------

        public bool TakeDamage(int amount, Component attacker = null)
        {
            var mover = GetComponent<PlayerMovement>();
            if (IsDead || amount <= 0 || Time.time < protectedUntil || (mover != null && mover.IsDashing))
                return false;

            if (attacker != null)
            {
                var parry = GetComponent<OneLastTime.Player.PlayerParry>();
                if (parry != null)
                {
                    amount = parry.ResolveHit(amount, attacker.transform.position, out bool perfect);
                    if (perfect) parry.Counter(attacker);
                    if (amount == 0) { protectedUntil = Time.time + damageInvulnerability; return true; }
                }
            }
            var healing = GetComponent<OneLastTime.Player.PlayerHealing>();
            if (healing != null) healing.Cancel();
            amount = OneLastTime.PlayerProgression.IncomingDamage(amount);
            int before = Health;
            Health = Mathf.Max(0, Health - amount);
            ShowDamageTaken(before - Health);
            protectedUntil = Time.time + damageInvulnerability;
            hurtFlashUntil = Time.time + 0.22f;
            hurtPoseUntil = Time.time + hurtPoseSeconds;
            // Shake the camera a little when Ryu is hurt.
            CameraFollow2D cameraFollow = FindObjectOfType<CameraFollow2D>();
            if (cameraFollow != null)
                cameraFollow.Shake(0.25f);
            if (hurtClip != null)
            {
                if (OneLastTime.Systems.AudioManager.Instance != null)
                    OneLastTime.Systems.AudioManager.Instance.PlaySFX(hurtClip, 0.6f);
                else if (hurtAudio != null)
                    hurtAudio.PlayOneShot(hurtClip, 0.6f * OneLastTime.UI.GameMenu.SfxVolume);
            }
            if (Health == 0)
                TriggerDeath();
            return true;
        }

        private void ShowDamageTaken(int amount)
        {
            var body = GetComponent<Collider2D>();
            Vector3 point = body != null
                ? new Vector3(body.bounds.center.x, body.bounds.max.y, transform.position.z)
                : transform.position + Vector3.up;
            OneLastTime.Effects.ActionFeedback.DamageNumber(point, amount, received: true);
        }

        public bool HealHalf()
        {
            if (IsDead || Health >= maxHealth) return false;
            Health = Mathf.Min(maxHealth, Health + Mathf.CeilToInt(maxHealth * 0.5f));
            return true;
        }

        public void SetSanity(int value)
        {
            Sanity = Mathf.Clamp(value, 0, maxSanity);
        }

        // Used by RiverProgress to bring health and sanity from the bamboo trail into the river scene.
        internal void RestoreCarriedVitals(int health, int sanity, int carriedMaxHealth, int carriedMaxSanity)
        {
            if (carriedMaxHealth > 0)
                baseMaxHealth = Mathf.Max(baseMaxHealth, carriedMaxHealth - OneLastTime.PlayerProgression.HealthBonus);
            maxHealth = baseMaxHealth + OneLastTime.PlayerProgression.HealthBonus;
            if (carriedMaxSanity > 0)
                maxSanity = carriedMaxSanity;
            Health = Mathf.Clamp(health, 1, maxHealth);
            SetSanity(sanity);
        }

        // Called by checkpoints with the feet position Ryu should respawn at.
        public void SetCheckpoint(Vector3 feetPosition)
        {
            spawnFeetPosition = feetPosition;
        }

        // ---------- Katana ----------

        private void StartAttack()
        {
            IsAttacking = true;
            swingLocksFeet = true;
            attackTimer = attackDuration;
            attackClock = 0f;
            strikeSent = false;
            currentSwing = useSecondSwing ? secondSwingFrames : firstSwingFrames;
            useSecondSwing = !useSecondSwing;
            LastAttackIndex++;
            PlaySwingSound();
            if (swingLocksFeet)
                rb.velocity = new Vector2(0f, rb.velocity.y);
        }

        // Lab 7's PlayRandomSFX idea: pick a random clip, but never the same one twice in a row.
        private void PlaySwingSound()
        {
            if (OneLastTime.Systems.AudioManager.Instance != null)
            {
                OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordSwing);
                return;
            }
            if (hurtAudio == null || swingSounds.Length == 0)
                return;
            int index = Random.Range(0, swingSounds.Length);
            if (index == lastSwingSound && swingSounds.Length > 1)
                index = (index + 1) % swingSounds.Length;
            lastSwingSound = index;
            if (swingSounds[index] != null)
                hurtAudio.PlayOneShot(swingSounds[index], swingVolume);
        }

        private void UpdateAttack()
        {
            if (!IsAttacking)
                return;

            attackTimer -= Time.deltaTime * OneLastTime.PlayerProgression.AttackSpeedMultiplier;
            attackClock += Time.deltaTime * OneLastTime.PlayerProgression.AttackSpeedMultiplier;
            if (!strikeSent && attackClock >= strikeFrame * attackFrameSeconds)
                SendStrike();

            if (attackTimer <= 0f)
            {
                if (!strikeSent)
                    SendStrike();
                IsAttacking = false;
                swingLocksFeet = false;
            }
        }

        // Tells listeners (enemies, vine rack, rope) that the blade has landed, exactly once per swing.
        private void SendStrike()
        {
            strikeSent = true;
            KatanaSwung?.Invoke(body.bounds.center, Facing);
        }

        // Called by TeaRestConversation: true at the start of the conversation, false at the end.
        public void LockControls(bool locked)
        {
            ControlsLocked = locked;
            if (locked)
                testAttackQueued = false;
            UpdateMovementLock();
        }

        // ---------- Death and respawn ----------

        public void TriggerDeath()
        {
            if (IsDead)
                return;

            IsDead = true;
            if (sharedAttack != null) sharedAttack.CancelAttack();
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.Death);
            ShowDamageTaken(Health);
            Health = 0;
            IsAttacking = false;
            swingLocksFeet = false;
            hurtPoseUntil = 0f;
            rb.velocity = new Vector2(0f, rb.velocity.y);
            UpdateMovementLock();

            animator.ResetTrigger(RespawnHash);
            animator.SetFloat(MoveSpeedHash, 0f);
            animator.SetTrigger(DieHash);
            deathSequence = StartCoroutine(DeathSequence());
        }

        // Death -> death animation -> fade to black -> respawn at the checkpoint while the screen is black
        // (every encounter resets on the Respawned event) -> fade back in -> controls back.
        // Time.deltaTime and WaitForSeconds stop while the game is paused, so the fade pauses too.
        private IEnumerator DeathSequence()
        {
            yield return new WaitForSeconds(Mathf.Max(0f, respawnDelay - fadeSeconds));
            yield return Fade(0f, 1f, fadeSeconds);
            if (IsDead)              // the editor test tool may already have called Respawn()
                Respawn();
            LockControls(true);      // stay still until the screen is clear again
            yield return Fade(1f, 0f, fadeSeconds);
            LockControls(false);
            deathSequence = null;
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            for (float time = 0f; time < seconds; time += Mathf.Min(Time.deltaTime, 0.05f))   // a slow loading frame must not skip the fade
            {
                SetFade(Mathf.Lerp(from, to, time / seconds));
                yield return null;
            }
            SetFade(to);
        }

        // Arriving from the forest: start black (before the first frame is drawn) and fade in,
        // with Ryu standing still until the screen is clear.
        private IEnumerator SceneFadeIn()
        {
            LockControls(true);
            yield return Fade(1f, 0f, sceneFadeSeconds);
            LockControls(false);
        }

        // 0 = clear, 1 = black. Also used by BambooRiverExit to fade out before loading the river.
        public void SetFade(float alpha)
        {
            if (fadeOverlay == null)
                return;
            fadeOverlay.color = new Color(0f, 0f, 0f, alpha);
            fadeOverlay.enabled = alpha > 0f;
        }

        // If Ryu is switched off mid-fade (scene change), never leave the screen black.
        private void OnDisable()
        {
            if (deathSequence == null)
                return;
            StopCoroutine(deathSequence);
            deathSequence = null;
            SetFade(0f);
        }

        public void Respawn()
        {
            IsDead = false;
            airTime = 0f;
            nextStep = 0f;
            ControlsLocked = false;
            IsAttacking = false;
            swingLocksFeet = false;
            Health = maxHealth;
            protectedUntil = Time.time + respawnInvulnerability;
            hurtFlashUntil = 0f;
            hurtPoseUntil = 0f;
            testAttackQueued = false;
            if (hurtAudio != null)
                hurtAudio.Stop();

            Vector3 standing = spawnFeetPosition + Vector3.up * feetOffset;
            rb.position = standing;
            transform.position = standing;
            rb.velocity = Vector2.zero;

            animator.ResetTrigger(DieHash);
            animator.SetTrigger(RespawnHash);
            UpdateMovementLock();
            UpdateGroundCheck();
            Respawned?.Invoke();
        }

        // Receiver for the event at the end of the team's ryu_death clip. Level 3 uses respawnDelay
        // instead, so nothing happens here (the method must exist or Unity logs an error).
        public void OnDeathAnimationComplete()
        {
        }

        // ---------- Helpers ----------

        private void UpdateMovementLock()
        {
            movement.canMove = !IsDead && !ControlsLocked && !(IsAttacking && swingLocksFeet);
        }

        // Lab 2 ground check: is the small circle at Ryu's feet touching the ground layer?
        // While he is still moving upward from a jump he does not count as grounded.
        private void UpdateGroundCheck()
        {
            if (rb.velocity.y > 0.15f)
                IsGrounded = false;
            else
                IsGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, whatIsGround);
        }

        // ---------- Test hooks ----------
        // The project's shared editor test tool (McpLocalBridge) calls these. Only SimulateAttack does
        // anything; the team's PlayerMovement reads the keyboard directly, so move/jump cannot be simulated.

        public void SimulateAttack()
        {
            testAttackQueued = true;
        }

        public void SetSimulatedHorizontal(float horizontal)
        {
        }

        public void SimulateJump()
        {
        }

        public void ClearSimulatedInput()
        {
            testAttackQueued = false;
        }
    }
}
