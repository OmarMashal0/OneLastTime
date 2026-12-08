using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Level5Hideout.Enemies
{
    public sealed class YamiDashSlash : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField] private Sprite[] chargeFrames;
        [SerializeField] private Sprite[] chargeEffects;
        public const float ChargeSeconds = 1f;
        [SerializeField] private float duration = .55f;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[16];
        [SerializeField] private float freeDashDistance = 4.5f;
        private bool freeSlashing;

        // Outside the Yami fight (e.g. L5_A) L still performs the charged dash slash, aimed where Ryu faces.
        private void Update()
        {
            if (freeSlashing || !Input.GetKeyDown(KeyCode.L) || Time.timeScale <= 0f || OneLastTime.GameInput.Blocked) return;
            if (FindObjectOfType<Yami>() != null) return;
            var movement = GetComponent<PlayerMovement>();
            var attack = GetComponent<OneLastTime.Player.PlayerAttack>();
            var health = GetComponent<OneLastTime.Player.PlayerHealth>();
            if (movement == null || health == null || health.IsDead || !movement.canMove || movement.CombatActionLocked ||
                movement.IsDashing || movement.IsHealing || movement.IsParrying || (attack != null && attack.IsAttacking)) return;
            StartCoroutine(FreeSlash(movement));
        }

        private IEnumerator FreeSlash(PlayerMovement movement)
        {
            freeSlashing = true;
            movement.CombatActionLocked = true;
            var pose = GetComponent<Animator>();
            bool restoreAnimator = pose != null && pose.enabled;
            if (pose != null) pose.enabled = false;
            try
            {
                bool charged = false;
                yield return Charge(null, ready => charged = ready);
                if (charged) yield return Play(null, () => { });
            }
            finally
            {
                movement.CombatActionLocked = false;
                if (pose != null && restoreAnimator) pose.enabled = true;
                freeSlashing = false;
            }
        }
        public IEnumerator Charge(Yami boss, System.Action<bool> complete)
        {
            var health = GetComponent<OneLastTime.Player.PlayerHealth>();
            var art = GetComponent<SpriteRenderer>();
            var body = GetComponent<Rigidbody2D>();
            var shape = GetComponent<Collider2D>();
            var camera = FindObjectOfType<YamiFightIntro>();
            bool visible = art.enabled;
            Sprite original = art.sprite;
            int startingHealth = health.CurrentHealth;
            var effect = new GameObject("Heavy Charge Sparks").AddComponent<SpriteRenderer>();
            effect.transform.SetParent(transform, false);
            effect.sharedMaterial = art.sharedMaterial;
            effect.sortingLayerID = art.sortingLayerID;
            effect.sortingOrder = art.sortingOrder - 1;
            art.enabled = true;
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordSwing, .3f);
            if (camera != null) camera.SetChargeFocus(true);
            try
            {
                for (float time = 0; time < ChargeSeconds; time += Time.deltaTime)
                {
                    if (health.IsDead || (boss != null && boss.IsDead) || health.CurrentHealth < startingHealth)
                    {
                        OneLastTime.Effects.ActionFeedback.Popup(shape.bounds.center + Vector3.up, "INTERRUPTED", Color.white);
                        complete(false);
                        yield break;
                    }
                    body.velocity = new Vector2(0, body.velocity.y);
                    float progress = time / ChargeSeconds;
                    if (chargeFrames != null && chargeFrames.Length > 0)
                        art.sprite = chargeFrames[Mathf.Min(chargeFrames.Length - 1, (int)(progress * chargeFrames.Length))];
                    if (camera != null) camera.SetChargeFocus(true, progress);
                    if (chargeEffects != null && chargeEffects.Length > 0)
                    {
                        effect.sprite = chargeEffects[Mathf.Min(chargeEffects.Length - 1, (int)(progress * chargeEffects.Length))];
                        effect.transform.localScale = Vector3.one * (shape.bounds.size.y * 1.4f / effect.sprite.bounds.size.y / Mathf.Abs(transform.lossyScale.y));
                        effect.transform.position = shape.bounds.center;
                        effect.flipX = transform.localScale.x < 0;
                        effect.color = new Color(1, 1, 1, .35f + progress * .65f);
                    }
                    yield return null;
                }
                bool ready = !health.IsDead && health.CurrentHealth >= startingHealth && (boss == null || !boss.IsDead);
                if (ready) OneLastTime.Effects.ActionFeedback.Burst(shape.bounds.center, new Color(1f, .94f, .8f), 12);
                complete(ready);
            }
            finally
            {
                art.enabled = visible;
                art.sprite = original;
                Destroy(effect.gameObject);
                if (camera != null) camera.SetChargeFocus(false);
            }
        }

        public IEnumerator Play(Yami boss, System.Action cut)
        {
            var body = GetComponent<Rigidbody2D>();
            var shape = GetComponent<Collider2D>();
            var art = GetComponent<SpriteRenderer>();
            var enemy = boss != null ? boss.GetComponent<Collider2D>() : null;
            var ignored = new List<Collider2D>();
            if (boss != null)
            {
                foreach (var c in boss.GetComponentsInChildren<Collider2D>()) Ignore(shape, c, ignored);
                Ignore(shape, boss.shield.barrier, ignored);
            }
            var pose = new GameObject("Dash Slash Pose").AddComponent<SpriteRenderer>();
            pose.sortingLayerID = art.sortingLayerID;
            pose.sortingOrder = art.sortingOrder + 3;
            pose.sharedMaterial = art.sharedMaterial;
            // Use the original Ryu frames at exactly the normal renderer's world scale and pivot.
            Vector3 normalScale = new Vector3(Mathf.Abs(art.transform.lossyScale.x), Mathf.Abs(art.transform.lossyScale.y), 1f);
            pose.transform.localScale = normalScale;
            var movement = GetComponent<PlayerMovement>();
            movement.IsSpecialDashing = true;
            OneLastTime.Effects.ActionFeedback.SlowMotion(1.25f, .3f);
            var fightCamera = FindObjectOfType<YamiFightIntro>();
            if (fightCamera != null) fightCamera.FocusDashSlash();
            float nextEcho = .12f;
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.SwordSwing);
            float direction = enemy != null ? Mathf.Sign(enemy.bounds.center.x - shape.bounds.center.x) : Mathf.Sign(transform.localScale.x);
            pose.flipX = direction < 0;
            bool restoreArt = art.enabled;
            if (frames != null && frames.Length > 0) art.enabled = false;
            Vector2 start = body.position;
            float destination = enemy == null ? start.x + direction * freeDashDistance : direction > 0 ? enemy.bounds.max.x + shape.bounds.extents.x + .65f : enemy.bounds.min.x - shape.bounds.extents.x - .65f;
            bool struck = false;
            try
            {
                for (float time = 0; time < duration; time += OneLastTime.UI.GameMenu.GameplayDeltaTime * Time.timeScale)
                {
                    if (GetComponent<OneLastTime.Player.PlayerHealth>().IsDead) yield break;
                    float progress = Mathf.Clamp01((time - .08f) / .3f);
                    float x = Mathf.Lerp(start.x, destination, Mathf.SmoothStep(0, 1, progress));
                    float distance = Mathf.Abs(x - body.position.x);
                    var filter = new ContactFilter2D();
                    filter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
                    filter.useTriggers = false;
                    int count = body.Cast(Vector2.right * direction, filter, hits, distance + .02f);
                    for (int i = 0; i < count; i++)
                    {
                        var c = hits[i].collider;
                        if (c == null || c.GetComponentInParent<Yami>() != null || c.GetComponentInParent<YamiShield>() != null) continue;
                        if (hits[i].distance < .001f && c.bounds.max.y <= shape.bounds.min.y + .1f) continue;
                        if (Vector2.Dot(hits[i].normal, Vector2.right * direction) < -.5f) distance = Mathf.Min(distance, Mathf.Max(0, hits[i].distance - .02f));
                    }
                    body.position += Vector2.right * direction * distance;
                    body.velocity = new Vector2(0, body.velocity.y);
                    Physics2D.SyncTransforms();
                    if (frames != null && frames.Length > 0) pose.sprite = frames[Mathf.Min(frames.Length - 1, (int)(time / duration * frames.Length))];
                    float tuck = boss == null ? 0f : Mathf.SmoothStep(0, 1, time / .09f) * (1f - Mathf.SmoothStep(0, 1, (time - .38f) / .17f));
                    float heightScale = 1f - .18f * tuck;
                    pose.transform.localScale = new Vector3(normalScale.x, normalScale.y * heightScale, 1f);
                    pose.transform.rotation = Quaternion.Euler(0, 0, -direction * 18f * tuck);
                    Vector3 footOffset = Vector3.up * (shape.bounds.min.y - art.transform.position.y);
                    pose.transform.position = art.transform.position + footOffset - pose.transform.rotation * (footOffset * heightScale);
                    if (time >= nextEcho && progress < 1) { nextEcho = time + .06f; OneLastTime.Effects.ActionFeedback.Afterimage(pose); }
                    if (!struck && boss != null && time >= .13f && boss.InKatanaSlashRange)
                    {
                        bool deflected = !boss.shield.IsBroken;
                        struck = true;
                        cut();
                        if (deflected)
                        {
                            pose.transform.localScale = normalScale;
                            for (float recoil = 0; recoil < .35f; recoil += OneLastTime.UI.GameMenu.GameplayDeltaTime)
                            {
                                float bounce = Mathf.Sin(recoil / .35f * Mathf.PI);
                                pose.sprite = frames[0];
                                pose.transform.rotation = Quaternion.Euler(0, 0, direction * 22f * bounce);
                                pose.transform.position = art.transform.position + Vector3.left * direction * .3f * bounce;
                                yield return null;
                            }
                            yield break;
                        }
                    }
                    yield return null;
                }
                if (!struck) cut();
            }
            finally
            {
                movement.IsSpecialDashing = false;
                art.enabled = restoreArt;
                foreach (var c in ignored) if (c != null) Physics2D.IgnoreCollision(shape, c, false);
                if (pose != null) Destroy(pose.gameObject);
            }
        }
        private static void Ignore(Collider2D player, Collider2D enemy, List<Collider2D> ignored)
        {
            if (enemy == null || enemy.isTrigger || Physics2D.GetIgnoreCollision(player, enemy)) return;
            Physics2D.IgnoreCollision(player, enemy, true);
            ignored.Add(enemy);
        }
    }
}
