using UnityEngine;
using System.Collections;
using UnityEngine.UI;
using TMPro;
using OneLastTime.Player;

namespace OneLastTime.UI
{
    // Compact medicine and level/XP cards; Level 3 keeps its own health display.
    public sealed class PlayerHUD : MonoBehaviour
    {
        PlayerMovement movement;
        PlayerHealth health;
        TMP_FontAsset hudFont;
        Canvas canvas;
        CanvasGroup group;
        RectTransform healthRow, dashTrack;
        Image dashFill;
        Collider2D playerBody;
        Image hpFill, hpGhost, xpFill, xpShine, healKeyBack, skillsKeyBack, medicineIcon;
        Vector2 healKeyHome, skillsKeyHome;
        static Sprite plateSprite, badgeSprite, shadeSprite;
        TextMeshProUGUI gourdText, levelText, xpText, pointsText, healKey, skillsKey;
        int lastGourds = -1, lastLevel = -1, lastPoints = -1, lastXP = -1;
        float gourdPop, levelPop, ghost = 1f, hurtFlash;
        float lastHealth = -1f;
        float pickupReveal, medicineFlash;

        static readonly Color Ivory = new Color32(231, 231, 221, 255);
        static readonly Color Gold = new Color32(192, 195, 183, 255);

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
            playerBody = GetComponent<Collider2D>();
            hudFont = MenuKit.UsesPressStart ? MenuKit.CombatFont : Resources.Load<TMP_FontAsset>("Fonts/Lato SDF") ?? MenuKit.Font;
            // Level 1 and Level 3 own their health displays separately.
            bool ownHealthBar = health != null && GetComponent<VillagePlayerController>() == null && GetComponent<Level3Bamboo.BambooPlayerController>() == null
                && !gameObject.scene.path.StartsWith("Assets/Level1_Museum/");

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

