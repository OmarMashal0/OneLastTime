using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using OneLastTime.UI;

namespace OneLastTime.Player
{
    public sealed class PlayerCoins : MonoBehaviour
    {
        [SerializeField] private Sprite coinIcon;
        public static int Count => PlayerProgression.Coins;
        private AudioSource pickupAudio;
        private AudioClip pickupTone;
        private float lastPickup = -10f;
        private int chain;
        private Canvas coinCounter;
        private TextMeshProUGUI countLabel;
        private RectTransform counterPanel, iconRect;
        private TextMeshProUGUI gainLabel;
        private float gainTime;
        private int recentGain;
        private int displayedCount = -1;
        private float countPulse;

        public void PlayPickupSound()
        {
            if (pickupAudio == null) return;
            chain = Time.time - lastPickup < 1f ? Mathf.Min(chain + 1, 5) : 0;
            lastPickup = Time.time;
            pickupAudio.pitch = Mathf.Pow(2f, chain * 2f / 12f);
            pickupAudio.PlayOneShot(pickupTone, 0.35f * GameMenu.SfxVolume);
        }

        public static bool WasCollected(string id) => PlayerProgression.WasCollected("coin:" + id);
        public static bool Collect(string id, int value) => PlayerProgression.CollectCoin("coin:" + id, value);

