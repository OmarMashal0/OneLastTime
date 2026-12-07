using UnityEngine;
using System.Collections;
using UnityEngine.UI;
using TMPro;
using OneLastTime.Player;

namespace OneLastTime.UI
{
    // Shared player counters and vitals across chapters.
    public sealed class PlayerHUD : MonoBehaviour
    {
        PlayerMovement movement;
        PlayerHealth health;
        TMP_FontAsset hudFont;
        Canvas canvas;
        CanvasGroup group;
        RectTransform healthRow, sanityRow, dashTrack;
        Image dashFill;
        Collider2D playerBody;
        Image hpFill, hpGhost, sanityFill, sanityGhost, xpFill, xpShine, healKeyBack, skillsKeyBack, medicineIcon, coinImage;
        TextMeshProUGUI coinText;
        Level3Bamboo.BambooPlayerController bamboo;
        VillageHUD village;
        float sanityTrail = 1f, lastSanity = -1f, sanityFlash;
        Vector2 healKeyHome, skillsKeyHome;
        Sprite chipSprite, keySprite, barSprite;
        bool hasSanity;
        Vector2 healthHome, sanityHome;
        RectTransform coinChip, pointsChip;
        CanvasGroup coinGroup, pointsGroup;
        float coinAttention = 3f;

        const float PixelScale = 0.76f;    // 44-ppu art drawn at ~3 screen pixels per art pixel
        static readonly Color HealthRed = new Color32(196, 30, 36, 255);
        static readonly Color SanityPurple = new Color32(161, 113, 201, 255);
        static readonly Color XPGold = new Color32(226, 176, 74, 255);
        static readonly Color GoldText = new Color32(240, 196, 102, 255);
        TextMeshProUGUI gourdText, levelText, xpText, pointsText, healKey, skillsKey;
        int lastGourds = -1, lastLevel = -1, lastPoints = -1, lastXP = -1;
        float gourdPop, levelPop, ghost = 1f, hurtFlash;
        float lastHealth = -1f;
        float pickupReveal, medicineFlash, coinPulse;

        static readonly Color Ivory = new Color32(244, 234, 214, 255);

        public static PlayerHUD Attach(GameObject player, Sprite gourdIcon, Sprite coinIcon)
        {
            var hud = player.GetComponent<PlayerHUD>();
            if (hud == null) hud = player.AddComponent<PlayerHUD>();
            hud.Build(gourdIcon, coinIcon);
            return hud;
        }

