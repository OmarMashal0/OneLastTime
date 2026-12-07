using System.Collections;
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
        public float CurrentPhaseMaxHealth => MaxHealth * (Phase == 1 ? .5f : .25f);
        public int katanaSlashDamage => Mathf.CeilToInt(CurrentPhaseMaxHealth * .75f);
        public bool CanReceiveKatanaSlash => !IntroHeld && !specialSlashing && !IsDead && !player.IsDead;

        [Header("Duel Settings")]
        public int health = 800;
        public int playerDuelHealth = 100;
        public int attackDamage = 25;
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

        public float PhaseSpeed => Phase == 3 ? 1.3f : 1f;
        public int MeleeDamage => Phase == 3 ? Mathf.CeilToInt(attackDamage * 1.4f) : attackDamage;
        public int HeavyMeleeDamage => Mathf.CeilToInt(MeleeDamage * 1.6f);
        private float AttackPlaybackSpeed => 1.5f * (Phase == 3 ? 1.15f : 1f);
        public override float WindUp => (attackIndex == 3 ? .55f : attackIndex == 4 ? .42f : Mathf.Min(windUp, .34f)) * (Phase == 3 ? .85f : 1f);
        public override float Recovery => (attackIndex == 3 ? Mathf.Max(.55f, recovery) :
            attackIndex == 5 ? Mathf.Max(.35f, recovery * .75f) : recovery * .7f) * (Phase == 3 ? .85f : 1f);
        private float armorPingUntil;
        public bool BreathingRoom => attackIndex == 3 && StateMachine.CurrentEnemyState == AttackState;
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
        private bool specialSlashing;
        private int attackIndex = -1;
        [SerializeField] private AnimationClip[] attackClips;
        private readonly string[] attackPoses = { "Attack 1", "Attack 2", "Attack 3", "Strong Attack", "Dash Attack", "Throw" };
        private readonly float[] attackLengths = { .6f, .65f, .65f, .8f, .65f, .6f };
        private bool finishing;
        private Vector3 deathPoint;
        public int AttackPattern => attackIndex;
        private int phase = 1;
        public int Phase => phase;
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
            if (StateMachine.CurrentEnemyState == AttackState) StopWalking();
        }

        private void ResetDuel()
        {
            MaxHealth = health;
            CurrentHealth = health;
            PlayerHealthRemaining = playerDuelHealth;
            RB.position = spawn;
            RB.velocity = Vector2.zero;
            RB.constraints = useBossRules || fightIntro != null ? RigidbodyConstraints2D.FreezeRotation :
                RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
            nextAttack = 0f;
            hurtUntil = 0f;
            nextPursuitJump = Time.time + 0.65f;
            pursuitJumping = false;
            attackIndex = -1;
            phase = 1;
            shield.SetFinalPhase(false);
            armorPingUntil = 0;
            playerDied = false;
            CloseHitbox();
            shield.ResetShield();
            StateMachine.Initialize(fightIntro != null && !useBossRules ? IdleState : (EnemyState)shieldedState);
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
            int nextPattern = (attackIndex + 1) % attackPoses.Length;
            Bounds targetBounds = playerCollider.bounds;
            float surfaceGap = Mathf.Max(0, gap - bounds.extents.x - targetBounds.extents.x);
            float engageRange = nextPattern == 5 ? 10f : Mathf.Max(.15f, Mathf.Min(attackRange, swordReach - bounds.extents.x));
            bool verticalContact = targetBounds.min.y <= bounds.max.y + .25f && targetBounds.max.y >= bounds.min.y - .25f;
            bool playerInReach = surfaceGap <= engageRange && verticalContact;
            if (playerInReach && Time.time >= nextAttack)
            {
                StateMachine.ChangeState(AttackState);
                return;
            }

            float direction = IsFacingRight ? 1f : -1f;
            var frontFoot = new Vector2(bounds.center.x + direction * (bounds.extents.x + 0.18f), bounds.min.y + 0.3f);
            bool hasGroundAhead = Physics2D.Raycast(frontFoot, Vector2.down, 0.7f, ground);
            float pursuitSpeed = (useBossRules && gap < 4f ? moveSpeed * 0.55f : moveSpeed) * PhaseSpeed;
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
            attackIndex = (attackIndex + 1) % attackPoses.Length;
            // Different clips retain a readable windup before their active frames.
            animator.Play(attackPoses[attackIndex], 0, 0.12f);
            animator.Update(0f);
            animator.speed = 0f;
            float length = attackClips != null && attackIndex < attackClips.Length && attackClips[attackIndex] != null ? attackClips[attackIndex].length * .88f : attackLengths[attackIndex];
            return length / AttackPlaybackSpeed;
        }

        public override void ReleaseAttack()
        {
            animator.speed = AttackPlaybackSpeed;
            StopWalking();
            if (attackIndex == 5) StartCoroutine(ThrowBlade());
            hitTime = Time.time + (attackIndex == 3 ? .22f : .10f) / AttackPlaybackSpeed;
            swordActive = true;
            AudioManager.Play(Sfx.SwordSwing, 0.8f);
        }

        public override void CheckHit()
        {
            if (!swordActive || hitThisSwing || player.IsDead || attackIndex == 5 || Time.time < hitTime)
                return;

            float direction = IsFacingRight ? 1f : -1f;
            float reach = attackIndex == 3 ? swordReach * 1.4f : swordReach;
            Vector3 swordCenter = bodyCollider.bounds.center + Vector3.right * direction * reach * 0.5f;
            var strike = new Bounds(swordCenter, new Vector3(reach, Mathf.Max(2.2f, bodyCollider.bounds.size.y + .5f), 1f));
            if (!strike.Intersects(playerCollider.bounds))
                return;

            hitThisSwing = true;
            ApplyEncounterDamage(attackIndex == 3 ? HeavyMeleeDamage : MeleeDamage, swordCenter);
        }

        public void ApplyEncounterDamage(int damage, Vector3 hitPoint)
        {
            if (player.IsDead || IsDead || damage <= 0)
                return;

            AudioManager.Play(Sfx.SwordHit);
            player.TakeCombatHit(damage, hitPoint, this);
            PlayerHealthRemaining = player.CurrentHealth;
        }

        public override void CloseHitbox()
        {
            if (swordActive && (useBossRules || attackIndex == 4))
                StopWalking();
            swordActive = false;
        }

        public override void FinishRecovery()
        {
            nextAttack = Time.time + attackCooldown * (Phase == 3 ? .7f : Phase == 2 ? .9f : 1f);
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
                shield.DeflectSword();
                if (Time.time >= armorPingUntil)
                {
                    armorPingUntil = Time.time + .15f;
                    var point = bodyCollider.ClosestPoint(playerCollider.bounds.center);
                    OneLastTime.Effects.ActionFeedback.Burst(point, new Color(1f, .8f, .5f), 7);
                    OneLastTime.Effects.ActionFeedback.HitFlash(sprite, .06f);
                    AudioManager.Play(Sfx.SwordHit, .45f);
                }
            }
            else ApplyExposedDamage(amount, false, false);
        }

        public bool InKatanaSlashRange => bodyCollider != null && playerCollider != null && bodyCollider.Distance(playerCollider).distance <= 1.15f;

        public bool TryKatanaSlash()
        {
            var movement = player.GetComponent<PlayerMovement>();
            var attack = player.GetComponent<PlayerAttack>();
            if (!CanReceiveKatanaSlash || movement == null || attack == null ||
                !movement.canMove || movement.CombatActionLocked || movement.IsDashing || movement.IsHealing || movement.IsParrying || attack.IsAttacking)
                return false;
            StartCoroutine(SpecialSlash(movement, attack));
            return true;
        }

        private IEnumerator SpecialSlash(PlayerMovement movement, PlayerAttack attack)
        {
            specialSlashing = true;
            movement.CombatActionLocked = true;
            var pose = player.GetComponent<Animator>();
            bool restoreAnimator = pose != null && pose.enabled;
            if (pose != null) pose.enabled = false;
            var scale = player.transform.localScale;
            scale.x = Mathf.Abs(scale.x) * Mathf.Sign(transform.position.x - player.transform.position.x);
            player.transform.localScale = scale;
            try
            {
                var dashSlash = player.GetComponent<YamiDashSlash>();
                bool charged = false;
                if (dashSlash == null) yield break;
                yield return dashSlash.Charge(this, ready => charged = ready);
                if (!charged || player.IsDead || IsDead) yield break;
                System.Action strike = () =>
                {
                    if (IsDead || player.IsDead || !InKatanaSlashRange) return;
                    if (shield.IsBroken) DealRoundDamage(false);
                    else DeflectHeavySlash();
                };
                if (dashSlash != null) yield return dashSlash.Play(this, strike);
                else yield return attack.PlayCounterSlash(strike);
            }
            finally
            {
                movement.CombatActionLocked = false;
                if (pose != null && restoreAnimator) pose.enabled = true;
                specialSlashing = false;
            }
        }

        public void PerfectParried()
        {
            if (IsDead || IntroHeld || specialSlashing) return;
            hitThisSwing = true;
            CloseHitbox();
            StopWalking();
            if (shield.IsBroken) DealRoundDamage(true);
            else
            {
                shield.ApplyDamage(shield.Durability);
                var recoil = GetComponent<YamiShurikenReaction>();
                if (recoil != null) recoil.Play();
            }
        }

        private void DealRoundDamage(bool critical)
        {
            if (IsDead || !shield.IsBroken) return;
            ApplyExposedDamage(katanaSlashDamage, true, critical);
        }

        private void ApplyExposedDamage(float amount, bool heavy, bool critical)
        {
            var point = bodyCollider.bounds.center;
            float threshold = Phase == 1 ? MaxHealth * .5f : Phase == 2 ? MaxHealth * .25f : 0f;
            // A large hit cannot skip the next armor phase.
            amount = Mathf.Min(CurrentHealth - threshold, amount);
            if (amount <= 0) return;
            base.Damage(amount);
            OneLastTime.Effects.ActionFeedback.DamageNumber(point, Mathf.CeilToInt(amount), heavy: heavy, critical: critical);
            OneLastTime.Effects.ActionFeedback.Burst(point, new Color(1f, .85f, .5f), heavy ? 15 : 5);
            AudioManager.Play(Sfx.SwordHit);
            if (heavy)
            {
                OneLastTime.Effects.ActionFeedback.SwordHit(point, true);
                if (fightIntro != null) fightIntro.FocusDashImpact();
                if (!IsDead)
                {
                    CloseHitbox();
                    StateMachine.ChangeState(hurtState);
                    var reaction = GetComponent<YamiShurikenReaction>();
                    if (reaction != null) reaction.PlayHeavy(Mathf.Sign(point.x - playerCollider.bounds.center.x));
                }
            }
            if (!heavy && !IsDead)
                OneLastTime.Effects.ActionFeedback.HitFlash(sprite, .08f);
            if (!IsDead && phase < 3 && CurrentHealth <= threshold)
            {
                phase++;
                shield.SetFinalPhase(phase == 3);
                shield.ResetShield();
                StateMachine.ChangeState(hurtState);
            }
        }

        private void DeflectHeavySlash()
        {
            CloseHitbox();
            StopWalking();
            FacePlayer();
            shield.DeflectSword();
            StateMachine.ChangeState(hurtState);
            animator.Play("Attack 2", 0, .18f);
            var point = playerCollider.bounds.center;
            OneLastTime.Effects.ActionFeedback.Ring(point, new Color(1f, .8f, .45f), 1.6f);
            OneLastTime.Effects.ActionFeedback.Burst(point, new Color(1f, .9f, .65f), 18);
            OneLastTime.Effects.ActionFeedback.Popup(point + Vector3.up, "DEFLECTED", new Color(1f, .8f, .5f));
            OneLastTime.Effects.ActionFeedback.SlowMotion(.25f, .15f);
            AudioManager.Play(Sfx.SwordHit);
        }

        private IEnumerator ThrowBlade()
        {
            var supply = shield.GetComponent<YamiBombThrow>();
            if (supply == null || supply.shurikenSprite == null) yield break;
            var blade = new GameObject("Yami Thrown Blade").AddComponent<SpriteRenderer>();
            blade.sprite = supply.shurikenSprite;
            blade.sharedMaterial = sprite.sharedMaterial;
            blade.sortingLayerID = sprite.sortingLayerID;
            blade.sortingOrder = sprite.sortingOrder + 2;
            blade.transform.position = bodyCollider.bounds.center;
            blade.transform.localScale = Vector3.one * (.6f / blade.sprite.bounds.size.x);
            Vector2 direction = ((Vector2)playerCollider.bounds.center - (Vector2)blade.transform.position).normalized;
            for (float t = 0; t < 1.6f && !IsDead && !player.IsDead; t += Time.deltaTime)
            {
                if (Time.timeScale <= 0 || OneLastTime.GameInput.Blocked) { yield return null; continue; }
                blade.transform.position += (Vector3)(direction * 8f * Time.deltaTime);
                blade.transform.Rotate(0, 0, 600f * Time.deltaTime);
                if (Vector2.Distance(playerCollider.ClosestPoint(blade.transform.position), blade.transform.position) < .3f)
                {
                    ApplyEncounterDamage(MeleeDamage, blade.transform.position);
                    break;
                }
                yield return null;
            }
            if (blade != null) Destroy(blade.gameObject);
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

        private IEnumerator DeathPresentation()
        {
            var point = deathPoint;
            OneLastTime.Effects.ActionFeedback.Burst(point, new Color(1f, .8f, .42f), 24);
            OneLastTime.Effects.ActionFeedback.Ring(point, new Color(1f, .9f, .65f), 3f);
            OneLastTime.Effects.ActionFeedback.Popup(point + Vector3.up * 2, "FINAL CUT", new Color(1f, .9f, .65f));
            OneLastTime.Effects.ActionFeedback.SlowMotion(.7f, .12f);
            yield return OneLastTime.UI.GameMenu.WaitGameplayRealtime(.8f);
            animator.speed = 1.3f;
            yield return OneLastTime.UI.GameMenu.WaitGameplayRealtime(.8f);
            OneLastTime.Effects.ActionFeedback.Popup(point + Vector3.up * 2, "YAMI DEFEATED", new Color(1f, .88f, .45f));
            OnDefeated.Invoke();
        }

        internal void PlayDeath()
        {
            CloseHitbox();
            StopWalking();
            animator.speed = 1f;
            animator.SetTrigger("Die");
            deathPoint = bodyCollider.bounds.center;
            bodyCollider.enabled = false;
            RB.simulated = false;
            if (!finishing) { finishing = true; StartCoroutine(DeathPresentation()); }
        }
    }
}
