using System.Collections;
using OneLastTime.Player;
using TMPro;
using UnityEngine;

namespace Level5Hideout.Enemies
{
    public class YamiBombThrow : MonoBehaviour
    {
        public PlayerHealth player;
        public Yami boss;
        public KeyCode katanaSlashKey = KeyCode.K;
        public YamiShield shield;
        public Sprite shurikenSprite;
        public SpriteRenderer[] floorPickups;
        public SpriteRenderer[] floorGlows;
        public TMP_Text prompt;
        public KeyCode throwKey = KeyCode.B;
        public KeyCode pickupKey = KeyCode.E;
        public float throwDistance = 7f;
        public float throwSeconds = 0.55f;
        public float cooldown = 0.65f;
        public float pickupRange = 1.75f;
        public float replenishSeconds = 2.2f;

        public bool HasShuriken { get; private set; }
        private float nextThrow;
        private float replenishAt;

        private void Update()
        {
            if (player.IsDead)
                HasShuriken = false;

            bool available = shield.CanTakeBomb && !player.IsDead && (!boss || !boss.IsDead);
            SpriteRenderer nearest = null;
            float nearestDistance = pickupRange;
            for (int i = 0; i < floorPickups.Length; i++)
            {
                SpriteRenderer pickup = floorPickups[i];
                pickup.enabled = available && !HasShuriken && Time.time >= replenishAt;
                floorGlows[i].enabled = pickup.enabled;
                float distance = Vector2.Distance(player.transform.position, pickup.transform.position);
                if (pickup.enabled && distance <= nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = pickup;
                }
            }

            bool canThrow = available && HasShuriken && Time.time >= nextThrow;
            prompt.enabled = available && (nearest || HasShuriken);
            if (prompt.enabled)
            {
                prompt.text = HasShuriken ? "B  THROW SHURIKEN" : "E  PICK UP SHURIKEN";
                prompt.transform.position = HasShuriken
                    ? player.transform.position + Vector3.up * 2f
                    : nearest.transform.position + Vector3.up * 0.92f;
            }

            if (Time.timeScale <= 0f || OneLastTime.GameInput.Blocked)
                return;
            if (boss && boss.CanReceiveKatanaSlash)
            {
                prompt.enabled = true;
                prompt.text = katanaSlashKey + "  KATANA SLASH";
                prompt.transform.position = boss.transform.position + Vector3.up * 3.6f;
                if (Input.GetKeyDown(katanaSlashKey))
                    boss.TryKatanaSlash();
                return;
            }

            if (nearest && Input.GetKeyDown(pickupKey))
                PickUp(nearest);
            else if (canThrow && Input.GetKeyDown(throwKey))
                ThrowBomb();
        }

        private void PickUp(SpriteRenderer pickup)
        {
            HasShuriken = true;
            pickup.enabled = false;
        }

        private void ThrowBomb()
        {
            if (!HasShuriken || !shield.CanTakeBomb)
                return;

            HasShuriken = false;
            nextThrow = Time.time + cooldown;
            replenishAt = nextThrow + replenishSeconds;
            StartCoroutine(Flight());
        }

        private IEnumerator Flight()
        {
            float facing = Mathf.Sign(player.transform.localScale.x);
            Vector2 start = (Vector2)player.transform.position + Vector2.right * facing * 0.46f;
            var bomb = new GameObject("Explosive Shuriken in Flight").AddComponent<SpriteRenderer>();
            bomb.sprite = shurikenSprite;
            bomb.sortingLayerID = floorPickups[0].sortingLayerID;
            bomb.sortingOrder = 15;
            bomb.color = new Color(0.85f, 0.95f, 0.76f);
            bomb.transform.localScale = Vector3.one * (0.52f / shurikenSprite.bounds.size.x);
            SpriteRenderer glow = Instantiate(floorGlows[0], bomb.transform);
            glow.name = "Shuriken Glow";
            glow.transform.localPosition = Vector3.zero;
            glow.transform.localScale = Vector3.one * (1.2f / (glow.sprite.bounds.size.x * bomb.transform.localScale.x));
            glow.sortingOrder = bomb.sortingOrder - 1;
            glow.enabled = true;

            for (float time = 0f; time < throwSeconds && !player.IsDead; time += Time.deltaTime)
            {
                float progress = time / throwSeconds;
                Vector2 position = start + new Vector2(facing * throwDistance * progress, Mathf.Sin(progress * Mathf.PI) * 0.95f);
                bomb.transform.position = position;
                bomb.transform.rotation = Quaternion.Euler(0f, 0f, -facing * progress * 280f);
                if (shield.TryBombHit(position))
                {
                    StartCoroutine(FlashAtImpact(position));
                    break;
                }
                yield return null;
            }
            Destroy(bomb.gameObject);
        }

        private IEnumerator FlashAtImpact(Vector2 position)
        {
            var flash = new GameObject("Shuriken Impact Flash").AddComponent<SpriteRenderer>();
            flash.sprite = shield.glow.sprite;
            flash.sharedMaterial = shield.glow.sharedMaterial;
            flash.sortingLayerID = floorPickups[0].sortingLayerID;
            flash.sortingOrder = 17;
            flash.transform.position = position;
            float scale = 0.65f / flash.sprite.bounds.size.x;
            for (float time = 0f; time < 0.2f; time += Time.deltaTime)
            {
                float progress = time / 0.2f;
                flash.transform.localScale = Vector3.one * scale * (1f + progress);
                flash.color = new Color(1f, 0.83f, 0.56f, 0.8f * (1f - progress));
                yield return null;
            }
            Destroy(flash.gameObject);
        }
    }
}
