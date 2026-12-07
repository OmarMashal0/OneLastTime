using UnityEngine;
using UnityEngine.UI;

namespace Level5Hideout.Enemies
{
    [DefaultExecutionOrder(500)]
    public class YamiFightIntro : MonoBehaviour
    {
        [SerializeField] private YamiRocketBarrage barrage;
        [SerializeField] private OneLastTime.Systems.CameraFollow cameraFollow;
        [SerializeField] private Sprite shieldIcon, shurikenIcon, slashIcon;

        [SerializeField] private BoxCollider2D arenaFloor;
        private Camera duelCamera;
        [SerializeField] private Sprite brokenShieldIcon;
        private float initialSize, introElapsed, pageElapsed, healthWidth, jadeWidth;
        private float gameplayTimeScale;
        private int page;
        private PlayerMovement playerMovement;
        private OneLastTime.Player.PlayerAttack playerAttack;
        private bool movementWasAllowed, attackWasEnabled;
        private Vector3 cameraVelocity;
        private bool touring, followWasEnabled;
        private const float PageDuration = 2.5f;
        private const float Outro = 0.4f;
        private float shieldBreakBeat;
        private float dashSlashBeat;
        private bool chargingSlash;
        private float chargeProgress, chargeBaseSize;
        private Vector3 chargeBasePosition;
        private float perfectParryBeat;
        private float dashImpactBeat;

        public void FocusDashImpact() => dashImpactBeat = .24f;

        public void FocusPerfectParry() => perfectParryBeat = .75f;

        public void SetChargeFocus(bool active, float progress = 0)
        {
            if (active && !chargingSlash)
            {
                chargeBaseSize = duelCamera.orthographicSize;
                chargeBasePosition = transform.position;
            }
            chargingSlash = active;
            chargeProgress = Mathf.Clamp01(progress);
        }

        public void FocusDashSlash()
        {
            dashSlashBeat = 1.7f;
        }
        private bool shieldWasBroken;
        private CanvasGroup phaseBanner;
        private TMPro.TextMeshProUGUI phaseLabel;
        private float phaseBannerTime;
        private int lastPhase = 1;
        private bool defeatShown;
        private static readonly string[] Captions = {
            "Red bar: Yami's health.",
            "Jade bar: his shield. While it holds, your sword can't hurt him.",
            "Broken crest: the shield is down. Strike now!",
            "Stand on a shuriken and press E to pick it up. Press E again to throw it. 3 hits shatter the shield.",
            "Hold L for 1 second to dash-slash (getting hit cancels it). Once the shield breaks, L and J both hurt him."
        };

        [SerializeField] private RawImage healthBar, jadeBar;
        private RawImage healthTrail;
        private float trailingHealth = 1f, previousHealth = 1f, damageTrailDelay;
        private Color healthColor;
        [SerializeField] private Image crest, introIcon;
        [SerializeField] private Text throwsRemaining, slashesRemaining, caption, rocketWarning, shieldStatus;
        [SerializeField] private RectTransform topSlide, bottomSlide;
        [SerializeField] private GameObject introGroup;

        private void Start()
        {
            duelCamera = GetComponent<Camera>();
            cameraFollow.SnapToTarget();
            initialSize = duelCamera.orthographicSize;
            followWasEnabled = cameraFollow.enabled;
            cameraFollow.enabled = false;
            touring = true;
            healthWidth = healthBar.rectTransform.sizeDelta.x;
            jadeWidth = jadeBar.rectTransform.sizeDelta.x;
            healthColor = healthBar.color;
            healthTrail = Instantiate(healthBar, healthBar.transform.parent);
            healthTrail.name = "Recent Damage";
            healthTrail.transform.SetSiblingIndex(healthBar.transform.GetSiblingIndex());
            healthTrail.color = new Color(1f, .72f, .35f, .85f);
            healthTrail.raycastTarget = false;
            introGroup.transform.SetAsFirstSibling();
            introGroup.SetActive(true);
            FrameFight(true);

            var player = barrage.boss.player;
            playerMovement = player.GetComponent<PlayerMovement>();
            playerAttack = player.GetComponent<OneLastTime.Player.PlayerAttack>();
            if (playerMovement)
            {
                movementWasAllowed = playerMovement.canMove;
                playerMovement.canMove = false;
            }
            if (playerAttack)
            {
                attackWasEnabled = playerAttack.enabled;
                playerAttack.enabled = false;
            }
            gameplayTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }

