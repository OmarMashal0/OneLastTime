using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using OneLastTime.Combat;
using OneLastTime.Interaction;
using OneLastTime.Systems;
using OneLastTime.Effects;

namespace OneLastTime.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer), typeof(PlayerMovement))]
    public class PlayerAttack : MonoBehaviour
    {
        [Header("State")]
        [SerializeField] private bool attacksUnlocked = false;

        [Header("Animation Frames")]
        [SerializeField] private Sprite[] attack1Frames;
        [SerializeField] private Sprite[] attack2Frames;
        [SerializeField] private Sprite[] attack3Frames;
        [SerializeField] private Sprite[] airAttackFrames;
        [SerializeField] private MuseumWallCuts wallCuts;

        [Header("Timing")]
        [SerializeField] private float frameDuration = 0.065f;
        [SerializeField] private float comboResetDuration = 0.45f;

        [Header("Hit Detection")]
        [SerializeField] private Vector2 attackOffset = new Vector2(0.9f, 0f);
        [SerializeField] private float attackRadius = 1.1f;
        [SerializeField] private LayerMask enemyLayers = ~0;

        // impulses removed as attacks no longer slide the player forward

        private SpriteRenderer sr;
        private Animator anim;
        private Rigidbody2D rb;
        private PlayerMovement playerMovement;
        private PlayerHealth playerHealth;

        private int comboIndex = 0;
        private bool isAttacking = false;
        private bool comboBuffered = false;
        private float comboTimer = 0f;
        private bool hasAirAttacked = false;
        private Coroutine attackRoutine;
        public event System.Action SwordStruck;
        private readonly HashSet<Component> chapterTargets = new HashSet<Component>();
        private int chapterSwingId;
        private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
        private readonly HashSet<SurfaceFeedback> hitSurfaces = new HashSet<SurfaceFeedback>();

        public bool AttacksUnlocked => attacksUnlocked;
        public bool IsAttacking => isAttacking;
        public int BaseAttackDamage { get; private set; } = 1;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            anim = GetComponent<Animator>();
            rb = GetComponent<Rigidbody2D>();
            playerMovement = GetComponent<PlayerMovement>();
            playerHealth = GetComponent<PlayerHealth>();
            if (wallCuts == null) wallCuts = FindObjectOfType<MuseumWallCuts>();

            // populate frames if unassigned in inspector
            EnsureFramesPopulated();
        }

        void EnsureFramesPopulated()
        {
            if (attack1Frames != null && attack1Frames.Length > 0 &&
                attack2Frames != null && attack2Frames.Length > 0 &&
                attack3Frames != null && attack3Frames.Length > 0 &&
                airAttackFrames != null && airAttackFrames.Length > 0)
            {
                return;
            }

            var allSprites = Resources.FindObjectsOfTypeAll<Sprite>();
            if (allSprites == null || allSprites.Length == 0) return;

            if (attack1Frames == null || attack1Frames.Length == 0)
            {
                var list = new List<Sprite>();
                for (int i = 0; i < 7; i++)
                {
                    string target = "ATTACK 1_" + i;
                    var s = System.Array.Find(allSprites, x => x != null && x.name == target);
                    if (s != null) list.Add(s);
                }
                if (list.Count > 0) attack1Frames = list.ToArray();
            }

            if (attack2Frames == null || attack2Frames.Length == 0)
            {
                var list = new List<Sprite>();
                for (int i = 0; i < 7; i++)
                {
                    string target = "ATTACK 2_" + i;
                    var s = System.Array.Find(allSprites, x => x != null && x.name == target);
                    if (s != null) list.Add(s);
                }
                if (list.Count > 0) attack2Frames = list.ToArray();
            }

            if (attack3Frames == null || attack3Frames.Length == 0)
            {
                var list = new List<Sprite>();
                for (int i = 0; i < 6; i++)
                {
                    string target = "ATTACK 3_" + i;
                    var s = System.Array.Find(allSprites, x => x != null && x.name == target);
                    if (s != null) list.Add(s);
                }
                if (list.Count > 0) attack3Frames = list.ToArray();
            }

            if (airAttackFrames == null || airAttackFrames.Length == 0)
            {
                var list = new List<Sprite>();
                for (int i = 0; i < 6; i++)
                {
                    string target = "AIR ATTACK_" + i;
                    var s = System.Array.Find(allSprites, x => x != null && x.name == target);
                    if (s != null) list.Add(s);
                }
                if (list.Count > 0) airAttackFrames = list.ToArray();
            }
        }

        void Update()
        {
            if (Time.timeScale <= 0f || OneLastTime.GameInput.Blocked ||
                (playerMovement != null && (!playerMovement.isActiveAndEnabled || (!playerMovement.canMove && !isAttacking)))) return;
            if (!attacksUnlocked || (playerMovement != null && (playerMovement.IsDashing || playerMovement.IsParrying || playerMovement.IsHealing))) return;
            if (playerHealth != null && playerHealth.IsDead) return;
            if (playerMovement != null && playerMovement.CombatActionLocked) return;
            if (playerMovement != null && playerMovement.IsClimbing) return;

            bool isGrounded = playerMovement != null && playerMovement.IsGrounded;

            // reset air attack counter on landing
            if (isGrounded)
            {
                hasAirAttacked = false;
            }

            // handle combo reset timer when idle
            if (!isAttacking && comboIndex > 0)
            {
                comboTimer -= Time.deltaTime;
                if (comboTimer <= 0f)
                {
                    comboIndex = 0;
                }
            }

            // check inputs
            if (isGrounded)
            {
                if (OneLastTime.GameInput.Down(OneLastTime.GameInput.Action.Attack))
                {
                    if (!isAttacking)
                    {
                        StartGroundAttack(comboIndex);
                    }
                    else
                    {
                        // buffer combo input for the next attack step
                        comboBuffered = true;
                    }
                }
            }
            else
            {
                if (!isAttacking && !hasAirAttacked &&
                    OneLastTime.GameInput.Down(OneLastTime.GameInput.Action.Attack))
                {
                    StartAirAttack();
                }
            }
        }

        public void CancelAttack()
        {
            if (attackRoutine != null) StopCoroutine(attackRoutine);
            attackRoutine = null;
            isAttacking = false;
            comboBuffered = false;
            comboIndex = 0;
            if (anim != null) anim.enabled = true;
        }

        public void UnlockAttacks()
        {
            attacksUnlocked = true;
        }

        // Animation only: the parry owns the single counter damage callback and movement lock.
        internal IEnumerator PlayCounterSlash(System.Action strike)
        {
            Sprite[] counterFrames = GetGroundAttackFrames(0);
            if (counterFrames == null || counterFrames.Length == 0) { strike?.Invoke(); yield break; }
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordSwing, 0.8f);
            int hitFrame = Mathf.Clamp(GetGroundHitFrame(0), 0, counterFrames.Length - 1);
            for (int i = 0; i < counterFrames.Length; i++)
            {
                if (sr != null && counterFrames[i] != null) sr.sprite = counterFrames[i];
                if (i == hitFrame) strike?.Invoke();
                yield return new WaitForSeconds(0.045f / OneLastTime.PlayerProgression.AttackSpeedMultiplier);
            }
        }

        internal IEnumerator PlayParrySlash(System.Action<float> approach, System.Action cut, float step = 0.075f)
        {
            Sprite[] frames = GetGroundAttackFrames(0);
            int frameCount = frames != null ? frames.Length : 0;
            int cutFrame = Mathf.Clamp(GetGroundHitFrame(0), 0, frameCount);

            bool resumeAnimator = anim != null && anim.enabled;
            if (resumeAnimator) anim.enabled = false;
            try
            {
                float elapsed = 0f;
                float strikeTime = cutFrame * step;
                bool hasCut = false;
                do
                {
                    int frame = Mathf.Min((int)(elapsed / step), frameCount - 1);
                    if (frame >= 0 && sr != null && frames[frame] != null) sr.sprite = frames[frame];

                    if (elapsed < strikeTime)
                    {
                        approach(elapsed / strikeTime);
                    }
                    else if (!hasCut)
                    {
                        hasCut = true;
                        cut();
                    }

                    if (elapsed >= frameCount * step) break;
                    yield return null;
                    elapsed += OneLastTime.UI.GameMenu.GameplayDeltaTime;
                }
                while (true);
            }
            finally
            {
                if (resumeAnimator && anim != null) anim.enabled = true;
            }
        }

        void StartGroundAttack(int step)
        {
            if (attackRoutine != null)
            {
                StopCoroutine(attackRoutine);
            }
            attackRoutine = StartCoroutine(GroundAttackRoutine(step));
        }

        void StartAirAttack()
        {
            if (attackRoutine != null)
            {
                StopCoroutine(attackRoutine);
            }
            attackRoutine = StartCoroutine(AirAttackRoutine());
        }

        IEnumerator GroundAttackRoutine(int step)
        {
            isAttacking = true;
            if (rb != null) rb.velocity = new Vector2(0f, rb.velocity.y);
            comboBuffered = false;
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordSwing);
            hitTargets.Clear();
            chapterTargets.Clear();
            chapterSwingId = DamageInfo.NewAttackID();
            hitSurfaces.Clear();

            // disable animator so it does not overwrite attack sprites
            if (anim != null) anim.enabled = false;

            Sprite[] frames = GetGroundAttackFrames(step);
            int hitFrame = GetGroundHitFrame(step);
            int damage = (step == 2) ? 2 : 1;
            BaseAttackDamage = damage;

            if (frames != null && frames.Length > 0)
            {
                for (int i = 0; i < frames.Length; i++)
                {
                    if (frames[i] != null && sr != null)
                    {
                        sr.sprite = frames[i];
                    }

                    // execute hit detection on the active frames
                    if (i == hitFrame || (step > 0 && i == hitFrame + 1))
                    {
                        if (i == hitFrame) { MarkWallCut(SlashCenter(), 1.55f); SwordStruck?.Invoke(); }
                        PerformHitDetection(damage);
                    }

                    yield return new WaitForSeconds(frameDuration / OneLastTime.PlayerProgression.AttackSpeedMultiplier);
                }
            }

            // re-enable animator
            if (anim != null) anim.enabled = true;

            isAttacking = false;

            // combo progression logic
            if (comboBuffered && step < 2)
            {
                comboIndex = step + 1;
                StartGroundAttack(comboIndex);
            }
            else if (step < 2)
            {
                comboIndex = step + 1;
                comboTimer = comboResetDuration;
            }
            else
            {
                // combo finished, reset to step 0
                comboIndex = 0;
                comboTimer = 0f;
            }
        }

        IEnumerator AirAttackRoutine()
        {
            isAttacking = true;
            if (rb != null) rb.velocity = new Vector2(0f, rb.velocity.y);
            hasAirAttacked = true;
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordSwing);
            hitTargets.Clear();
            chapterTargets.Clear();
            chapterSwingId = DamageInfo.NewAttackID();
            hitSurfaces.Clear();

            if (anim != null) anim.enabled = false;

            Sprite[] frames = airAttackFrames;
            int damage = 2;
            BaseAttackDamage = damage;

            if (frames != null && frames.Length > 0)
            {
                for (int i = 0; i < frames.Length; i++)
                {
                    if (frames[i] != null && sr != null)
                    {
                        sr.sprite = frames[i];
                    }

                    // active hit detection on frames 2 and 3
                    if (i == 2 || i == 3)
                    {
                        if (i == 2) { MarkWallCut(SlashCenter(), 1.55f); SwordStruck?.Invoke(); }
                        PerformHitDetection(damage);
                    }

                    yield return new WaitForSeconds(frameDuration / OneLastTime.PlayerProgression.AttackSpeedMultiplier);

                    // cancel early if landed
                    if (playerMovement != null && playerMovement.IsGrounded && i > 2)
                    {
                        break;
                    }
                }
            }

            if (anim != null) anim.enabled = true;
            isAttacking = false;
        }

        private Vector3 SlashCenter()
        {
            return transform.position + new Vector3(attackOffset.x * Mathf.Sign(transform.localScale.x), attackOffset.y, 0f);
        }

        internal void MarkWallCut(Vector3 position, float width)
        {
            if (wallCuts != null)
            {
                wallCuts.Mark(position, width, transform.localScale.x < 0f);
            }
        }

        void PerformHitDetection(int damage)
        {
            float facingDir = Mathf.Sign(transform.localScale.x);
            Vector2 origin = (Vector2)transform.position + new Vector2(attackOffset.x * facingDir, attackOffset.y);

            Collider2D[] hits = Physics2D.OverlapCircleAll(origin, attackRadius, enemyLayers);
            if (hits == null || hits.Length == 0) return;

            bool hitSomething = false;
            bool heavyHit = damage >= 2;
            Vector3 impactPoint = origin;

            foreach (var col in hits)
            {
                if (col == null) continue;
                if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
                if (HitChapterEnemy(col, OneLastTime.PlayerProgression.SwordDamage(damage), origin))
                {
                    hitSomething = true;
                    impactPoint = col.ClosestPoint(origin);
                    continue;
                }
                if (col.isTrigger) continue;
                var damageable = col.GetComponentInParent<IDamageable>();
                var feedback = col.GetComponentInParent<SurfaceFeedback>();
                if (damageable != null && !damageable.IsDead && hitTargets.Add(damageable))
                {
                    if (feedback != null) feedback.PlayImpact(col.ClosestPoint(origin), facingDir);
                    damageable.TakeDamage(OneLastTime.PlayerProgression.SwordDamage(damage));
                    impactPoint = col.ClosestPoint(origin);
                    heavyHit |= damageable.IsDead;
                    var body = col.GetComponentInParent<SpriteRenderer>();
                    if (body == null) body = col.GetComponentInChildren<SpriteRenderer>();
                    if (body != null) OneLastTime.Effects.ActionFeedback.HitFlash(body, 0.09f);
                    OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordHit);
                    hitSomething = true;
                }
                else if (damageable == null && feedback != null &&
                    Vector2.Distance(origin, col.ClosestPoint(origin)) < attackRadius * 0.65f && hitSurfaces.Add(feedback))
                {
                    feedback.PlayImpact(col.ClosestPoint(origin), facingDir);
                }
            }

            if (hitSomething)
            {
                OneLastTime.Effects.ActionFeedback.SwordHit(impactPoint, heavyHit);
            }
        }

        private bool HitChapterEnemy(Collider2D shape, int damage, Vector2 origin)
        {
            var village = shape.GetComponentInParent<VillageEnemy>();
            Component enemy = village;
            if (enemy == null) enemy = shape.GetComponentInParent<EnemyCombat>();
            if (enemy == null) enemy = shape.GetComponentInParent<FakeEnemy>();
            if (enemy == null) enemy = shape.GetComponentInParent<Reina>();
            if (enemy == null) return false;
            var ghost = enemy as FakeEnemy;
            if (ghost != null && !ghost.IsHurtbox(shape)) return false;
            var warrior = enemy as EnemyCombat;
            if (warrior != null && !warrior.IsHurtbox(shape)) return false;
            var reina = enemy as Reina;
            if (reina != null && !reina.IsHurtbox(shape)) return false;
            if (!chapterTargets.Add(enemy)) return false;
            float reinaHealth = reina != null ? reina.CurrentHealth : 0f;
            if (village != null) village.TakeDamage(damage);
            else ((ILevel4Damageable)enemy).TakeDamage(new DamageInfo
                { amount = damage, sourcePosition = transform.position, attackID = chapterSwingId, attacker = this });
            if (reina != null && reina.CurrentHealth == reinaHealth) return false;
            Vector3 point = shape.ClosestPoint(origin);
            OneLastTime.Effects.ActionFeedback.DamageNumber(point, damage);
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordHit);
            return true;
        }

        Sprite[] GetGroundAttackFrames(int step)
        {
            switch (step)
            {
                case 0: return attack1Frames;
                case 1: return attack2Frames;
                case 2: return attack3Frames;
                default: return attack1Frames;
            }
        }

        int GetGroundHitFrame(int step)
        {
            switch (step)
            {
                case 0: return 4;
                case 1: return 3;
                case 2: return 2;
                default: return 3;
            }
        }
    }
}
