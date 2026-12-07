using System.Collections;
using OneLastTime.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OneLastTime.UI;

namespace Level5Hideout.Enemies
{
    public class YamiBombThrow : MonoBehaviour
    {
        public PlayerHealth player;
        public Yami boss;
        public KeyCode katanaSlashKey = KeyCode.L;
        public YamiShield shield;
        public Sprite shurikenSprite;
        [SerializeField] private AudioClip explosionSound;
        [SerializeField] private GameObject explosionEffect;
        [SerializeField, Min(0.1f)] private float explosionScale = 1.65f;
        public SpriteRenderer[] floorPickups;
        public SpriteRenderer[] floorGlows;
        public TMP_Text prompt;
        public KeyCode throwKey = KeyCode.E;
        public KeyCode pickupKey = KeyCode.E;
        public float throwDistance = 7f;
        public float throwSeconds = 0.55f;
        public float cooldown = 0.65f;
        public float pickupRange = 1.75f;
        public float replenishSeconds = 2.2f;

        public bool HasShuriken { get; private set; }
        private float nextThrow;
        private float replenishAt;
        private SpriteRenderer carried;
        private Canvas hintCanvas;
        private CanvasGroup hintGroup;
        private RectTransform hintPanel;
        private TextMeshProUGUI hintKey, hintLabel;
        private bool showHint;
        private Vector3 hintPosition;
        private float pickupRequestedUntil;

        private void Awake()
        {
            // the floor pickups show the same shuriken Ryu throws, so it is clear what they are
            if (shurikenSprite == null) return;
            foreach (var pickup in floorPickups)
            {
                if (pickup == null) continue;
                float width = pickup.bounds.size.x;
                pickup.sprite = shurikenSprite;
                Vector3 s = pickup.transform.localScale;
                float now = Mathf.Max(0.01f, pickup.bounds.size.x);
                pickup.transform.localScale = s * (Mathf.Max(0.5f, width) / now);
            }
        }

        private void Update()
        {
            if (player.IsDead)
                HasShuriken = false;

            if (!HasShuriken && Input.GetKeyDown(pickupKey) && !OneLastTime.GameInput.Blocked) pickupRequestedUntil = Time.time + 0.2f;
            bool available = shield.CanTakeBomb && !player.IsDead && (!boss || !boss.IsDead);
            SpriteRenderer nearest = null;
            float nearestDistance = pickupRange;
            for (int i = 0; i < floorPickups.Length; i++)
            {
                SpriteRenderer pickup = floorPickups[i];
                pickup.enabled = available && !HasShuriken && Time.time >= replenishAt;
                floorGlows[i].enabled = pickup.enabled;
                float distance = Vector2.Distance(player.GetComponent<Collider2D>().ClosestPoint(pickup.transform.position), pickup.transform.position);
                if (pickup.enabled && distance <= nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = pickup;
                }
            }

            bool canThrow = available && HasShuriken && Time.time >= nextThrow;
            if (prompt != null) prompt.enabled = false;
            showHint = available && (nearest != null || HasShuriken);
            string key = HasShuriken ? throwKey.ToString() : pickupKey.ToString();
            string label = HasShuriken ? "Throw" : "Pick up";
            hintPosition = HasShuriken ? HandPosition() + Vector3.up : nearest != null ? nearest.transform.position + Vector3.up * 0.85f : player.transform.position;
            bool canSlash = boss != null && boss.CanReceiveKatanaSlash;
            UpdateHint(key, label);
            if (Time.timeScale <= 0f || OneLastTime.GameInput.Blocked) return;
            if (canSlash && Input.GetKeyDown(katanaSlashKey)) { boss.TryKatanaSlash(); return; }
            if (HasShuriken && canThrow && Input.GetKeyDown(throwKey)) ThrowBomb();
            else if (!HasShuriken && nearest != null && Time.time < pickupRequestedUntil) { PickUp(nearest); pickupRequestedUntil = 0; }
        }

