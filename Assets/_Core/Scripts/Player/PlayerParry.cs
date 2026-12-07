using UnityEngine;
using System.Collections;
using OneLastTime.Combat;

namespace OneLastTime.Player
{
    [DefaultExecutionOrder(-40)]
    [RequireComponent(typeof(PlayerMovement), typeof(SpriteRenderer))]
    public sealed class PlayerParry : MonoBehaviour
    {
        [SerializeField] private Texture2D defendSheet;
        [SerializeField] private TMPro.TMP_FontAsset feedbackFont;
        [SerializeField] private float perfectWindow = 0.1f;
        [SerializeField] private float regularWindow = 0.28f;
        [SerializeField] private float recoveryTime = 0.22f;
        [SerializeField] private float staggerSeconds = 0.65f;
        [SerializeField] private float perfectSlowSeconds = 0.24f;
        [SerializeField, Range(0.05f, 0.5f)] private float perfectSlowScale = 0.12f;
        private Coroutine counterRoutine;
        private bool counterSwing, perfectResolved;
        [SerializeField] private AudioClip parrySound;
        [SerializeField] private AudioClip perfectSound;
        public bool KatanaAvailable { get; set; }
        public bool IsBusy { get; private set; }
        public float StaggerSeconds => staggerSeconds;
        private float pressedAt, holdPoseUntil;
        private int impactFrame;
        private bool resolved, restoreAnimator;
        private PlayerMovement movement;
        private PlayerAttack attack;
        private Animator animator;
        private SpriteRenderer artwork;
        private Sprite originalSprite;
        private Sprite[] frames;
        private AudioSource sound;
        private bool cinematicPose, cinematicAnimator;
        private Sprite cinematicOriginal;

        public void SetCinematicParry(bool active)
        {
            if (active == cinematicPose || frames == null)
                return;

            cinematicPose = active;
            if (active)
            {
                Cancel();
                cinematicOriginal = artwork.sprite;
                cinematicAnimator = animator && animator.enabled;
                if (cinematicAnimator)
                    animator.enabled = false;
                artwork.sprite = frames[2];
                OneLastTime.Systems.AudioManager.Play(parrySound, 0.85f);
            }
            else
            {
                artwork.sprite = cinematicOriginal;
                if (cinematicAnimator)
                    animator.enabled = true;
            }
        }
        private float PerfectBeatSeconds => Mathf.Max(.65f, perfectSlowSeconds);

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            attack = GetComponent<PlayerAttack>();
            animator = GetComponent<Animator>();
            artwork = GetComponent<SpriteRenderer>();
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            if (defendSheet == null) return;
            frames = new Sprite[6];
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Sprite.Create(defendSheet, new Rect(i * 96, 0, 96, 96),
                    new Vector2(0.5f, 0.33f), 16f, 0, SpriteMeshType.FullRect);
        }

        private void Update()
        {
            if (OneLastTime.UI.GameMenu.IsPaused) return;
            if (IsBusy)
            {
                if (counterRoutine != null)
                {
                    if (GameInput.Blocked || Time.timeScale <= 0f) return;
                    if (!movement.canMove || movement.CombatActionLocked) Cancel();
                    return;
                }
                if (!movement.canMove || movement.CombatActionLocked || GameInput.Blocked ||
                    Time.time - pressedAt >= regularWindow + recoveryTime) Cancel();
                return;
            }
            if (frames == null || Time.timeScale <= 0f || !movement.isActiveAndEnabled || !movement.canMove || movement.CombatActionLocked ||
                movement.IsClimbing || movement.IsDashing || movement.IsHealing ||
                (!KatanaAvailable && (attack == null || !attack.AttacksUnlocked)) ||
                (attack != null && attack.IsAttacking) || !GameInput.Down(GameInput.Action.Parry)) return;
            pressedAt = Time.time;
            resolved = false;
            perfectResolved = false;
            IsBusy = true;
            OneLastTime.Systems.RyuSounds.PlayParry();   // the katana coming up to guard
            originalSprite = artwork.sprite;
            restoreAnimator = animator != null && animator.enabled;
            if (restoreAnimator) animator.enabled = false;
        }