            var panel = MenuKit.NewRect("Panel", canvas.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.zero;
            panel.anchoredPosition = new Vector2(24, 20);
            panel.sizeDelta = new Vector2(332, ownHealthBar ? 160 : 112);
            var content = MenuKit.NewRect("Vitals", panel);
            Place(content, 0, 0, 332, 112);
            var shade = MenuKit.NewImage(content, "SoftBackdrop", HudShade, new Color(0.07f, 0.08f, 0.075f, 0.88f));
            Place(shade.rectTransform, -12, -10, 356, 134);
            Badge(content, "GourdBadge", 12, 62, 46, new Color32(113, 118, 110, 255));
            medicineIcon = MenuKit.NewImage(content, "Gourd", gourdIcon, Color.white);
            medicineIcon.preserveAspect = true;
            medicineIcon.rectTransform.anchorMin = medicineIcon.rectTransform.anchorMax = Vector2.zero;
            medicineIcon.rectTransform.pivot = Vector2.one * 0.5f;
            medicineIcon.rectTransform.anchoredPosition = new Vector2(35, 85);
            medicineIcon.rectTransform.sizeDelta = new Vector2(28, 38);
            var healTitle = MenuKit.NewText(content, "Label", "Heal", 17, Ivory, TextAlignmentOptions.MidlineLeft);
            healTitle.fontStyle = FontStyles.Bold;
            Place(healTitle.rectTransform, 68, 84, 58, 22);
            gourdText = MenuKit.NewText(content, "Amount", "", 25, Ivory, TextAlignmentOptions.MidlineLeft);
            Place(gourdText.rectTransform, 68, 57, 46, 28);
            gourdText.enableAutoSizing = true;
            gourdText.fontSizeMin = MenuKit.UsesPressStart ? 10 : 16;
            gourdText.fontSizeMax = MenuKit.UsesPressStart ? 16 : 25;
            healKey = Keycap(content, "HealKey", 120, 72, 21, 20, out healKeyBack);
            healKeyHome = healKeyBack.rectTransform.anchoredPosition;
            Badge(content, "LevelBadge", 12, 5, 44, new Color32(109, 122, 113, 255));
            var levelLabel = MenuKit.NewText(content, "LevelCaption", "LV", 10, Gold);
            Place(levelLabel.rectTransform, 18, 32, 32, 12);
            levelText = MenuKit.NewText(content, "Level", "", 22, Ivory, TextAlignmentOptions.Center);
            levelText.fontStyle = FontStyles.Bold;
            Place(levelText.rectTransform, 18, 10, 32, 24);
            var skillsLabel = MenuKit.NewText(content, "SkillsLabel", "Skills", 18, Ivory, TextAlignmentOptions.MidlineRight);
            Place(skillsLabel.rectTransform, 202, 82, 58, 24);
            skillsKey = Keycap(content, "SkillsKey", 282, 84, 36, 20, out skillsKeyBack);
            skillsKeyHome = skillsKeyBack.rectTransform.anchoredPosition;
            var trackRim = MenuKit.NewImage(content, "XPBorder", HudPlate, new Color32(88, 94, 89, 255));
            trackRim.type = Image.Type.Sliced;
            Place(trackRim.rectTransform, 70, 15, 248, 8);
            var track = MenuKit.NewImage(trackRim.transform, "XPTrack", null, new Color32(23, 26, 25, 255));
            Place(track.rectTransform, 1, 1, 246, 6);
            xpFill = Bar(track.rectTransform, "XPFill", new Color32(158, 170, 151, 255));
            xpFill.fillAmount = (float)PlayerProgression.XP / PlayerProgression.XPNeeded;
            xpShine = Bar(track.rectTransform, "XPShine", new Color32(214, 222, 205, 150));
            xpShine.rectTransform.anchorMin = new Vector2(0, 0.68f);
            xpShine.fillAmount = xpFill.fillAmount;
            for (int i = 1; i < 4; i++)
            {
                var tick = MenuKit.NewImage(track.transform, "Tick", null, new Color(0.13f, 0.08f, 0.09f, 0.4f));
                Place(tick.rectTransform, 246f * i / 4f, 0, 1, 6);
            }
            xpText = MenuKit.NewText(content, "XP", "", 17, new Color32(192, 198, 188, 255), TextAlignmentOptions.MidlineLeft);
            Place(xpText.rectTransform, 70, 28, 248, 20);
            xpText.alignment = TextAlignmentOptions.MidlineRight;
            pointsText = MenuKit.NewText(content, "SkillPoints", "", 17, Gold, TextAlignmentOptions.MidlineRight);
            Place(pointsText.rectTransform, 178, 56, 140, 22);

            if (ownHealthBar)
            {
                healthRow = MenuKit.NewRect("Health", panel);
                Place(healthRow, 16f, 130f, 288f, 18f);
                var back = MenuKit.NewImage(healthRow, "Back", null, new Color(0.05f, 0.02f, 0.02f, 0.85f));
                MenuKit.Stretch(back.rectTransform);
                back.rectTransform.offsetMin = new Vector2(-3f, -3f);
                back.rectTransform.offsetMax = new Vector2(3f, 3f);
                hpGhost = Bar(healthRow, "Ghost", new Color32(240, 214, 160, 255));
                hpFill = Bar(healthRow, "Fill", new Color32(178, 38, 32, 255));
                var shine = MenuKit.NewImage(hpFill.transform, "Shine", null, new Color(1f, 1f, 1f, 0.18f));
                shine.rectTransform.anchorMin = new Vector2(0f, 0.55f);
                shine.rectTransform.anchorMax = Vector2.one;
                shine.rectTransform.offsetMin = shine.rectTransform.offsetMax = Vector2.zero;
            }
            foreach (var label in canvas.GetComponentsInChildren<TextMeshProUGUI>(true))
                label.font = hudFont;
        }

        static Sprite HudPlate => plateSprite != null ? plateSprite : (plateSprite = MakeShape(false));
        static Sprite HudBadge => badgeSprite != null ? badgeSprite : (badgeSprite = MakeShape(true));

