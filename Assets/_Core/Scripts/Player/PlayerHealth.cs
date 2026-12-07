using System.Collections;
using UnityEngine;
using OneLastTime.Systems;

namespace OneLastTime.Player
{
    public class PlayerHealth : MonoBehaviour, ILevel4Damageable
    {
        [Header("Death Settings")]
        public float holdDeadPoseDuration = 0.8f;

        public event System.Action RespawnRequested;
        public event System.Action Respawned;
        private Vector3 initialSpawn;
        private Rigidbody2D rb;
        private Animator anim;
        private PlayerMovement playerMovement;
        private int combatHealth = 100;
        public int CurrentHealth => combatHealth;
        internal void RestoreTransitionHealth(int value)
        {
            if (!isDead) combatHealth = Mathf.Clamp(value, 1, MaxHealth);
        }
        public int MaxHealth => 100 + OneLastTime.PlayerProgression.HealthBonus;
        private int previousMaxHealth;
        private void ApplyUpgrades()
        {
            if (!isDead) combatHealth = Mathf.Clamp(combatHealth + MaxHealth - previousMaxHealth, 1, MaxHealth);
            previousMaxHealth = MaxHealth;
        }
        private void OnDestroy() => OneLastTime.PlayerProgression.Changed -= ApplyUpgrades;
        public bool HealHalf()
        {
            if (isDead || combatHealth >= MaxHealth) return false;
            combatHealth = Mathf.Min(MaxHealth, combatHealth + Mathf.CeilToInt(MaxHealth * 0.5f));
            return true;
        }
        private bool isDead;
        private float protectedUntil;
        private bool deathAnimComplete;

        public bool IsDead => isDead;

        void Awake()
        {
            initialSpawn = transform.position;
            combatHealth = previousMaxHealth = MaxHealth;
            OneLastTime.PlayerProgression.Changed += ApplyUpgrades;
            rb = GetComponent<Rigidbody2D>();
            anim = GetComponent<Animator>();
            playerMovement = GetComponent<PlayerMovement>();
        }

        public void TakeProjectileHit(Vector3 hitPoint, Component attacker)
        {
            // Museum guard bullets are lethal, regardless of health, armor, dash or parry.
            if (gameObject.scene.path.StartsWith("Assets/Level1_Museum/"))
            {
                TakeFatalHit(hitPoint);
                return;
            }
            // dashing slips through shots; a hit grants a second of mercy so one volley can't chain-kill
            if (isDead || Time.time < protectedUntil || (playerMovement != null && playerMovement.IsDashing)) return;
            int damage = 50;
            var parry = GetComponent<PlayerParry>();
            if (parry != null)
            {
                damage = parry.ResolveHit(damage, hitPoint, out bool perfect);
                if (perfect) parry.Counter(attacker);
            }
            damage = OneLastTime.PlayerProgression.IncomingDamage(damage);
            int before = combatHealth;
            combatHealth = Mathf.Max(0, combatHealth - damage);
            ShowDamageTaken(before - combatHealth);
            if (damage > 0) { var healing = GetComponent<PlayerHealing>(); if (healing != null) healing.Cancel(); }
            if (damage > 0 && combatHealth > 0)
            {
                protectedUntil = Time.time + 1f;
                var body = GetComponent<SpriteRenderer>();
                if (body != null) OneLastTime.Effects.ActionFeedback.HitFlash(body, 0.15f);
                OneLastTime.Effects.ActionFeedback.HitStop(0.06f);
                var cam = Camera.main != null ? Camera.main.GetComponent<OneLastTime.Systems.CameraFollow>() : null;
                if (cam != null) cam.StartCoroutine(cam.Shake(0.22f, 0.2f));
            }
            if (combatHealth == 0) TakeFatalHit(hitPoint);
        }

        public void TakeDamage(DamageInfo info) => TakeCombatHit(Mathf.CeilToInt(info.amount), info.sourcePosition, info.attacker);

        public void TakeCombatHit(int amount, Vector3 point, Component attacker) =>
            ApplyCombatHit(amount, point, attacker, 0);

        public int TakeNonlethalHit(int amount, Vector3 point, Component attacker) =>
            ApplyCombatHit(amount, point, attacker, 1);