        private void Start()
        {
            pickupAudio = gameObject.AddComponent<AudioSource>();
            pickupAudio.playOnAwake = false;
            pickupAudio.spatialBlend = 0f;
            var samples = new float[5292];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / 44100f;
                float envelope = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 38f);
                samples[i] = envelope * (0.5f * Mathf.Sin(2f * Mathf.PI * 1046.5f * t) +
                    0.15f * Mathf.Sin(2f * Mathf.PI * 2093f * t));
            }
            pickupTone = AudioClip.Create("MonChime", samples.Length, 1, 44100, false);
            pickupTone.SetData(samples, 0);
            var healing = GetComponent<PlayerHealing>();
            PlayerHUD.Attach(gameObject, healing != null ? healing.Icon : null, coinIcon);
        }

        private void BuildCoinCounter()
        {
            coinCounter = new GameObject("CoinCounter", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            coinCounter.renderMode = RenderMode.ScreenSpaceOverlay;
            coinCounter.sortingOrder = 20;
            var scaler = coinCounter.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            counterPanel = MenuKit.NewRect("Wallet", coinCounter.transform);
            counterPanel.anchorMin = counterPanel.anchorMax = counterPanel.pivot = new Vector2(0, 1);
            counterPanel.anchoredPosition = new Vector2(30, -112);
            counterPanel.sizeDelta = new Vector2(230, 72);
            var back = MenuKit.NewImage(counterPanel, "CounterBar", MenuKit.RightRoundedBar, new Color32(53, 39, 31, 205));
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 40f / 48f;
            Place(back.rectTransform, 34, -36, 190, 48);
            var icon = MenuKit.NewImage(counterPanel, "Mon", coinIcon, Color.white);
            icon.preserveAspect = true;
            iconRect = icon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0, 0.5f);
            iconRect.anchoredPosition = new Vector2(36, 0);
            iconRect.sizeDelta = Vector2.one * 72;
            countLabel = MenuKit.NewText(counterPanel, "Amount", Count.ToString("N0"), 32,
                new Color32(255, 241, 202, 255), TextAlignmentOptions.Center);
            Place(countLabel.rectTransform, 75, -36, 125, 44);
            countLabel.outlineWidth = 0.12f;
            countLabel.outlineColor = new Color32(32, 22, 18, 255);
            gainLabel = MenuKit.NewText(counterPanel, "Pickup", "", 24,
                new Color32(255, 222, 123, 255), TextAlignmentOptions.MidlineRight);
            Place(gainLabel.rectTransform, 110, -82, 100, 32);
            gainLabel.outlineWidth = 0.22f;
            gainLabel.outlineColor = new Color32(47, 28, 18, 255);
            foreach (var label in new[] { countLabel, gainLabel })
            {
                if (MenuKit.Font != null) label.font = MenuKit.Font;
                label.fontStyle = FontStyles.Normal;
            }
            countLabel.enableAutoSizing = true;
            countLabel.fontSizeMin = MenuKit.UsesPressStart ? 12 : 21;
            countLabel.fontSizeMax = MenuKit.UsesPressStart ? 21 : 32;
            displayedCount = Count;
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x + width * 0.5f, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        public void ShowPickup(int value, Vector3 worldPosition)
        {
            PlayPickupSound();
            countPulse = 0.38f;
            recentGain = gainTime > 0f ? recentGain + value : value;
            gainTime = 1.15f;
            if (gainLabel != null) gainLabel.text = "+" + recentGain;
            var hud = GetComponent<PlayerHUD>();
            if (hud != null) hud.ShowCoinPickup(value, worldPosition, coinIcon);
            if (coinCounter != null && Camera.main != null)
                StartCoroutine(FlyToCounter(Camera.main.WorldToScreenPoint(worldPosition)));
        }

        IEnumerator FlyToCounter(Vector3 screenPosition)
        {
            if (screenPosition.z <= 0) yield break;
            var canvasRect = (RectTransform)coinCounter.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, null, out var start);
            var image = MenuKit.NewImage(canvasRect, "CollectedMon", coinIcon, Color.white);
            image.preserveAspect = true;
            var rect = image.rectTransform;
            rect.sizeDelta = Vector2.one * 36;
            float elapsed = 0;
            while (elapsed < 0.42f && iconRect != null)
            {
                elapsed += GameMenu.GameplayDeltaTime;
                float t = Mathf.Clamp01(elapsed / 0.42f);
                Vector2 end = canvasRect.InverseTransformPoint(iconRect.position);
                float ease = t * t;
                rect.anchoredPosition = Vector2.Lerp(start, end, ease) + Vector2.up * Mathf.Sin(t * Mathf.PI) * 70;
                rect.localScale = Vector3.one * Mathf.Lerp(1.25f, 0.6f, t);
                yield return null;
            }
            Destroy(image.gameObject);
            countPulse = 0.38f;
        }

        private void LateUpdate()
        {
            if (coinCounter == null) return;
            // Hiding and attacks lock movement; neither should hide the wallet.
            coinCounter.enabled = isActiveAndEnabled;
            if (displayedCount != Count)
            {
                countPulse = 0.38f;
                displayedCount = Count;
                countLabel.text = Count.ToString("N0");
            }
            float dt = GameMenu.GameplayDeltaTime;
            countPulse = Mathf.Max(0, countPulse - dt);
            float pulse = Mathf.Sin((1f - countPulse / 0.38f) * Mathf.PI) * (countPulse / 0.38f);
            countLabel.transform.localScale = Vector3.one * (1f + pulse * 0.24f);
            countLabel.color = Color.Lerp(new Color32(255, 241, 202, 255), new Color32(255, 200, 73, 255), pulse);
            iconRect.localScale = new Vector3(1f + pulse * 0.25f, 1f - pulse * 0.15f, 1);
            gainTime = Mathf.Max(0, gainTime - dt);
            var tint = gainLabel.color;
            tint.a = Mathf.Clamp01(gainTime / 0.3f);
            gainLabel.color = tint;
            gainLabel.rectTransform.anchoredPosition = new Vector2(160, -82 + (1f - gainTime / 1.15f) * 12);
        }

        private void OnDisable() { if (coinCounter != null) coinCounter.enabled = false; }
        private void OnDestroy()
        {
            if (pickupTone != null) Destroy(pickupTone);
            if (coinCounter != null) Destroy(coinCounter.gameObject);
        }
    }
}
