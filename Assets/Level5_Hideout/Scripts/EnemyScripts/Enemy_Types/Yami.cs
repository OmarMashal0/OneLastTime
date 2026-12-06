using OneLastTime.Player;
using OneLastTime.Systems;
using UnityEngine;

namespace Level5Hideout.Enemies
{
    public class Yami : Enemy, OneLastTime.Combat.IDamageable
    {
        [Header("Scene References")]
        public UnityEngine.Events.UnityEvent OnDefeated = new UnityEngine.Events.UnityEvent();
        public PlayerHealth player;
        public LayerMask ground;
        public YamiShield shield;
        public bool useBossRules;
        [SerializeField] private YamiFightIntro fightIntro;
        [SerializeField] private AudioClip bossMusic;
        [SerializeField, Min(0f)] private float bossMusicStartSeconds;
        [Min(1)] public int katanaSlashDamage = 8;
        public bool CanReceiveKatanaSlash => !IntroHeld && useBossRules && shield.IsBroken && !IsDead && !player.IsDead;

        [Header("Duel Settings")]
        public int health = 240;
        public int playerDuelHealth = 100;
        public int attackDamage = 35;
        public float detectionRange = 18f;
        public float attackRange = 1.7f;
        public float swordReach = 2.05f;
        public float moveSpeed = 10.5f;
        public float windUp = 0.46f;
        public float recovery = 0.42f;
        public float attackCooldown = 0.26f;
        public float hurtTime = 0.17f;
        [Min(0.1f)] public float pursuitJumpSpeed = 8f;
        [Min(0.1f)] public float pursuitJumpCooldown = 3.5f;

        public override float WindUp => windUp;
        public override float Recovery => recovery;
        public int PlayerHealthRemaining { get; private set; }
        public bool IsDead => CurrentHealth <= 0f;
        public bool IntroHeld { get; private set; }

        private Animator animator;
        private SpriteRenderer sprite;
        private CapsuleCollider2D bodyCollider;
        private Collider2D playerCollider;
        private Vector2 spawn;
        private float nextAttack;
        private float hurtUntil;
        private float hitTime;
        private bool swordActive;
        private bool hitThisSwing;
        private bool playerDied;
        private bool bossMusicStarted;
        private float introBodySpeed;
        private float introShieldSpeed;
        private bool pursuitJumping;
        private float nextPursuitJump;
        private YamiShieldedState shieldedState;
        private YamiHurtState hurtState;
        private YamiDeathState deathState;

        private void Start()
        {
            RB = GetComponent<Rigidbody2D>();
            animator = GetComponent<Animator>();
            sprite = GetComponent<SpriteRenderer>();
            bodyCollider = GetComponent<CapsuleCollider2D>();
            playerCollider = player.GetComponent<Collider2D>();
            spawn = RB.position;

            StateMachine = new EnemyStateMachine();
            IdleState = new EnemyIdleState(this, StateMachine);
            ChaseState = new EnemyChaseState(this, StateMachine);
            AttackState = new EnemyAttackState(this, StateMachine);
            shieldedState = new YamiShieldedState(this, StateMachine);
            hurtState = new YamiHurtState(this, StateMachine);
            deathState = new YamiDeathState(this, StateMachine);
            ResetDuel();

            if (fightIntro && fightIntro.isActiveAndEnabled)
                HoldForIntro();
            else
                StartBossMusic();
        }

        private void HoldForIntro()
        {
            IntroHeld = true;
            introBodySpeed = animator.speed;
            introShieldSpeed = shield.animationController.speed;
            animator.Update(0f);
            shield.animationController.Update(0f);
            animator.speed = 0f;
            shield.animationController.speed = 0f;
        }

        internal void ReleaseIntroHold()
        {
            if (!IntroHeld) return;
            IntroHeld = false;
            animator.speed = introBodySpeed;
            shield.animationController.speed = introShieldSpeed;
        }

        private void StartBossMusic()
        {
            if (!bossMusicStarted && bossMusic != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayMusic(bossMusic, bossMusicStartSeconds);
                bossMusicStarted = true;
            }
        }

        private void OnDestroy()
        {
            StopBossMusic();
        }

        private void StopBossMusic()
        {
            if (!bossMusicStarted)
                return;

            bossMusicStarted = false;
            if (AudioManager.Instance != null)
                AudioManager.Instance.StopMusic();
        }

        private void FixedUpdate()
        {
            if (IntroHeld || CurrentHealth <= 0f)
                return;

            StartBossMusic();

            if (player.IsDead)
            {
                if (!playerDied && StateMachine.CurrentEnemyState != shieldedState)
                    StateMachine.ChangeState(IdleState);
                playerDied = true;
                return;
            }

            if (playerDied)
                ResetDuel();

            if (useBossRules && !shield.CanTakeBomb && StateMachine.CurrentEnemyState != shieldedState)
            {
                pursuitJumping = false;
                StateMachine.ChangeState(shieldedState);
            }

            StateMachine.CurrentEnemyState.PhysicsUpdate();
        }