        private int ApplyCombatHit(int amount, Vector3 point, Component attacker, int minimumHealth)
        {
            bool protectedFromDamage = Time.time < protectedUntil;
            if (isDead || amount <= 0 || (protectedFromDamage && !(attacker is Reina)) ||
                (playerMovement != null && (!playerMovement.isActiveAndEnabled || !playerMovement.canMove || playerMovement.IsDashing || playerMovement.IsSpecialDashing))) return 0;
            var parry = GetComponent<PlayerParry>();
            if (parry != null)
            {
                amount = parry.ResolveHit(amount, point, out bool perfect, attacker is Reina);
                if (perfect)
                {
                    var enemy = attacker != null ? attacker.GetComponentInParent<EnemyCombat>() : null;
                    if (enemy != null) enemy.OnParried(true);
                    var reina = attacker as Reina;
                    if (reina != null) reina.OnParried(true);
                    parry.Counter(attacker);
                    var temple = FindObjectOfType<HallucinationSystem>();
                    if (temple != null) temple.PerfectParry();
                }
            }
            if (protectedFromDamage) return 0;
            amount = PlayerProgression.IncomingDamage(amount);
            if (amount <= 0 || combatHealth <= minimumHealth) return 0;
            int before = combatHealth;
            combatHealth = Mathf.Max(minimumHealth, combatHealth - amount);
            ShowDamageTaken(before - combatHealth);
            var healing = GetComponent<PlayerHealing>(); if (healing != null) healing.Cancel();
            if (combatHealth == 0) { TakeFatalHit(point); return before; }
            protectedUntil = Time.time + 0.75f;
            var sprite = GetComponent<SpriteRenderer>();
            if (sprite != null) OneLastTime.Effects.ActionFeedback.HitFlash(sprite, 0.12f);
            OneLastTime.Effects.ActionFeedback.HitStop(0.05f);
            return before - combatHealth;
        }

        public void TakeFatalHit(Vector3 hitPoint)
        {
            if (isDead) return;
            ShowDamageTaken(combatHealth);
            combatHealth = 0;
            isDead = true;
            var attack = GetComponent<PlayerAttack>(); if (attack != null) attack.CancelAttack();
            var healing = GetComponent<PlayerHealing>();
            if (healing != null) healing.Cancel();
            var parry = GetComponent<PlayerParry>();
            if (parry != null) parry.Cancel();
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.Death);

            StartCoroutine(DeathRoutine());
        }

        private void ShowDamageTaken(int amount)
        {
            var body = GetComponent<Collider2D>();
            Vector3 point = body != null
                ? new Vector3(body.bounds.center.x, body.bounds.max.y, transform.position.z)
                : transform.position + Vector3.up;
            OneLastTime.Effects.ActionFeedback.DamageNumber(point, amount, received: true);
        }

        // animation event called at the end of the death clip
        public void OnDeathAnimationComplete()
        {
            deathAnimComplete = true;
        }

        IEnumerator DeathRoutine()
        {
            deathAnimComplete = false;

            // stop movement and physics
            if (playerMovement != null)
            {
                playerMovement.canMove = false;
            }
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
            }

            // play death animation
            if (anim != null)
            {
                anim.ResetTrigger("respawn");
                anim.enabled = true;
                anim.SetTrigger("die");
            }

            // wait for animation to complete
            float timer = 2.0f;
            while (!deathAnimComplete && timer > 0f)
            {
                timer -= Time.deltaTime;
                yield return null;
            }

            yield return new WaitForSeconds(holdDeadPoseDuration);

            // respawn at last checkpoint
            if (RespawnRequested != null) RespawnRequested();
            else if (CheckpointManager.Instance != null) CheckpointManager.Instance.RespawnPlayer();
            else
            {
                transform.position = initialSpawn;
                if (rb != null) rb.position = initialSpawn;
                RestorePlayer();
            }
        }

        public void RestorePlayer()
        {
            bool wasDead = isDead;
            isDead = false;
            combatHealth = MaxHealth;

            if (rb != null)
            {
                rb.velocity = Vector2.zero;
            }

            if (anim != null)
            {
                anim.ResetTrigger("die");
                anim.SetTrigger("respawn");
            }

            if (playerMovement != null)
            {
                playerMovement.canMove = true;
            }

            if (wasDead)
                Respawned?.Invoke();
        }
    }
}