        void Build(Sprite gourdIcon, Sprite coinIcon)
        {
            if (canvas != null) return;
            movement = GetComponent<PlayerMovement>();
            health = GetComponent<PlayerHealth>();
            bamboo = GetComponent<Level3Bamboo.BambooPlayerController>();
            village = FindObjectOfType<VillageHUD>();
            playerBody = GetComponent<Collider2D>();
            // one fixed font in every level (the menu font changes per scene, and the pixel font smears at HUD sizes)
            hudFont = Resources.Load<TMP_FontAsset>("Fonts/Lato SDF");
            if (hudFont == null) hudFont = MenuKit.Font;
            bool ownHealthBar = health != null || bamboo != null;

            canvas = new GameObject("Player HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            group = canvas.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            var dashBack = MenuKit.NewImage(canvas.transform, "DashRecharge", null, new Color32(23, 26, 25, 225));
            dashBack.raycastTarget = false;
            dashTrack = dashBack.rectTransform;
            dashTrack.anchorMin = dashTrack.anchorMax = dashTrack.pivot = Vector2.one * 0.5f;
            dashTrack.sizeDelta = new Vector2(64, 8);
            dashFill = Bar(dashTrack, "Fill", new Color32(189, 205, 189, 255));
            dashFill.raycastTarget = false;
            dashFill.rectTransform.offsetMin = new Vector2(2, 2);
            dashFill.rectTransform.offsetMax = new Vector2(-2, -2);
            dashTrack.gameObject.SetActive(false);

            // Layout follows the usual action-game priority: health is primary (big, top-left, never moves),
            // sanity and heal charges are secondary (grouped right under it), coins and XP are tertiary
            // (small chips that only brighten when they change).
            //
            //   (heart)==========================[health]=====]
            //   (brain) ---------------------[sanity]-----        (levels with sanity only)
            //   [gourd x2 (H)]  [coin 17]  [LV 3 ____xp___]  [* 1 SP (TAB)]
            chipSprite = Resources.Load<Sprite>("HUD/HudChip");
            keySprite = Resources.Load<Sprite>("HUD/HudKey");
            barSprite = Resources.Load<Sprite>("HUD/HudBar");
            hasSanity = true;   // shown in every level; stays full where nothing drains it

            var panel = MenuKit.NewRect("Panel", canvas.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 1);
            panel.anchoredPosition = new Vector2(30, -26);
            panel.sizeDelta = new Vector2(560, PanelH);

            float chipsY = 4f;
            if (ownHealthBar)
            {
                // 540 x 79 art at 0.8 scale; its channel spans x 97-483, y 27-48 (from the bottom)
                const float k = 0.8f;
                healthRow = MenuKit.NewRect("Health", panel);
                healthHome = new Vector2(0f, PanelH - 79f * k);
                Place(healthRow, healthHome.x, healthHome.y, 540f * k, 79f * k);
                var channel = new Rect(97f * k, 27f * k, 387f * k, 22f * k);
                var bladeFrame = MenuKit.NewImage(healthRow, "Blade", Resources.Load<Sprite>("HUD/HealthBladeFrame"), Color.white);
                MenuKit.Stretch(bladeFrame.rectTransform);
                hpGhost = Bar(healthRow, "Ghost", new Color32(245, 226, 200, 255));
                Place(hpGhost.rectTransform, channel.x, channel.y, channel.width, channel.height);
                hpFill = Bar(healthRow, "Fill", HealthRed);
                Place(hpFill.rectTransform, channel.x, channel.y, channel.width, channel.height);
                var shine = MenuKit.NewImage(hpFill.transform, "Shine", null, new Color(1f, 0.85f, 0.8f, 0.28f));
                shine.raycastTarget = false;
                shine.rectTransform.anchorMin = new Vector2(0f, 0.62f);
                shine.rectTransform.anchorMax = new Vector2(1f, 0.82f);
                shine.rectTransform.offsetMin = shine.rectTransform.offsetMax = Vector2.zero;
                var shade = MenuKit.NewImage(hpFill.transform, "Shade", null, new Color(0.2f, 0f, 0.02f, 0.35f));
                shade.raycastTarget = false;
                shade.rectTransform.anchorMin = Vector2.zero;
                shade.rectTransform.anchorMax = new Vector2(1f, 0.3f);
                shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;

                float y = healthHome.y - 4f;
                if (hasSanity)
                {
                    sanityRow = MenuKit.NewRect("Sanity", panel);
                    sanityHome = new Vector2(0f, y - 38f);
                    Place(sanityRow, sanityHome.x, sanityHome.y, 540f * k, 38f);
                    // badge sits under the heart, bar spans exactly the blade's channel
                    var disc = MenuKit.NewImage(sanityRow, "Disc", Rounded(), new Color(0.07f, 0.04f, 0.1f, 0.8f));
                    disc.type = Image.Type.Sliced;
                    disc.pixelsPerUnitMultiplier = 0.45f;
                    Place(disc.rectTransform, 20f, 0f, 38f, 38f);
                    var brain = MenuKit.NewImage(sanityRow, "Brain", Resources.Load<Sprite>("HUD/SanityBrain"), Color.white);
                    brain.preserveAspect = true;
                    Place(brain.rectTransform, 24f, 4f, 30f, 30f);
                    var frame = MenuKit.NewImage(sanityRow, "Frame", barSprite, Color.white);
                    frame.type = Image.Type.Sliced;
                    frame.pixelsPerUnitMultiplier = PixelScale;
                    Place(frame.rectTransform, channel.x - 4f, 19f - (channel.height + 8f) / 2f, channel.width + 8f, channel.height + 8f);
                    var well = MenuKit.NewImage(frame.rectTransform, "Well", null, new Color(0.08f, 0.04f, 0.1f, 1f));
                    MenuKit.Stretch(well.rectTransform);
                    well.rectTransform.offsetMin = new Vector2(4f, 4f);
                    well.rectTransform.offsetMax = new Vector2(-4f, -4f);
                    sanityGhost = Bar(well.rectTransform, "Trail", new Color32(237, 218, 255, 220));
                    sanityFill = Bar(well.rectTransform, "Fill", SanityPurple);
                    var sShine = MenuKit.NewImage(sanityFill.transform, "Shine", null, new Color(1f, 0.9f, 1f, 0.3f));
                    sShine.raycastTarget = false;
                    sShine.rectTransform.anchorMin = new Vector2(0f, 0.6f);
                    sShine.rectTransform.anchorMax = new Vector2(1f, 0.85f);
                    sShine.rectTransform.offsetMin = sShine.rectTransform.offsetMax = Vector2.zero;
                    var sShade = MenuKit.NewImage(sanityFill.transform, "Shade", null, new Color(0.1f, 0f, 0.2f, 0.35f));
                    sShade.raycastTarget = false;
                    sShade.rectTransform.anchorMin = Vector2.zero;
                    sShade.rectTransform.anchorMax = new Vector2(1f, 0.3f);
                    sShade.rectTransform.offsetMin = sShade.rectTransform.offsetMax = Vector2.zero;
                    y -= 44f;
                }
                chipsY = y - 42f;
            }
            else chipsY = PanelH - 40f;


            // heal charges
            const float statsX = 20f, statsW = 370f;
            var stats = Chip(panel, "Stats", statsX, chipsY - 2f, statsW, true);
            stats.sizeDelta = new Vector2(statsW, 42f);
            Divider(panel, statsX + 106f, chipsY);
            Divider(panel, statsX + 200f, chipsY);
            float x = statsX + 4f;
            var heal = Chip(panel, "Heal", x, chipsY, 100f, false);
            medicineIcon = MenuKit.NewImage(heal, "Gourd", gourdIcon, Color.white);
            medicineIcon.preserveAspect = true;
            Place(medicineIcon.rectTransform, 11f, 6f, 19f, 26f);
            gourdText = Label(heal, "Count", 44f, 0f, 34f, 18f);
            healKey = Keycap(heal, "HealKey", 74f, 13f, 22f, 22f, out healKeyBack);
            healKeyHome = healKeyBack.rectTransform.anchoredPosition;
            x += 100f + 8f;

            // coins
            coinChip = Chip(panel, "Coins", x, chipsY, 90f, false);
            coinImage = MenuKit.NewImage(coinChip, "CoinIcon", coinIcon, Color.white);
            coinImage.preserveAspect = true;
            Place(coinImage.rectTransform, 10f, 8f, 22f, 22f);
            coinText = Label(coinChip, "Amount", 38f, 0f, 60f, 18f);
            coinGroup = coinChip.gameObject.AddComponent<CanvasGroup>();
            x += 90f + 8f;

            // level + XP
            var level = Chip(panel, "Level", x + 4f, chipsY, 150f, false);
            var lv = Label(level, "LV", 10f, 7f, 30f, 12f);
            lv.text = "LV";
            lv.color = GoldText;
            levelText = Label(level, "Level", 34f, 5f, 40f, 18f);
            xpText = Label(level, "XP", 74f, 9f, 66f, 9f);
            xpText.alignment = TextAlignmentOptions.MidlineRight;
            xpText.color = new Color32(186, 170, 140, 255);
            var xpFrame = MenuKit.NewImage(level, "XPFrame", barSprite, Color.white);
            xpFrame.type = Image.Type.Sliced;
            xpFrame.pixelsPerUnitMultiplier = PixelScale * 1.5f;
            Place(xpFrame.rectTransform, 9f, 4f, 132f, 8f);
            xpFill = Bar(xpFrame.rectTransform, "Fill", XPGold);
            xpFill.rectTransform.offsetMin = new Vector2(2f, 2f);
            xpFill.rectTransform.offsetMax = new Vector2(-2f, -2f);
            xpFill.fillAmount = (float)PlayerProgression.XP / PlayerProgression.XPNeeded;
            xpShine = Bar(xpFill.rectTransform, "Shine", new Color(1f, 0.95f, 0.75f, 0.45f));
            xpShine.rectTransform.anchorMin = new Vector2(0f, 0.6f);
            x += 150f + 8f;

            // unspent skill points: only shown when there is something to spend, so it reads as a call to action
            pointsChip = Chip(panel, "SkillPoints", statsX, chipsY - 50f, 140f, true);   // own row under the stats
            var menu = FindObjectOfType<ProgressionMenu>();
            var pointIcon = MenuKit.NewImage(pointsChip, "Icon", menu != null ? menu.SkillPointIcon : null, Color.white);
            pointIcon.preserveAspect = true;
            Place(pointIcon.rectTransform, 9f, 9f, 20f, 20f);
            pointsText = Label(pointsChip, "Points", 34f, 0f, 56f, 18f);
            pointsText.color = GoldText;
            skillsKey = Keycap(pointsChip, "SkillsKey", 96f, 13f, 38f, 22f, out skillsKeyBack);
            skillsKeyHome = skillsKeyBack.rectTransform.anchoredPosition;
            pointsGroup = pointsChip.gameObject.AddComponent<CanvasGroup>();
            pointsGroup.alpha = 0f;

            foreach (var label in canvas.GetComponentsInChildren<TextMeshProUGUI>(true))
                label.font = hudFont;
        }

        RectTransform Chip(RectTransform parent, string name, float x, float y, float width, bool backed)
        {
            // soft dark pill, no border: readable on any background without boxing the art in
            var chip = MenuKit.NewImage(parent, name, Rounded(), new Color(0.04f, 0.03f, 0.03f, 0.55f));
            chip.type = Image.Type.Sliced;
            chip.pixelsPerUnitMultiplier = 0.6f;
            chip.color = new Color(0.05f, 0.035f, 0.04f, 0.72f);
            var rim = MenuKit.NewImage(chip.rectTransform, "Rim", RoundedOutline(), new Color(0.85f, 0.68f, 0.4f, 0.45f));
            rim.type = Image.Type.Sliced;
            rim.pixelsPerUnitMultiplier = 0.6f;
            rim.raycastTarget = false;
            MenuKit.Stretch(rim.rectTransform);
            Place(chip.rectTransform, x, y, width, 38f);
            if (!backed) { chip.color = Color.clear; rim.enabled = false; }
            return chip.rectTransform;
        }

        void Divider(RectTransform parent, float x, float y)
        {
            var d = MenuKit.NewImage(parent, "Divider", null, new Color(0.85f, 0.68f, 0.4f, 0.3f));
            d.raycastTarget = false;
            Place(d.rectTransform, x, y + 7f, 1f, 24f);
        }

        TextMeshProUGUI Label(RectTransform parent, string name, float x, float y, float width, float height)
        {
            var t = MenuKit.NewText(parent, name, "", height, Ivory, TextAlignmentOptions.MidlineLeft);
            Place(t.rectTransform, x, 10f + y, width, height + 4f);
            t.enableAutoSizing = false;
            t.fontSize = height * 1.25f;
            t.margin = Vector4.zero;
            // no TMP outline: it edits the shared font material, which some scenes restyle and garble
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        TextMeshProUGUI Keycap(RectTransform parent, string name, float x, float y,
            float width, float height, out Image back)
        {
            // flat keycap: ivory outline, ivory letter, matching the pill style
            back = MenuKit.NewImage(parent, name, RoundedOutline(), new Color(0.96f, 0.91f, 0.8f, 0.85f));
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 2f;
            Place(back.rectTransform, x, y - 4f, width, height);
            var label = MenuKit.NewText(back.transform, "Key", "", 10, Ivory);
            MenuKit.Stretch(label.rectTransform);
            label.enableAutoSizing = false;
            label.fontSize = 12;
            label.alignment = TextAlignmentOptions.Midline;   // centers on the glyphs, not the line box
            label.fontStyle = FontStyles.Bold;
            label.margin = Vector4.zero;
            return label;
        }

        const float PanelH = 214f, RowX = 34f;
        static Sprite rounded, roundedOutline;
        internal static Sprite Rounded() => rounded != null ? rounded : rounded = MakeRounded(false);
        internal static Sprite RoundedOutline() => roundedOutline != null ? roundedOutline : roundedOutline = MakeRounded(true);

        // 9-sliceable rounded rect made at runtime (r = 8 px), optionally just a 2 px ring
        static Sprite MakeRounded(bool outline)
        {
            const int r = 8, n = r * 2 + 2;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int py = 0; py < n; py++)
                for (int px = 0; px < n; px++)
                {
                    float cx = Mathf.Clamp(px + 0.5f, r, n - r), cy = Mathf.Clamp(py + 0.5f, r, n - r);
                    float d = Vector2.Distance(new Vector2(px + 0.5f, py + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    if (outline) a *= Mathf.Clamp01(d - (r - 2f) + 0.5f);
                    tex.SetPixel(px, py, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }

        static Image Bar(RectTransform parent, string name, Color color)
        {
            var img = MenuKit.NewImage(parent, name, null, color);
            img.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            MenuKit.Stretch(img.rectTransform);
            return img;
        }

        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
        }

        public bool ShowMedicinePickup(Vector3 worldPosition, Sprite sprite)
        {
            if (canvas == null || medicineIcon == null || Camera.main == null || !isActiveAndEnabled) return false;
            Vector3 screen = Camera.main.WorldToScreenPoint(worldPosition);
            if (screen.z <= 0) return false;
            pickupReveal = 1.1f;
            StartCoroutine(FlyMedicine(screen, sprite != null ? sprite : medicineIcon.sprite));
            return true;
        }

        public void ShowCoinPickup(int value, Vector3 worldPosition, Sprite sprite)
        {
            if (canvas == null || coinImage == null || Camera.main == null) return;
            Vector3 screen = Camera.main.WorldToScreenPoint(worldPosition);
            if (screen.z > 0f) StartCoroutine(FlyCoin(screen, sprite));
            coinPulse = 0.4f;
        }

        IEnumerator FlyCoin(Vector3 screen, Sprite sprite)
        {
            var root = (RectTransform)canvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var start);
            var flying = MenuKit.NewImage(root, "CollectedCoin", sprite, Color.white);
            flying.preserveAspect = true;
            flying.rectTransform.sizeDelta = Vector2.one * 36f;
            for (float elapsed = 0f; elapsed < 0.42f; elapsed += GameMenu.GameplayDeltaTime)
            {
                float t = Mathf.Clamp01(elapsed / 0.42f);
                Vector2 end = root.InverseTransformPoint(coinImage.transform.position);
                flying.rectTransform.anchoredPosition = Vector2.Lerp(start, end, t * t) + Vector2.up * Mathf.Sin(t * Mathf.PI) * 48f;
                yield return null;
            }
            Destroy(flying.gameObject);
            coinPulse = 0.4f;
        }

        IEnumerator FlyMedicine(Vector3 screen, Sprite sprite)
        {
            var canvasRect = (RectTransform)canvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var start);
            var image = MenuKit.NewImage(canvasRect, "CollectedMedicine", sprite, Color.white);
            image.preserveAspect = true;
            var rect = image.rectTransform;
            rect.sizeDelta = new Vector2(42, 56);
            float elapsed = 0;
            Vector2 end = start;
            while (elapsed < 0.5f && medicineIcon != null)
            {
                elapsed += GameMenu.GameplayDeltaTime;
                float t = Mathf.Clamp01(elapsed / 0.5f);
                var target = medicineIcon.rectTransform;
                end = canvasRect.InverseTransformPoint(target.TransformPoint(target.rect.center));
                float travel = Mathf.Clamp01((t - 0.12f) / 0.88f);
                rect.anchoredPosition = Vector2.Lerp(start, end, travel * travel)
                    + Vector2.up * Mathf.Sin(t * Mathf.PI) * 80f;
                rect.localScale = Vector3.one * (1f + Mathf.Sin(t * Mathf.PI) * 0.35f - t * 0.4f);
                rect.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * Mathf.PI) * -15f);
                yield return null;
            }
            Destroy(image.gameObject);
            gourdPop = 1f;
            medicineFlash = 0.35f;
            var gain = MenuKit.NewText(canvasRect, "MedicineGain", "+1", 24, Ivory);
            gain.font = hudFont;
            gain.rectTransform.sizeDelta = new Vector2(60, 32);
            gain.outlineWidth = 0.16f;
            gain.outlineColor = new Color32(43, 25, 25, 255);
            elapsed = 0;
            while (elapsed < 0.4f)
            {
                elapsed += GameMenu.GameplayDeltaTime;
                float t = Mathf.Clamp01(elapsed / 0.4f);
                gain.rectTransform.anchoredPosition = end + new Vector2(22, 32 + t * 20);
                gain.color = new Color(Ivory.r, Ivory.g, Ivory.b, 1f - t * t);
                yield return null;
            }
            Destroy(gain.gameObject);
        }