        private void ResetDuel()
        {
            MaxHealth = health;
            CurrentHealth = health;
            PlayerHealthRemaining = playerDuelHealth;
            RB.position = spawn;
            RB.velocity = Vector2.zero;
            RB.constraints = useBossRules ? RigidbodyConstraints2D.FreezeRotation :
                RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
            nextAttack = 0f;
            hurtUntil = 0f;
            nextPursuitJump = Time.time + 0.65f;
            pursuitJumping = false;
            playerDied = false;
            CloseHitbox();
            shield.ResetShield();
            StateMachine.Initialize(shieldedState);
        }

        internal void CheckShield()
        {
            if (useBossRules ? !shield.CanTakeBomb : !shield.IsBroken)
                return;
            RB.constraints = RigidbodyConstraints2D.FreezeRotation;
            nextAttack = Time.time + attackCooldown;
            StateMachine.ChangeState(IdleState);
        }

        public override void CheckEntry()
        {
            if (DistanceToPlayer() <= detectionRange)
                StateMachine.ChangeState(ChaseState);
        }

        public override void DecideMovement()
        {
            if (DistanceToPlayer() > detectionRange + 3f)
            {
                StateMachine.ChangeState(IdleState);
                return;
            }

            var bounds = bodyCollider.bounds;
            Vector2 offset = playerCollider.bounds.center - bounds.center;
            float gap = Mathf.Abs(offset.x);
            if (useBossRules && UpdatePursuitJump(bounds, offset, gap))
                return;

            FacePlayer();
            bool playerInReach = gap <= attackRange && Mathf.Abs(offset.y) < 1.4f;
            if (playerInReach && Time.time >= nextAttack)
            {
                StateMachine.ChangeState(AttackState);
                return;
            }

            float direction = IsFacingRight ? 1f : -1f;
            var frontFoot = new Vector2(bounds.center.x + direction * (bounds.extents.x + 0.18f), bounds.min.y + 0.3f);
            bool hasGroundAhead = Physics2D.Raycast(frontFoot, Vector2.down, 0.7f, ground);
            float pursuitSpeed = useBossRules && gap < 4f ? moveSpeed * 0.55f : moveSpeed;
            float stoppingRange = useBossRules ? attackRange - 0.12f : attackRange;
            float speed = !hasGroundAhead || gap <= stoppingRange ? 0f :
                direction * Mathf.Min(pursuitSpeed, (gap - stoppingRange) / Time.fixedDeltaTime);
            if (fightIntro && Mathf.Abs(speed) > Mathf.Abs(RB.velocity.x))
            {
                // Build into the first stride while preserving the close-range stopping cap.
                float currentSpeed = Mathf.Max(0f, RB.velocity.x * direction);
                speed = direction * Mathf.MoveTowards(currentSpeed, Mathf.Abs(speed), 58f * Time.fixedDeltaTime);
            }

            MoveEnemy(new Vector2(speed, RB.velocity.y));
            animator.SetBool("Moving", Mathf.Abs(speed) > 0.12f);
        }

        private bool UpdatePursuitJump(Bounds bounds, Vector2 offset, float gap)
        {
            bool onGround = RB.velocity.y <= 0.05f &&
                Physics2D.Raycast(new Vector2(bounds.center.x, bounds.min.y + 0.15f), Vector2.down, 0.32f, ground);
            if (pursuitJumping)
            {
                if (!onGround)
                    return true;

                pursuitJumping = false;
                PlayIdlePose();
            }

            bool canCloseGap = gap >= 5f && gap <= 9f && offset.y > -0.6f;
            bool playerAbove = gap <= 7f && offset.y > 1.4f;
            if (!onGround || Time.time < nextPursuitJump || (!canCloseGap && !playerAbove))
                return false;

            FacePlayer();
            float speed = Mathf.Sign(offset.x) * Mathf.Min(moveSpeed * 0.8f, Mathf.Max(0f, gap - attackRange) * 1.55f);
            if (!Physics2D.Raycast(new Vector2(bounds.center.x + speed * 0.55f, bounds.min.y + 0.2f),
                    Vector2.down, 0.55f, ground))
                return false;

            pursuitJumping = true;
            nextPursuitJump = Time.time + pursuitJumpCooldown;
            animator.SetBool("Moving", false);
            animator.Play("Jump", 0, 0f);
            MoveEnemy(new Vector2(speed, pursuitJumpSpeed));
            return true;
        }

        private float DistanceToPlayer()
        {
            return Vector2.Distance(playerCollider.bounds.center, bodyCollider.bounds.center);
        }

        public override void FacePlayer()
        {
            CheckForLeftOrRightFacing(playerCollider.bounds.center - bodyCollider.bounds.center);
        }