        private void LateUpdate()
        {
            if (!IsBusy || counterSwing) return;
            if (counterRoutine != null) { artwork.sprite = frames[impactFrame]; return; }
            float progress = (Time.time - pressedAt) / (regularWindow + recoveryTime);
            artwork.sprite = frames[Time.time < holdPoseUntil ? impactFrame : Mathf.Clamp((int)(progress * frames.Length), 0, frames.Length - 1)];
        }

        public int ResolveHit(int damage, Vector3 sourcePosition, out bool perfect, bool reinaDuel = false)
        {
            perfect = false;
            float elapsed = Time.time - pressedAt;
            if (!IsBusy || resolved || GameInput.Blocked || !movement.canMove ||
                elapsed < 0f || elapsed > regularWindow) return damage;
            // Attacks from behind cannot be parried.
            if ((sourcePosition.x - transform.position.x) * Mathf.Sign(transform.localScale.x) < -0.15f)
                return damage;
            resolved = true;
            perfect = elapsed <= (reinaDuel ? Mathf.Max(perfectWindow, 0.14f) : perfectWindow);
            perfectResolved = perfect;
            {
                var clip = perfect ? (perfectSound != null ? perfectSound : parrySound) : parrySound;
                if (clip == null) clip = Resources.Load<AudioClip>(perfect ? "Audio/PerfectParry" : "Audio/Parry");
                float volume = (perfect ? .9f : .7f) * OneLastTime.UI.GameMenu.SfxVolume;
                if (clip != null)
                {
                    if (sound != null) sound.PlayOneShot(clip, volume);
                    else OneLastTime.Systems.AudioManager.Play(clip, volume);
                }
            }
            var impact = Vector3.Lerp(transform.position, sourcePosition, 0.45f);
            impact = transform.position + Vector3.ClampMagnitude(impact - transform.position, 1.1f);
            Color color = perfect ? new Color(1f, 0.88f, 0.4f) : new Color(0.78f, 0.86f, 0.93f);
            OneLastTime.Effects.ActionFeedback.Burst(impact, color, perfect ? 20 : 6);
            OneLastTime.Effects.ActionFeedback.Ring(impact, color, perfect ? 2.2f : 0.6f);
            if (perfect)
            {
                OneLastTime.Effects.ActionFeedback.SwordHit(impact, true);
                OneLastTime.Effects.ActionFeedback.HitFlash(artwork, .1f);
                OneLastTime.Effects.ActionFeedback.SlowMotion(PerfectBeatSeconds, Mathf.Min(.1f, perfectSlowScale));
                var duel = FindObjectOfType<Level5Hideout.Enemies.YamiFightIntro>();
                if (duel != null) duel.FocusPerfectParry();
            }
            else OneLastTime.Effects.ActionFeedback.HitStop(0.04f);
            OneLastTime.Effects.ActionFeedback.Popup(transform.position + Vector3.up * 0.9f,
                perfect ? "PERFECT" : "PARRY", color, feedbackFont);
            impactFrame = Mathf.Clamp((int)(elapsed / (regularWindow + recoveryTime) * frames.Length), 0, frames.Length - 1);
            holdPoseUntil = Time.time + (perfect ? 0.055f : 0.025f);
            var camera = FindObjectOfType<OneLastTime.Systems.CameraFollow>();
            if (camera != null) camera.StartCoroutine(camera.Shake(perfect ? 0.24f : 0.08f, perfect ? 0.2f : 0.025f));
            else
            {
                var forestCamera = Camera.main != null ? Camera.main.GetComponent<Level3Bamboo.CameraFollow2D>() : null;
                if (forestCamera != null) forestCamera.Shake(perfect ? 0.24f : 0.08f, perfect ? 0.2f : 0.025f);
            }
            return perfect ? 0 : Mathf.CeilToInt(damage * 0.5f);
        }

        public void Counter(Component attacker)
        {
            if (attacker == null || !IsBusy || !perfectResolved || counterRoutine != null) return;
            var yami = attacker.GetComponentInParent<Level5Hideout.Enemies.Yami>();
            if (yami != null) yami.PerfectParried();
            var forest = attacker.GetComponentInParent<Level3Bamboo.ForestEnemy>();
            if (forest != null) forest.Stagger(staggerSeconds + 0.5f);
            counterRoutine = StartCoroutine(CounterSequence(attacker));
        }