        static Sprite MakeShape(bool circle)
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = circle ? "HUDBadge" : "HUDPlate";
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - 16), dy = Mathf.Abs(y + 0.5f - 16);
                    float alpha = circle ? Mathf.Clamp01(16 - Mathf.Sqrt(dx * dx + dy * dy))
                        : Mathf.Clamp01(29 - dx - dy);
                    pixels[y * size + x] = new Color(1, 1, 1, alpha);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f,
                100, 0, SpriteMeshType.FullRect, circle ? Vector4.zero : Vector4.one * 4);
        }

        static Sprite HudShade
        {
            get
            {
                if (shadeSprite != null) return shadeSprite;
                const int width = 128, height = 64;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.name = "HUDSoftBackdrop";
                texture.wrapMode = TextureWrapMode.Clamp;
                var pixels = new Color[width * height];
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        float edgeX = Mathf.SmoothStep(0, 1, Mathf.Min(x, width - 1 - x) / 6f);
                        float edgeY = Mathf.SmoothStep(0, 1, Mathf.Min(y, height - 1 - y) / 4f);
                        pixels[y * width + x] = new Color(1, 1, 1, edgeX * edgeY);
                    }
                texture.SetPixels(pixels);
                texture.Apply();
                shadeSprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * 0.5f);
                return shadeSprite;
            }
        }

        static void Badge(RectTransform parent, string name, float x, float y, float size, Color rim)
        {
            var border = MenuKit.NewImage(parent, name, HudBadge, rim);
            Place(border.rectTransform, x, y, size, size);
            var inset = MenuKit.NewImage(border.transform, "Inset", HudBadge, new Color32(33, 37, 34, 255));
            Place(inset.rectTransform, 3, 3, size - 6, size - 6);
            var highlight = MenuKit.NewImage(inset.transform, "Light", HudBadge, new Color(0.65f, 0.70f, 0.63f, 0.1f));
            Place(highlight.rectTransform, 4, size * 0.46f, size - 14, size * 0.43f);
        }

        static TextMeshProUGUI Keycap(RectTransform parent, string name, float x, float y,
            float width, float height, out Image back)
        {
            var border = MenuKit.NewImage(parent, name + "Rim", HudPlate, new Color32(123, 132, 122, 180));
            border.type = Image.Type.Sliced;
            Place(border.rectTransform, x - 1, y - 1, width + 2, height + 2);
            back = MenuKit.NewImage(parent, name, HudPlate, new Color32(40, 45, 41, 240));
            back.type = Image.Type.Sliced;
            Place(back.rectTransform, x, y, width, height);
            var label = MenuKit.NewText(back.transform, "Key", "", 15, Ivory);
            MenuKit.Stretch(label.rectTransform);
            label.enableAutoSizing = true;
            label.fontSizeMin = MenuKit.UsesPressStart ? 7 : 12;
            label.fontSizeMax = MenuKit.UsesPressStart ? 10 : 15;
            return label;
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

            int gourds = PlayerHealing.Count;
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
                pointsText.text = lastPoints + (lastPoints == 1 ? " skill point" : " skill points");
            }
            if (lastXP != PlayerProgression.XP)
            {
                lastXP = PlayerProgression.XP;
                xpText.text = lastXP + " / " + PlayerProgression.XPNeeded + " XP";
            }
            xpFill.fillAmount = Mathf.MoveTowards(xpFill.fillAmount,
                (float)PlayerProgression.XP / PlayerProgression.XPNeeded, dt * 1.8f);
            healKey.text = KeyName(GameInput.Action.Heal);
            skillsKey.text = KeyName(GameInput.Action.Skills);
            bool healPressed = Input.GetKey(GameInput.Get(GameInput.Action.Heal));
            bool skillsPressed = Input.GetKey(GameInput.Get(GameInput.Action.Skills));
            healKeyBack.color = healPressed ? new Color32(84, 99, 85, 255) : new Color32(40, 45, 41, 240);
            skillsKeyBack.color = skillsPressed ? new Color32(84, 99, 85, 255) : new Color32(40, 45, 41, 240);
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
            levelText.color = Color.Lerp(Gold, Ivory, levelPop);

            if (hpFill != null && health != null)
            {
                float hp = Mathf.Clamp01((float)health.CurrentHealth / Mathf.Max(1, health.MaxHealth));
                if (lastHealth >= 0f && hp < lastHealth - 0.001f) hurtFlash = 1f;
                if (hp > ghost) ghost = hp;                       // heals fill straight away
                else ghost = Mathf.MoveTowards(ghost, hp, dt * (hurtFlash > 0.4f ? 0.05f : 0.6f));   // damage drains after a beat
                lastHealth = hp;
                hpFill.fillAmount = hp;
                hpGhost.fillAmount = ghost;
                hurtFlash = Mathf.MoveTowards(hurtFlash, 0f, dt * 2f);
                hpFill.color = Color.Lerp(new Color32(178, 38, 32, 255), Color.white, hurtFlash * 0.7f);
                healthRow.anchoredPosition = new Vector2(16f + Random.Range(-1f, 1f) * hurtFlash * 4f, 130f);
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
            foreach (var image in new[] { xpFill, xpShine, hpFill, hpGhost })
                if (image != null && image.sprite != null) Destroy(image.sprite);
            if (canvas != null) Destroy(canvas.gameObject);
        }
    }
}