        void LateUpdate()
        {
            if (canvas == null) return;
            bool recharging = movement != null && movement.isActiveAndEnabled && movement.DashRecharging && !GameInput.Blocked;
            dashTrack.gameObject.SetActive(recharging);
            if (recharging && Camera.main != null)
            {
                Vector3 head = playerBody != null ? new Vector3(playerBody.bounds.center.x, playerBody.bounds.max.y, transform.position.z) : transform.position;
                Vector3 screen = Camera.main.WorldToScreenPoint(head);
                Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, screen, null, out local);
                dashTrack.anchoredPosition = local + Vector2.up * 24;
                dashFill.fillAmount = movement.DashRecharge;
                if (screen.z <= 0) dashTrack.gameObject.SetActive(false);
            }
            pickupReveal = Mathf.Max(0, pickupReveal - GameMenu.GameplayDeltaTime);
            bool show = !GameInput.Blocked && movement != null && (movement.canMove || pickupReveal > 0);
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            float dt = Time.unscaledDeltaTime;
            coinPulse = Mathf.Max(0f, coinPulse - dt);
            if (coinImage != null) coinImage.rectTransform.localScale = Vector3.one * (1f + 0.18f * coinPulse / 0.4f);

            int gourds = PlayerHealing.Count;
            string coins = PlayerProgression.Coins.ToString("N0");
            if (coinText != null && coinText.text != coins) { coinText.text = coins; coinAttention = 3f; }
            // coins are tertiary: full brightness for a few seconds after a change, then they settle back
            coinAttention = Mathf.Max(0f, coinAttention - dt);
            if (gourds != lastGourds)
            {
                if (lastGourds >= 0) gourdPop = 1f;
                lastGourds = gourds;
                gourdText.text = "x" + gourds;
                medicineIcon.color = gourds > 0 ? Color.white : new Color(0.55f, 0.55f, 0.55f);
            }
            if (PlayerProgression.Level != lastLevel || PlayerProgression.Points != lastPoints)
            {
                if (lastLevel >= 0) levelPop = 1f;
                if (lastLevel >= 0 && lastLevel != PlayerProgression.Level)
                {
                    xpFill.fillAmount = 0f;
                    lastXP = -1;
                }
                lastLevel = PlayerProgression.Level;
                lastPoints = PlayerProgression.Points;
                levelText.text = lastLevel.ToString();
                pointsText.text = lastPoints + " SP";
            }
            if (lastXP != PlayerProgression.XP)
            {
                lastXP = PlayerProgression.XP;
                xpText.text = lastXP + "/" + PlayerProgression.XPNeeded;
            }
            xpFill.fillAmount = Mathf.MoveTowards(xpFill.fillAmount,
                (float)PlayerProgression.XP / PlayerProgression.XPNeeded, dt * 1.8f);
            healKey.text = KeyName(GameInput.Action.Heal);
            skillsKey.text = KeyName(GameInput.Action.Skills);
            bool healPressed = Input.GetKey(GameInput.Get(GameInput.Action.Heal));
            bool skillsPressed = Input.GetKey(GameInput.Get(GameInput.Action.Skills));
            healKeyBack.color = healPressed ? new Color(0.75f, 0.7f, 0.6f) : Color.white;
            skillsKeyBack.color = skillsPressed ? new Color(0.75f, 0.7f, 0.6f) : Color.white;
            // unspent points: the chip slides in and breathes gently until they're spent
            bool hasPoints = PlayerProgression.Points > 0;
            pointsGroup.alpha = Mathf.MoveTowards(pointsGroup.alpha, hasPoints ? 1f : 0f, dt * 4f);
            pointsChip.localScale = Vector3.one * (hasPoints ? 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 3f) : 1f);
            healKeyBack.rectTransform.anchoredPosition = healKeyHome + (healPressed ? Vector2.down : Vector2.zero);
            skillsKeyBack.rectTransform.anchoredPosition = skillsKeyHome + (skillsPressed ? Vector2.down : Vector2.zero);
            xpShine.fillAmount = xpFill.fillAmount;
            gourdPop = Mathf.MoveTowards(gourdPop, 0f, dt * 4f);
            levelPop = Mathf.MoveTowards(levelPop, 0f, dt * 2.5f);
            gourdText.transform.localScale = Vector3.one * (1f + gourdPop * 0.18f);
            medicineIcon.transform.localScale = Vector3.one * (1f + gourdPop * 0.18f);
            medicineFlash = Mathf.Max(0, medicineFlash - GameMenu.GameplayDeltaTime);
            medicineIcon.color = Color.Lerp(lastGourds > 0 ? Color.white : new Color(0.55f, 0.55f, 0.55f),
                new Color(1f, 0.87f, 0.65f), medicineFlash / 0.35f);
            levelText.color = Color.Lerp(Ivory, GoldText, levelPop);
            levelText.transform.localScale = Vector3.one * (1f + levelPop * 0.3f);