        private IEnumerator CounterSequence(Component attacker)
        {
            float beat = 0f;
            while (beat < PerfectBeatSeconds)
            {
                yield return null;
                if (!GameInput.Blocked && Time.timeScale > 0f) beat += Time.unscaledDeltaTime;
            }
            counterSwing = true;
            if (attack != null) yield return attack.PlayCounterSlash(() => StrikeCounter(attacker));
            else StrikeCounter(attacker);
            yield return new WaitForSeconds(0.1f);
            counterRoutine = null;
            counterSwing = false;
            Cancel();
        }

        private void StrikeCounter(Component attacker)
        {
            if (attacker == null || !attacker.gameObject.activeInHierarchy) return;
            if (attacker.GetComponentInParent<Level5Hideout.Enemies.Yami>() != null) return;
            var forest = attacker.GetComponentInParent<Level3Bamboo.ForestEnemy>();
            var guard = attacker.GetComponentInParent<EnemyCombat>();
            var ghost = attacker.GetComponentInParent<FakeEnemy>();
            var reina = attacker.GetComponentInParent<Reina>();
            var body = guard != null ? guard.CounterHurtbox : ghost != null ? ghost.CounterHurtbox :
                reina != null ? reina.CounterHurtbox : attacker.GetComponent<Collider2D>();
            Vector3 point = forest != null && forest.damageCollider != null ?
                (Vector3)forest.damageCollider.ClosestPoint(transform.position) :
                body != null ? (Vector3)body.ClosestPoint(transform.position) : attacker.transform.position;
            // Riposte only the attacker in sword reach; do not damage a distant shooter.
            float reach = guard != null ? guard.CounterReach : ghost != null ? ghost.CounterReach : reina != null ? reina.CounterReach : 2.3f;
            if (Vector2.Distance(transform.position, point) > Mathf.Max(2.3f, reach)) return;
            // Multiply the upgraded regular hit once; whole-number health rounds fractions up.
            int regularDamage = PlayerProgression.SwordDamage(forest != null ? forest.katanaDamage : 1);
            int damage = Mathf.CeilToInt(regularDamage * 2.5f);
            if (forest != null)
            {
                if (!forest.Alive) return;
                forest.Parried(damage, staggerSeconds);
            }
            else
            {
                var village = attacker.GetComponentInParent<VillageEnemy>();
                var temple = attacker.GetComponentInParent<ILevel4Damageable>();
                if (village != null || temple != null)
                {
                    if (village != null) village.TakeDamage(damage);
                    else temple.TakeDamage(new DamageInfo { amount = damage, attackID = DamageInfo.NewAttackID(), sourcePosition = transform.position, attacker = this });
                    OneLastTime.Effects.ActionFeedback.DamageNumber(point, damage, critical: true);
                    OneLastTime.Effects.ActionFeedback.SwordHit(point, true);
                    OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordHit, 0.8f);
                    return;
                }
                var enemy = attacker.GetComponentInParent<IDamageable>();
                if (enemy == null || enemy.IsDead) return;
                var museumGuard = attacker.GetComponentInParent<OneLastTime.Enemies.MuseumGuard>();
                if (museumGuard != null) museumGuard.TakeCriticalDamage(damage);
                else enemy.TakeDamage(damage);
            }
            OneLastTime.Effects.ActionFeedback.SwordHit(point, true);
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordHit, 0.8f);
        }

        public void Cancel()
        {
            if (!IsBusy) return;
            if (counterRoutine != null) StopCoroutine(counterRoutine);
            counterRoutine = null;
            counterSwing = false;
            perfectResolved = false;
            IsBusy = false;
            if (artwork != null) artwork.sprite = originalSprite;
            if (animator != null && restoreAnimator) animator.enabled = true;
        }
        private void OnDisable() => Cancel();
        private void OnDestroy()
        {
            if (frames != null) foreach (var frame in frames) Destroy(frame);
        }
    }
}
