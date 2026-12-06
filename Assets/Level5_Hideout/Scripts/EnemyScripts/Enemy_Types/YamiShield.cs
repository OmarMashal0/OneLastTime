using TMPro;
using UnityEngine;

namespace Level5Hideout.Enemies
{
    public class YamiShield : MonoBehaviour
    {
        public int bombHitsRequired = 3;
        public Animator animationController;
        public SpriteRenderer dome;
        public SpriteRenderer glow;
        public Collider2D barrier;
        public AudioSource sound;
        public AudioClip crackSound;
        public AudioClip breakSound;
        [SerializeField] private TMP_Text hitFeedback;

        public bool IsBroken { get; private set; }
        public bool CanTakeBomb => !IsBroken && !breaking;
        [Min(1)] public int bossDurability = 9;
        [Min(1)] public int bossShurikenDamage = 3;
        [Min(0f)] public float shurikenHitPadding = 0.55f;
        public bool useBossDurability;
        public float Durability { get; private set; }
        public int HitsRemaining { get; private set; }

        private bool breaking;
        private float flashUntil;
        private float activatedAt;
        private float feedbackUntil;
        private bool explosiveFlash;

        public void ResetShield()
        {
            HitsRemaining = Mathf.Max(1, bombHitsRequired);
            Durability = useBossDurability ? Mathf.Max(1, bossDurability) : HitsRemaining;
            IsBroken = false;
            breaking = false;
            activatedAt = Time.time;
            flashUntil = 0f;
            explosiveFlash = false;
            if (hitFeedback)
                hitFeedback.enabled = false;
            dome.enabled = true;
            glow.enabled = true;
            barrier.enabled = true;
            animationController.Play("Activate", 0, 0f);
        }

        private void Update()
        {
            if (hitFeedback && hitFeedback.enabled)
            {
                float remaining = feedbackUntil - Time.time;
                hitFeedback.enabled = remaining > 0f;
                hitFeedback.alpha = Mathf.Clamp01(remaining / 0.24f);
            }

            if (IsBroken)
                return;

            var pose = animationController.GetCurrentAnimatorStateInfo(0);
            if (breaking && pose.IsName("Break") && pose.normalizedTime >= 1f)
            {
                IsBroken = true;
                dome.enabled = false;
                glow.enabled = false;
                barrier.enabled = false;
                return;
            }

            float fade = Mathf.SmoothStep(0f, 1f, (Time.time - activatedAt) / 0.23f);
            float flash = Mathf.Clamp01((flashUntil - Time.time) / (explosiveFlash ? 0.28f : 0.15f));
            float pulse = 0.94f + Mathf.Sin(Time.time * 2.2f) * 0.06f;
            if (breaking && pose.IsName("Break"))
                fade *= 1f - Mathf.InverseLerp(0.52f, 1f, pose.normalizedTime);
            float damageTint = useBossDurability ? 1f - Durability / Mathf.Max(1, bossDurability) : 0f;
            float opacity = Mathf.Lerp(0.53f + damageTint * 0.23f, 1f, flash);
            var jade = new Color(0.67f, 1f, 0.86f);
            var hitColor = explosiveFlash ? new Color(1f, 0.94f, 0.74f) : Color.white;
            var tint = Color.Lerp(jade, hitColor, flash);
            dome.color = new Color(tint.r, tint.g, tint.b, opacity * fade * pulse);
            glow.color = new Color(0.28f, 0.83f, 0.62f, (0.28f + flash * 0.25f) * fade);
        }

        public void DeflectSword()
        {
            if (CanTakeBomb)
            {
                explosiveFlash = false;
                flashUntil = Time.time + 0.15f;
            }
        }

        public bool TryBombHit(Vector2 position)
        {
            if (!CanTakeBomb || !barrier.enabled)
                return false;

            float padding = useBossDurability ? shurikenHitPadding : 0f;
            if ((barrier.ClosestPoint(position) - position).sqrMagnitude > padding * padding)
                return false;

            float before = Durability;
            ApplyDamage(useBossDurability ? bossShurikenDamage : 1f);
            explosiveFlash = true;
            flashUntil = Time.time + 0.32f;
            if (hitFeedback)
            {
                hitFeedback.text = Durability == 0f
                    ? "SHIELD BROKEN"
                    : $"SHIELD -{before - Durability:0.#}   {Durability:0.#}/{bossDurability}";
                hitFeedback.alpha = 1f;
                hitFeedback.enabled = true;
                feedbackUntil = Time.time + 0.85f;
            }
            return true;
        }

        public void ApplyDamage(float amount)
        {
            if (!CanTakeBomb || amount <= 0f)
                return;

            Durability = Mathf.Max(0f, Durability - amount);
            HitsRemaining = Mathf.CeilToInt(Durability);
            explosiveFlash = false;
            flashUntil = Time.time + 0.22f;
            if (HitsRemaining == 0)
            {
                breaking = true;
                animationController.Play("Break", 0, 0f);
                if (breakSound)
                    sound.PlayOneShot(breakSound, 0.36f);
            }
            else
            {
                bool weakened = Durability <= (useBossDurability ? bossDurability / 3f : 1f);
                string state = weakened ? "Weakened" : useBossDurability ? "Cracked" : "Crack";
                animationController.Play(state, 0, 0f);
                if (crackSound)
                    sound.PlayOneShot(crackSound, 0.27f);
            }
        }
    }
}