        public override void CheckForLeftOrRightFacing(Vector2 direction)
        {
            if (direction.x == 0f)
                return;
            IsFacingRight = direction.x > 0f;
            sprite.flipX = !IsFacingRight;
        }

        public override void StopWalking()
        {
            RB.velocity = new Vector2(0f, RB.velocity.y);
            animator.SetBool("Moving", false);
        }

        public override void PlayIdlePose()
        {
            animator.speed = 1f;
            animator.Play("Idle", 0, 0f);
        }

        public override void PlayChasePose()
        {
            if (fightIntro)
            {
                AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
                if (current.IsName("Idle") || current.IsName("Run"))
                {
                    animator.speed = 1f;
                    return;
                }
            }
            PlayIdlePose();
        }

        public override float PrepareAttack()
        {
            FacePlayer();
            StopWalking();
            hitThisSwing = false;
            CloseHitbox();
            // Hold an early pose to telegraph the strike before the sword moves.
            animator.Play("Attack 1", 0, 0.20f);
            animator.Update(0f);
            animator.speed = 0f;
            return 0.45f;
        }

        public override void ReleaseAttack()
        {
            animator.speed = 1f;
            if (useBossRules)
            {
                float direction = IsFacingRight ? 1f : -1f;
                Bounds body = bodyCollider.bounds;
                Bounds target = playerCollider.bounds;
                float clearance = (target.center.x - body.center.x) * direction
                    - body.extents.x - target.extents.x - 0.15f;
                float speed = Mathf.Min(moveSpeed * 0.55f, Mathf.Max(0f, clearance) / 0.225f);
                RB.velocity = new Vector2(direction * speed, RB.velocity.y);
            }
            hitTime = Time.time + 0.10f;
            swordActive = true;
            AudioManager.Play(Sfx.SwordSwing, 0.8f);
        }

        public override void CheckHit()
        {
            if (!swordActive || hitThisSwing || player.IsDead || Time.time < hitTime)
                return;

            float direction = IsFacingRight ? 1f : -1f;
            Vector3 swordCenter = bodyCollider.bounds.center + Vector3.right * direction * swordReach * 0.5f;
            var strike = new Bounds(swordCenter, new Vector3(swordReach, 1.6f, 1f));
            if (!strike.Intersects(playerCollider.bounds))
                return;

            hitThisSwing = true;
            ApplyEncounterDamage(attackDamage, swordCenter);
        }

        public void ApplyEncounterDamage(int damage, Vector3 hitPoint)
        {
            if (player.IsDead || IsDead || damage <= 0)
                return;

            AudioManager.Play(Sfx.SwordHit);
            // Core Ryu only exposes a fatal-hit API. This duel owns the damage counter.
            PlayerHealthRemaining = Mathf.Max(0, PlayerHealthRemaining - damage);
            if (PlayerHealthRemaining == 0)
                player.TakeFatalHit(hitPoint);
        }

        public override void CloseHitbox()
        {
            if (swordActive && useBossRules)
                StopWalking();
            swordActive = false;
        }

        public override void FinishRecovery()
        {
            nextAttack = Time.time + attackCooldown;
        }

        public void TakeDamage(int amount)
        {
            Damage(amount);
        }

        public override void Damage(float amount)
        {
            if (CurrentHealth <= 0f || amount <= 0f)
                return;

            if (!shield.IsBroken)
            {
                if (useBossRules)
                    shield.ApplyDamage(amount);
                else
                    shield.DeflectSword();
                return;
            }

            if (useBossRules)
                return;

            base.Damage(amount);
            if (CurrentHealth <= 0f)
                return;

            StateMachine.ChangeState(hurtState);
        }

        public bool TryKatanaSlash()
        {
            if (!CanReceiveKatanaSlash || DistanceToPlayer() > swordReach)
                return false;

            AudioManager.Play(Sfx.SwordSwing);
            AudioManager.Play(Sfx.SwordHit);
            base.Damage(katanaSlashDamage);
            if (!IsDead)
            {
                shield.ResetShield();
                StateMachine.ChangeState(hurtState);
            }
            return true;
        }

        internal void BeginHurt()
        {
            StopWalking();
            animator.speed = 1f;
            animator.Play("Hurt", 0, 0f);
            hurtUntil = Time.time + hurtTime;
            nextAttack = hurtUntil + attackCooldown;
        }

        internal void CheckHurt()
        {
            if (Time.time >= hurtUntil)
                StateMachine.ChangeState(useBossRules ? (EnemyState)shieldedState : ChaseState);
        }

        public override void Die()
        {
            StopBossMusic();
            StateMachine.ChangeState(deathState);
        }

        internal void PlayDeath()
        {
            CloseHitbox();
            StopWalking();
            animator.speed = 1f;
            animator.SetTrigger("Die");
            bodyCollider.enabled = false;
            RB.simulated = false;
            OnDefeated.Invoke();
        }
    }
}