        private void LateUpdate()
        {
            if (OneLastTime.GameInput.Blocked) return;
            if (touring)
            {
                if (Input.GetKeyDown(KeyCode.Space)) { FinishIntro(); return; }
                Time.timeScale = 0f;
                float dt = Time.unscaledDeltaTime;
                introElapsed += dt;
                pageElapsed += dt;
                if (page == Captions.Length)
                {
                    if (pageElapsed >= Outro) FinishIntro();
                }
                else if (pageElapsed >= PageDuration || Input.GetKeyDown(KeyCode.Return) ||
                    Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    page++;
                    pageElapsed = 0f;
                }
            }
            var boss = barrage.boss;
            if (!touring && boss.Phase > lastPhase && !boss.IsDead)
            {
                ShowBanner(boss.Phase == 3 ? "PHASE 3 - CRIMSON FURY" : "PHASE 2 - ARMOR RESTORED");
                if (boss.Phase == 3)
                {
                    phaseLabel.color = new Color(1f, .4f, .25f);
                    FocusPerfectParry();
                    OneLastTime.Effects.ActionFeedback.SlowMotion(.55f, .35f);
                }
            }
            if (!touring && boss.IsDead && !defeatShown) { defeatShown = true; ShowBanner("FINAL CUT"); }
            lastPhase = boss.Phase;
            phaseBannerTime = Mathf.Max(0, phaseBannerTime - OneLastTime.UI.GameMenu.GameplayDeltaTime);
            if (phaseBanner != null) phaseBanner.alpha = Mathf.Min(Mathf.Clamp01((1.8f - phaseBannerTime) / .15f), Mathf.Clamp01(phaseBannerTime / .35f));
            bool broken = boss.shield.IsBroken;
            if (!touring && broken && !shieldWasBroken)
            {
                shieldBreakBeat = 1.2f;
                Vector3 point = barrage.boss.GetComponent<Collider2D>().bounds.center;
                OneLastTime.Effects.ActionFeedback.Popup(point + Vector3.up * 2f, "SHIELD BROKEN!", new Color(1f, 0.78f, 0.35f));
                OneLastTime.Effects.ActionFeedback.Burst(point, new Color(0.5f, 1f, 0.75f), 14);
                OneLastTime.Effects.ActionFeedback.Ring(point, new Color(0.5f, 1f, 0.75f), 2f);
            }
            shieldWasBroken = broken;
            shieldBreakBeat = Mathf.Max(0, shieldBreakBeat - OneLastTime.UI.GameMenu.GameplayDeltaTime);
            dashSlashBeat = Mathf.Max(0, dashSlashBeat - OneLastTime.UI.GameMenu.GameplayDeltaTime);
            perfectParryBeat = Mathf.Max(0, perfectParryBeat - OneLastTime.UI.GameMenu.GameplayDeltaTime);
            dashImpactBeat = Mathf.Max(0, dashImpactBeat - OneLastTime.UI.GameMenu.GameplayDeltaTime);
            FrameFight(false);
        }

        private void ShowBanner(string text)
        {
            if (phaseBanner == null)
            {
                var canvas = caption.GetComponentInParent<Canvas>();
                var plate = OneLastTime.UI.MenuKit.NewImage(canvas.transform, "Phase Banner", null, new Color(.04f, .045f, .04f, .88f));
                plate.raycastTarget = false;
                plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = plate.rectTransform.pivot = new Vector2(.5f, .8f);
                plate.rectTransform.sizeDelta = new Vector2(740, 76);
                plate.rectTransform.anchoredPosition = Vector2.zero;
                phaseBanner = plate.gameObject.AddComponent<CanvasGroup>();
                phaseBanner.blocksRaycasts = false;
                phaseLabel = OneLastTime.UI.MenuKit.NewText(plate.transform, "Phase", text, 25, new Color(1f, .76f, .4f));
                phaseLabel.font = OneLastTime.UI.MenuKit.CombatFont;
                phaseLabel.enableAutoSizing = true;
                phaseLabel.fontSizeMin = 14; phaseLabel.fontSizeMax = 25;
                OneLastTime.UI.MenuKit.Stretch(phaseLabel.rectTransform);
                phaseLabel.rectTransform.offsetMin = new Vector2(16, 6);
                phaseLabel.rectTransform.offsetMax = new Vector2(-16, -6);
            }
            phaseLabel.text = text;
            phaseBannerTime = 1.8f;
        }

