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
        private const float PageDuration = 5f;
        private const float Outro = 0.4f;
        private static readonly string[] Captions = {
            "Red shows Yami’s remaining health.",
            "Jade shows how much shield is left.",
            "The broken crest means Yami is exposed.",
            "E picks up a shuriken. B throws it. Three hits break the shield.",
            "When the shield breaks, move close and press J to attack. K parries; Left Ctrl dashes."
        };

        [SerializeField] private RawImage healthBar, jadeBar;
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
            FrameFight(false);
        }

        private void FrameFight(bool snap)
        {
            Vector3 player = barrage.boss.player.transform.position;
            Vector3 boss = barrage.boss.transform.position;
            Bounds floor = arenaFloor.bounds;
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
            float minimumSize = touring ? 10.1f : 11.2f;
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
            ResizeFill(healthBar, healthWidth, boss.CurrentHealth / Mathf.Max(1f, boss.MaxHealth));
            ResizeFill(jadeBar, jadeWidth, shield.Durability / Mathf.Max(1, shield.useBossDurability ? shield.bossDurability : shield.bombHitsRequired));
            shieldStatus.text = boss.IsDead ? "YAMI DEFEATED" : shield.IsBroken ? "SHIELD BROKEN" : "JADE SHIELD";
            crest.sprite = shield.IsBroken ? brokenShieldIcon : shieldIcon;
            crest.color = new Color(1, 1, 1, 0.72f + 0.28f * Mathf.Cos(Time.time * 3));
            throwsRemaining.text = Mathf.CeilToInt(shield.Durability / Mathf.Max(1, shield.useBossDurability ? shield.bossShurikenDamage : 1)) + " hits";
            slashesRemaining.text = Mathf.CeilToInt(boss.CurrentHealth) + " HP";
            rocketWarning.enabled = barrage.WarningActive && !OneLastTime.GameInput.Blocked;
            rocketWarning.color = Color.Lerp(new Color(1f, 0.66f, 0.28f), new Color(1f, 0.95f, 0.82f),
                Mathf.PingPong(Time.unscaledTime * 4f, 1f));
            if (!touring) return;

            int stage = Mathf.Min(page, Captions.Length - 1);
            caption.text = page == Captions.Length ? string.Empty : Captions[stage] +
                (stage == Captions.Length - 1 ? "\n<size=20>ENTER TO START</size>" : "\n<size=20>ENTER TO CONTINUE</size>");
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
