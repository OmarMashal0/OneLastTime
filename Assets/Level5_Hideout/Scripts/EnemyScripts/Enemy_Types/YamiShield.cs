using System.Collections.Generic;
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
        [System.Serializable]
        private struct ArmorFrame
        {
            public Sprite normal;
            public Sprite armored;
        }

        [SerializeField] private SpriteRenderer armoredBody;
        [SerializeField] private ArmorFrame[] armorFrames;
        [SerializeField] private Material armorMaterial;
        [SerializeField] private Sprite armorShard;
        [SerializeField] private Material crimsonMaterial;
        private bool finalPhase;
        public bool FinalPhase => finalPhase;

        public void SetFinalPhase(bool active)
        {
            finalPhase = active;
            if (!active && armoredBody && armoredBody.sharedMaterial == crimsonMaterial)
                armoredBody.sharedMaterial = normalMaterial;
        }
        private const float ReforgeDuration = 0.95f;
        private Material normalMaterial;
        private SpriteRenderer[] shards;
        private bool reforging;
        private readonly Dictionary<Sprite, Sprite> armorByNormal = new Dictionary<Sprite, Sprite>();
        private Sprite lastNormalFrame, lastArmoredFrame;

        private void Awake()
        {
            if (!armoredBody || armorFrames == null) return;
            foreach (ArmorFrame frame in armorFrames)
                if (frame.normal && frame.armored)
                    armorByNormal[frame.normal] = frame.armored;

            normalMaterial = armoredBody.sharedMaterial;
            if (!armorShard || !armorMaterial) return;
            shards = new SpriteRenderer[16];
            for (int i = 0; i < shards.Length; i++)
            {
                var shard = new GameObject("Armor Shard").AddComponent<SpriteRenderer>();
                shard.transform.SetParent(armoredBody.transform, false);
                shard.sprite = armorShard;
                shard.sharedMaterial = armorMaterial;
                shard.sortingLayerID = armoredBody.sortingLayerID;
                shard.sortingOrder = armoredBody.sortingOrder + 2;
                shard.enabled = false;
                shards[i] = shard;
            }
        }

        public bool IsBroken { get; private set; }
        public bool CanTakeBomb => !IsBroken && !breaking;
        [Min(1)] public int bossDurability = 9;
        [Min(1)] public int bossShurikenDamage = 3;
        [Min(0f)] public float shurikenHitPadding = 0.55f;
        public bool useBossDurability;
        public float Durability { get; private set; }
        public float MaxDurability => useBossDurability ? Mathf.Max(1, bossDurability) : Mathf.Max(1, bombHitsRequired);
        public int HitsRemaining { get; private set; }

        private bool breaking;
        private float flashUntil;
        private float activatedAt;
        private float feedbackUntil;
        private bool explosiveFlash;

        public void ResetShield()
        {
            Durability = MaxDurability;
            HitsRemaining = Mathf.CeilToInt(Durability);
            reforging = armoredBody && IsBroken;
            if (reforging)
            {
                var point = armoredBody.GetComponent<Collider2D>().bounds.center;
                OneLastTime.Effects.ActionFeedback.Popup(point + Vector3.up * 2.5f, finalPhase ? "PHASE 3 - CRIMSON FURY" : "PHASE 2 - ARMOR RESTORED", new Color(1f, .63f, .28f));
                OneLastTime.Effects.ActionFeedback.Ring(point, new Color(1f, .55f, .22f), 2.8f);
            }
            IsBroken = false;
            breaking = false;
            activatedAt = Time.time;
            flashUntil = 0f;
            explosiveFlash = false;
            if (hitFeedback)
                hitFeedback.enabled = false;
            dome.enabled = !armoredBody;
            glow.enabled = !armoredBody;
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

            if (armoredBody) return;

            float fade = Mathf.SmoothStep(0f, 1f, (Time.time - activatedAt) / 0.23f);
            float flash = Mathf.Clamp01((flashUntil - Time.time) / (explosiveFlash ? 0.28f : 0.15f));
            float pulse = 0.94f + Mathf.Sin(Time.time * 2.2f) * 0.06f;
            if (breaking && pose.IsName("Break"))
                fade *= 1f - Mathf.InverseLerp(0.52f, 1f, pose.normalizedTime);
            float damageTint = useBossDurability ? 1f - Durability / MaxDurability : 0f;
            float opacity = Mathf.Lerp(0.53f + damageTint * 0.23f, 1f, flash);
            var jade = new Color(0.67f, 1f, 0.86f);
            var hitColor = explosiveFlash ? new Color(1f, 0.94f, 0.74f) : Color.white;
            var tint = Color.Lerp(jade, hitColor, flash);
            dome.color = new Color(tint.r, tint.g, tint.b, opacity * fade * pulse);
            glow.color = new Color(0.28f, 0.83f, 0.62f, (0.28f + flash * 0.25f) * fade);
        }

        private void LateUpdate()
        {
            if (!armoredBody) return;
            dome.enabled = false;
            glow.enabled = false;
            float reforgeProgress = Mathf.Clamp01((Time.time - activatedAt) / ReforgeDuration);
            if (reforging && reforgeProgress >= 1f) reforging = false;
            UpdateArmorShards(reforgeProgress);

            if (IsBroken || breaking || (reforging && reforgeProgress < 0.72f))
            {
                RestoreNormalFrame();
                UpdateFinalAppearance();
                return;
            }

            Sprite current = armoredBody.sprite;
            if (current && armorByNormal.TryGetValue(current, out Sprite armoredFrame))
            {
                lastNormalFrame = current;
                lastArmoredFrame = armoredFrame;
                armoredBody.sprite = armoredFrame;
            }
            if (armorMaterial && lastArmoredFrame && armoredBody.sprite == lastArmoredFrame)
                armoredBody.sharedMaterial = armorMaterial;
            UpdateFinalAppearance();
        }

        private void UpdateFinalAppearance()
        {
            if (finalPhase && crimsonMaterial) armoredBody.sharedMaterial = crimsonMaterial;
        }

        private void UpdateArmorShards(float reforgeProgress)
        {
            if (shards == null) return;

            var pose = animationController.GetCurrentAnimatorStateInfo(0);
            bool bursting = breaking && !IsBroken && pose.IsName("Break");
            if (!bursting && !reforging)
            {
                foreach (var shard in shards) shard.enabled = false;
                return;
            }

            float progress = bursting ? Mathf.Clamp01(pose.normalizedTime) : reforgeProgress;
            float spread = bursting ? Mathf.Sqrt(progress) : (1f - progress) * (1f - progress);
            float alpha = bursting ? 1f - Mathf.SmoothStep(0f, 1f, progress) :
                Mathf.Sin(progress * Mathf.PI);
            Vector3 chest = armoredBody.bounds.center + Vector3.up * 0.25f;
            for (int i = 0; i < shards.Length; i++)
            {
                float angle = i * (2f * Mathf.PI / shards.Length) + 0.35f;
                float radius = (2.6f + (i % 3) * 0.45f) * spread;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.7f, 0f);
                if (bursting) offset.y -= 0.7f * progress * progress;
                SpriteRenderer shard = shards[i];
                shard.enabled = true;
                shard.transform.SetPositionAndRotation(chest + offset, Quaternion.Euler(0f, 0f,
                    angle * Mathf.Rad2Deg + (bursting ? 1f : -1f) * progress * 150f));
                shard.transform.localScale = Vector3.one * (0.6f + (i % 3) * 0.15f);
                shard.color = new Color(1f, 0.88f, 0.86f, alpha);
            }
        }

        private void OnDisable()
        {
            RestoreNormalFrame();
            if (shards != null)
                foreach (var shard in shards) shard.enabled = false;
        }

        private void RestoreNormalFrame()
        {
            if (!armoredBody) return;
            if (lastArmoredFrame && armoredBody.sprite == lastArmoredFrame)
                armoredBody.sprite = lastNormalFrame;
            if (armorMaterial && armoredBody.sharedMaterial == armorMaterial)
                armoredBody.sharedMaterial = normalMaterial;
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
            if (armoredBody != null)
            {
                var reaction = armoredBody.GetComponent<YamiShurikenReaction>();
                if (reaction != null) reaction.Play();
            }
            explosiveFlash = true;
            flashUntil = Time.time + 0.32f;
            if (hitFeedback)
            {
                hitFeedback.text = Durability == 0f
                    ? "SHIELD BROKEN"
                    : $"SHIELD -{before - Durability:0.#}   {Durability:0.#}/{MaxDurability}";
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
                barrier.enabled = false;
                if (armoredBody != null)
                {
                    var point = armoredBody.GetComponent<Collider2D>().bounds.center;
                    OneLastTime.Effects.ActionFeedback.Ring(point, new Color(.45f, 1f, .8f), 3f);
                    OneLastTime.Effects.ActionFeedback.Burst(point, new Color(.65f, 1f, .85f), 20);
                }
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