        private void FrameFight(bool snap)
        {
            Vector3 player = barrage.boss.player.transform.position;
            Vector3 boss = barrage.boss.transform.position;
            Bounds floor = arenaFloor.bounds;
            if (chargingSlash && !touring)
            {
                float blend = 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime);
                float strength = Mathf.SmoothStep(0, 1, chargeProgress);
                duelCamera.orthographicSize = Mathf.Lerp(duelCamera.orthographicSize, chargeBaseSize * (1f - .18f * strength), blend);
                var target = barrage.boss.player.GetComponent<Collider2D>().bounds.center + Vector3.up * 1.3f;
                target.z = transform.position.z;
                target = Vector3.Lerp(chargeBasePosition, target, .2f * strength);
                var position = Vector3.SmoothDamp(transform.position, target, ref cameraVelocity, .18f, Mathf.Infinity, Time.unscaledDeltaTime);
                float chargeShake = .012f + .09f * chargeProgress * chargeProgress;
                position += new Vector3(Mathf.Sin(Time.unscaledTime * 91f), Mathf.Cos(Time.unscaledTime * 117f), 0) * chargeShake;
                transform.position = position;
                return;
            }
            float aspect = Mathf.Max(0.1f, duelCamera.aspect);
            float leftFighter = Mathf.Min(player.x, boss.x);
            float rightFighter = Mathf.Max(player.x, boss.x);
            float center = (leftFighter + rightFighter) * 0.5f;
            float bias = 0f;
            if (touring && page < Captions.Length)
            {
                int stage = page;
                bias = stage == 3 ? Mathf.Lerp(center, player.x, 0.22f) - center :
                    Mathf.Lerp(center, boss.x, 0.08f + stage * 0.045f) - center;
            }

            float fighterHalfWidth = (rightFighter - leftFighter) * 0.5f + Mathf.Abs(bias) + 5f;
            float fighterHeight = Mathf.Max(player.y, boss.y) - floor.max.y;
            float pulse = Mathf.Sin(Mathf.PI * Mathf.Clamp01(shieldBreakBeat / 1.2f));
            float slashZoom = Mathf.Min(Mathf.Clamp01((1.7f - dashSlashBeat) / .18f), Mathf.Clamp01(dashSlashBeat / .45f));
            float parryZoom = Mathf.Min(Mathf.Clamp01((.75f - perfectParryBeat) / .08f), Mathf.Clamp01(perfectParryBeat / .3f));
            float minimumSize = touring ? 10.1f : 11.2f * (1f - Mathf.Max(Mathf.Max(pulse * .38f, slashZoom * .44f), parryZoom * .35f));
            if (barrage.boss.IsDead) minimumSize *= .82f;
            float size = Mathf.Max(minimumSize, fighterHalfWidth / aspect, (fighterHeight + 3.5f) / 1.45f);
            float dt = Time.unscaledDeltaTime;
            duelCamera.orthographicSize = snap ? size : Mathf.Max(fighterHalfWidth / aspect,
                Mathf.Lerp(duelCamera.orthographicSize, size, 1f - Mathf.Exp(-5f * dt)));

            float halfWidth = duelCamera.orthographicSize * aspect;
            float edge = Mathf.Min(halfWidth, floor.extents.x);
            float x = Mathf.Clamp(center + bias, floor.min.x + edge, floor.max.x - edge);
            float spareWidth = Mathf.Max(0f, halfWidth - (rightFighter - leftFighter) * 0.5f - 2.5f);
            Vector3 desired = new Vector3(x, floor.max.y + duelCamera.orthographicSize * 0.60f, transform.position.z);
            Vector3 next = snap ? desired : Vector3.SmoothDamp(transform.position, desired, ref cameraVelocity,
                0.22f, Mathf.Infinity, dt);
            next.x = Mathf.Clamp(next.x, center - spareWidth, center + spareWidth);
            float shake = Mathf.Clamp01((perfectParryBeat - .5f) / .25f) * .2f;
            shake = Mathf.Max(shake, Mathf.Clamp01(dashImpactBeat / .24f) * .22f);
            next += new Vector3(Mathf.Sin(Time.unscaledTime * 85f), Mathf.Cos(Time.unscaledTime * 103f), 0) * shake;
            transform.position = next;
        }

        private void FinishIntro()
        {
            if (!touring) return;
            touring = false;
            if (barrage && barrage.boss) barrage.boss.ReleaseIntroHold();
            if (!OneLastTime.GameInput.Blocked) Time.timeScale = gameplayTimeScale;
            if (playerMovement) playerMovement.canMove = movementWasAllowed;
            if (playerAttack) playerAttack.enabled = attackWasEnabled;
            SetFocus(null);
            if (introGroup) introGroup.SetActive(false);
        }