        private Vector3 HandPosition()
        {
            var body = player.GetComponent<Collider2D>().bounds;
            return body.center + new Vector3(Mathf.Sign(player.transform.localScale.x) * body.extents.x * 0.9f, body.size.y * 0.08f, 0);
        }

        private void LateUpdate()
        {
            if (HasShuriken && !player.IsDead)
            {
                if (carried == null)
                {
                    carried = new GameObject("Carried Shuriken").AddComponent<SpriteRenderer>();
                    carried.sprite = shurikenSprite;
                    carried.sharedMaterial = floorPickups[0].sharedMaterial;
                }
                carried.enabled = true;
                carried.transform.position = HandPosition();
                carried.transform.localScale = Vector3.one * (0.6f / Mathf.Max(0.01f, shurikenSprite.bounds.size.x));
                carried.transform.rotation = Quaternion.Euler(0, 0, 12f * Mathf.Sign(player.transform.localScale.x));
                var art = player.GetComponent<SpriteRenderer>();
                carried.sortingLayerID = art.sortingLayerID;
                carried.sortingOrder = art.sortingOrder + 2;
            }
            else if (carried != null) carried.enabled = false;
            if (hintCanvas == null) return;
            bool visible = showHint && !player.IsDead && !OneLastTime.GameInput.Blocked && player.GetComponent<PlayerMovement>().canMove;
            var camera = Camera.main;
            if (visible && camera != null)
            {
                var screen = camera.WorldToScreenPoint(hintPosition);
                Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)hintCanvas.transform, screen, null, out local);
                hintPanel.anchoredPosition = local;
                visible = screen.z > 0;
            }
            hintGroup.alpha = visible ? 1 : 0;
        }

        private void UpdateHint(string key, string label)
        {
            if (hintCanvas == null)
            {
                hintCanvas = new GameObject("Shuriken Hint", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup)).GetComponent<Canvas>();
                hintCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                hintCanvas.sortingOrder = 25;
                var scaler = hintCanvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                hintGroup = hintCanvas.GetComponent<CanvasGroup>();
                hintGroup.blocksRaycasts = false;
                var plate = MenuKit.NewImage(hintCanvas.transform, "Prompt", null, new Color32(25, 27, 27, 225));
                plate.raycastTarget = false;
                hintPanel = plate.rectTransform;
                hintPanel.anchorMin = hintPanel.anchorMax = hintPanel.pivot = Vector2.one * 0.5f;
                hintPanel.sizeDelta = new Vector2(260, 48);
                var keyPlate = MenuKit.NewImage(hintPanel, "Key", null, new Color32(226, 213, 181, 255));
                keyPlate.raycastTarget = false;
                keyPlate.rectTransform.anchorMin = keyPlate.rectTransform.anchorMax = new Vector2(0, .5f);
                keyPlate.rectTransform.anchoredPosition = new Vector2(26, 0);
                keyPlate.rectTransform.sizeDelta = new Vector2(34, 32);
                hintKey = MenuKit.NewText(keyPlate.transform, "Key Label", "", 18, new Color32(34, 30, 27, 255));
                MenuKit.Stretch(hintKey.rectTransform);
                hintLabel = MenuKit.NewText(hintPanel, "Action", "", 17, new Color32(240, 233, 215, 255));
                MenuKit.Stretch(hintLabel.rectTransform);
                hintLabel.rectTransform.offsetMin = new Vector2(53, 3);
                hintLabel.rectTransform.offsetMax = new Vector2(-10, -3);
                foreach (var text in new[]{hintKey, hintLabel})
                {
                    text.font = MenuKit.CombatFont;
                    text.enableAutoSizing = true; text.fontSizeMin = 10; text.fontSizeMax = 17;
                }
            }
            hintKey.text = key;
            hintLabel.text = label;
        }
        private void OnDestroy()
        {
            if (hintCanvas != null) Destroy(hintCanvas.gameObject);
            if (carried != null) Destroy(carried.gameObject);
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
            Vector2 start = HandPosition();
            var bomb = new GameObject("Explosive Shuriken in Flight").AddComponent<SpriteRenderer>();
            bomb.sprite = shurikenSprite;
            bomb.sharedMaterial = floorPickups[0].sharedMaterial;
            bomb.sortingLayerID = floorPickups[0].sortingLayerID;
            bomb.sortingOrder = 15;
            bomb.color = Color.white;
            bomb.transform.localScale = Vector3.one * (0.78f / shurikenSprite.bounds.size.x);
            SpriteRenderer glow = Instantiate(floorGlows[0], bomb.transform);
            glow.name = "Shuriken Glow";
            glow.transform.localPosition = Vector3.zero;
            glow.transform.localScale = Vector3.one * (1.65f / (glow.sprite.bounds.size.x * bomb.transform.localScale.x));
            glow.sortingOrder = bomb.sortingOrder - 1;
            glow.enabled = true;

            Vector2 previous = start;
            for (float time = 0f; !player.IsDead; time += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(time / Mathf.Max(0.01f, throwSeconds));
                Vector2 position = start + new Vector2(facing * throwDistance * progress, Mathf.Sin(progress * Mathf.PI) * 0.95f);
                bomb.transform.position = position;
                bomb.transform.rotation = Quaternion.Euler(0f, 0f, -facing * progress * 280f);
                if (TryHitAlongFlight(previous, position, out Vector2 impact))
                {
                    Detonate(impact, true);
                    break;
                }
                if (progress >= 1f)
                {
                    Detonate(position, false);
                    break;
                }
                previous = position;
                yield return null;
            }
            Destroy(bomb.gameObject);
        }

        private void Detonate(Vector2 position, bool hitShield)
        {
            if (explosionSound && shield.sound)
                shield.sound.PlayOneShot(explosionSound, 0.65f);

            if (hitShield)
                StartCoroutine(FlashAtImpact(position));

            if (!explosionEffect)
                return;

            GameObject burst = Instantiate(explosionEffect, position, Quaternion.identity);
            burst.transform.localScale *= explosionScale;
            float lifetime = 0f;
            foreach (var particles in burst.GetComponentsInChildren<ParticleSystem>())
            {
                var renderer = particles.GetComponent<ParticleSystemRenderer>();
                renderer.sortingLayerID = floorPickups[0].sortingLayerID;
                renderer.sortingOrder += 20;
                var main = particles.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                lifetime = Mathf.Max(lifetime, main.duration + main.startDelay.constantMax + main.startLifetime.constantMax);
            }
            Destroy(burst, lifetime + 0.1f);
        }

        private bool TryHitAlongFlight(Vector2 from, Vector2 to, out Vector2 impact)
        {
            int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / 0.15f));
            for (int i = 1; i <= samples; i++)
            {
                impact = Vector2.Lerp(from, to, (float)i / samples);
                if (shield.TryBombHit(impact))
                    return true;
            }

            impact = to;
            return false;
        }

        private IEnumerator FlashAtImpact(Vector2 position)
        {
            var flash = new GameObject("Shuriken Impact Flash").AddComponent<SpriteRenderer>();
            flash.sprite = shield.glow.sprite;
            flash.sharedMaterial = shield.glow.sharedMaterial;
            flash.sortingLayerID = floorPickups[0].sortingLayerID;
            flash.sortingOrder = 17;
            flash.transform.position = position;
            float scale = 0.95f / flash.sprite.bounds.size.x;
            for (float time = 0f; time < 0.28f; time += Time.deltaTime)
            {
                float progress = time / 0.28f;
                flash.transform.localScale = Vector3.one * scale * (1f + progress * 1.5f);
                flash.color = new Color(1f, 0.76f, 0.38f, 1f - progress);
                yield return null;
            }
            Destroy(flash.gameObject);
        }
    }
}
