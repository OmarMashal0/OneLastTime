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

        public bool IsBroken { get; private set; }
        public bool CanTakeBomb => !IsBroken && !breaking;
        public int HitsRemaining { get; private set; }

        private bool breaking;
        private float flashUntil;
        private float activatedAt;

        public void ResetShield()
        {
            HitsRemaining = Mathf.Max(1, bombHitsRequired);
            IsBroken = false;
            breaking = false;
            activatedAt = Time.time;
            flashUntil = 0f;
            dome.enabled = true;
            glow.enabled = true;
            barrier.enabled = true;
            animationController.Play("Activate", 0, 0f);
        }

        private void Update()
        {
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
            float flash = Mathf.Clamp01((flashUntil - Time.time) / 0.15f);
            float pulse = 0.94f + Mathf.Sin(Time.time * 2.2f) * 0.06f;
            if (breaking && pose.IsName("Break"))
                fade *= 1f - Mathf.InverseLerp(0.52f, 1f, pose.normalizedTime);
            dome.color = new Color(0.67f + flash * 0.31f, 1f, 0.86f, (0.53f + flash * 0.26f) * fade * pulse);
            glow.color = new Color(0.28f, 0.83f, 0.62f, (0.28f + flash * 0.25f) * fade);
        }

        public void DeflectSword()
        {
            if (CanTakeBomb)
                flashUntil = Time.time + 0.15f;
        }

        public bool TryBombHit(Vector2 position)
        {
            if (!CanTakeBomb || !barrier.OverlapPoint(position))
                return false;

            HitsRemaining--;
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
                animationController.Play(HitsRemaining > 1 ? "Crack" : "Weakened", 0, 0f);
                if (crackSound)
                    sound.PlayOneShot(crackSound, 0.27f);
            }
            return true;
        }
    }
}