        private void OnDisable()
        {
            if (!duelCamera) return;
            FinishIntro();
            duelCamera.orthographicSize = initialSize;
            if (cameraFollow) cameraFollow.enabled = followWasEnabled;
        }


        private void Update()
        {
            var boss = barrage.boss;
            var shield = boss.shield;
            float healthRatio = boss.CurrentHealth / Mathf.Max(1f, boss.MaxHealth);
            if (healthRatio < previousHealth) damageTrailDelay = .35f;
            if (healthRatio > previousHealth) trailingHealth = healthRatio;
            previousHealth = healthRatio;
            float delta = OneLastTime.UI.GameMenu.GameplayDeltaTime;
            damageTrailDelay = Mathf.Max(0, damageTrailDelay - delta);
            if (damageTrailDelay <= 0) trailingHealth = Mathf.MoveTowards(trailingHealth, healthRatio, delta * .7f);
            ResizeFill(healthTrail, healthWidth, trailingHealth);
            healthBar.color = Color.Lerp(healthColor, Color.white, Mathf.Clamp01(damageTrailDelay / .35f) * .4f);
            ResizeFill(healthBar, healthWidth, healthRatio);
            ResizeFill(jadeBar, jadeWidth, shield.Durability / shield.MaxDurability);
            jadeBar.color = new Color(.45f, .8f, .6f);
            shieldStatus.text = boss.IsDead ? "YAMI DEFEATED" : shield.IsBroken ? "EXPOSED - J / CHARGE L / PERFECT PARRY" : "PHASE " + boss.Phase + " - ARMOR DEFLECTS L";
            crest.sprite = shield.IsBroken ? brokenShieldIcon : shieldIcon;
            crest.color = new Color(1, 1, 1, 0.72f + 0.28f * Mathf.Cos(Time.time * 3));
            throwsRemaining.text = Mathf.CeilToInt(shield.Durability / Mathf.Max(1, shield.useBossDurability ? shield.bossShurikenDamage : 1)) + " hits";
            slashesRemaining.text = "L: " + YamiDashSlash.ChargeSeconds.ToString("0.#") + " SECOND CHARGE - " + boss.katanaSlashDamage + " DAMAGE";
            rocketWarning.enabled = barrage.WarningActive && !OneLastTime.GameInput.Blocked;
            rocketWarning.color = Color.Lerp(new Color(1f, 0.66f, 0.28f), new Color(1f, 0.95f, 0.82f),
                Mathf.PingPong(Time.unscaledTime * 4f, 1f));
            if (!touring) return;

            int stage = Mathf.Min(page, Captions.Length - 1);
            caption.text = page == Captions.Length ? string.Empty : Captions[stage] +
                (stage == Captions.Length - 1 ? "\n<size=20>ENTER TO START / SPACE TO SKIP</size>" : "\n<size=20>ENTER TO CONTINUE / SPACE TO SKIP</size>");
            introIcon.sprite = stage == 0 || stage == 4 ? slashIcon : stage == 3 ? shurikenIcon : crest.sprite;
            Graphic focus = stage == 0 ? (Graphic)healthBar : stage == 1 ? jadeBar :
                stage == 2 ? crest : stage == 3 ? (Graphic)throwsRemaining : slashesRemaining;
            SetFocus(focus);
            float slideTime = page == Captions.Length ? Outro - pageElapsed : introElapsed;
            float edge = Mathf.SmoothStep(0, 1, slideTime / Outro);
            topSlide.anchoredPosition = Vector2.up * topSlide.rect.height * (0.5f - edge);
            bottomSlide.anchoredPosition = Vector2.down * bottomSlide.rect.height * (0.5f - edge);
        }

        private Graphic focused;
        private Vector3 focusScale;

        private void SetFocus(Graphic graphic)
        {
            if (focused == graphic) return;
            if (focused) focused.rectTransform.localScale = focusScale;
            focused = graphic;
            if (!focused) return;
            focusScale = focused.rectTransform.localScale;
            focused.rectTransform.localScale = new Vector3(focusScale.x, focusScale.y * 1.25f, focusScale.z);
        }

        private static void ResizeFill(RawImage fill, float fullWidth, float fraction)
        {
            RectTransform rect = fill.rectTransform;
            float width = Mathf.MoveTowards(rect.rect.width, fullWidth * Mathf.Clamp01(fraction),
                fullWidth * 3.5f * Time.unscaledDeltaTime);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            // Crop the texture with the fill so segment dividers stay fixed as it drains.
            fill.uvRect = new Rect(0f, 0f, fullWidth > 0f ? width / fullWidth : 0f, 1f);
        }

    }
}