            if (hpFill != null && (health != null || bamboo != null))
            {
                float hp = bamboo != null ? Mathf.Clamp01((float)bamboo.Health / Mathf.Max(1, bamboo.maxHealth))
                    : Mathf.Clamp01((float)health.CurrentHealth / Mathf.Max(1, health.MaxHealth));
                if (lastHealth >= 0f && hp < lastHealth - 0.001f) hurtFlash = 1f;
                if (hp > ghost) ghost = hp;                       // heals fill straight away
                else ghost = Mathf.MoveTowards(ghost, hp, dt * (hurtFlash > 0.4f ? 0.05f : 0.6f));   // damage drains after a beat
                lastHealth = hp;
                hpFill.fillAmount = hp;
                hpGhost.fillAmount = ghost;
                hurtFlash = Mathf.MoveTowards(hurtFlash, 0f, dt * 2f);
                // low health: the bar pulses so it's noticed without reading the number
                float low = hp < 0.3f ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
                hpFill.color = Color.Lerp(Color.Lerp(HealthRed, new Color32(255, 90, 80, 255), low * 0.6f), Color.white, hurtFlash * 0.7f);
                healthRow.anchoredPosition = healthHome + new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * hurtFlash * 4f;
            }
            if (sanityFill != null)
            {
                float sanity = bamboo != null ? Mathf.Clamp01((float)bamboo.Sanity / Mathf.Max(1, bamboo.maxSanity))
                    : village != null ? village.Sanity : 1f;
                if (lastSanity >= 0f && sanity < lastSanity) sanityFlash = 1f;
                if (sanity > sanityTrail) sanityTrail = sanity;
                else sanityTrail = Mathf.MoveTowards(sanityTrail, sanity, dt * (sanityFlash > 0.4f ? 0.05f : 0.6f));
                sanityFill.fillAmount = sanity;
                sanityGhost.fillAmount = sanityTrail;
                sanityFlash = Mathf.MoveTowards(sanityFlash, 0f, dt * 2f);
                sanityFill.color = Color.Lerp(SanityPurple, Color.white, sanityFlash * 0.6f);
                sanityRow.anchoredPosition = sanityHome + Vector2.right * Random.Range(-1f, 1f) * sanityFlash * 3f;
                lastSanity = sanity;
            }
        }

        static string KeyName(GameInput.Action a)
        {
            var k = GameInput.Get(a);
            return k == KeyCode.Tab ? "TAB" : k.ToString().ToUpperInvariant();
        }

        void OnDisable() { if (group != null) group.alpha = 0f; }
        void OnDestroy()
        {
            foreach (var image in new[] { xpFill, xpShine, hpFill, hpGhost, sanityFill, sanityGhost, dashFill })
                if (image != null && image.sprite != null) Destroy(image.sprite);
            if (canvas != null) Destroy(canvas.gameObject);
        }
    }
}
