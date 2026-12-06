using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using OneLastTime.UI;

namespace OneLastTime.Player
{
    public sealed class PlayerHealing : MonoBehaviour
    {
        [SerializeField] private Texture2D healingSheet;
        [SerializeField] private Sprite itemIcon;
        [SerializeField] private Sprite fullHealthNotice;
        [SerializeField] private float duration = 1.2f;
        public static int Count => PlayerProgression.Medicine;
        public Sprite Icon => itemIcon;
        public bool IsHealing { get; private set; }
        private PlayerMovement movement;
        private PlayerAttack attack;
        private PlayerHealth health;
        private Level3Bamboo.BambooPlayerController bamboo;
        private Animator animator;
        private SpriteRenderer artwork;
        private Sprite oldSprite;
        private Sprite[] frames;
        private bool oldAnimator;
        private float elapsed, nextMote;
        private Canvas noticeCanvas;
        private CanvasGroup noticeGroup;
        private RectTransform noticeRect;
        private Collider2D noticeBody;
        private float noticeRemaining;
        private const float NoticeDuration = 1.2f;

        public static void ResetInventory() { }
        public static bool WasCollected(string id) => PlayerProgression.WasCollected("gourd:" + id);
        public static bool Collect(string id) => PlayerProgression.CollectMedicine("gourd:" + id);

        private void Start()
        {
            movement = GetComponent<PlayerMovement>();
            attack = GetComponent<PlayerAttack>();
            health = GetComponent<PlayerHealth>();
            bamboo = GetComponent<Level3Bamboo.BambooPlayerController>();
            animator = GetComponent<Animator>();
            artwork = GetComponent<SpriteRenderer>();
            if (healingSheet != null)
            {
                frames = new Sprite[15];
                for (int i = 0; i < frames.Length; i++)
                    frames[i] = Sprite.Create(healingSheet, new Rect(i * 96, 0, 96, 96),
                        new Vector2(0.5f, 0.33f), 16f, 0, SpriteMeshType.FullRect);
            }
        }

        private bool NeedsHealing => bamboo != null
            ? !bamboo.IsDead && bamboo.Health < bamboo.maxHealth
            : health != null && !health.IsDead && health.CurrentHealth < health.MaxHealth;

        private void Update()
        {
            UpdateHealthNotice();
            if (OneLastTime.UI.GameMenu.IsPaused) return;
            bool healPressed = GameInput.Down(GameInput.Action.Heal);
            if (!IsHealing && healPressed && movement.isActiveAndEnabled && movement.canMove && !movement.CombatActionLocked &&
                !movement.IsDashing && !movement.IsParrying && !movement.IsClimbing &&
                (Count <= 0 || !NeedsHealing))
            {
                if (!NeedsHealing) ShowFullHealthNotice();
                else OneLastTime.Effects.ActionFeedback.Notice(transform.position + Vector3.up * 1.8f, "No medicine");
                return;
            }
            if (IsHealing)
            {
                if (!movement.canMove || movement.CombatActionLocked || !NeedsHealing)
                { Cancel(); return; }
                elapsed += Time.deltaTime;
                if (elapsed >= nextMote)
                {
                    nextMote = elapsed + 0.3f;
                    OneLastTime.Effects.ActionFeedback.Burst(transform.position + Vector3.up * 0.1f,
                        new Color(0.6f, 0.85f, 0.5f, 0.6f), 2);
                }
                if (elapsed >= duration)
                {
                    int before = bamboo != null ? bamboo.Health : health.CurrentHealth;
                    bool healed = bamboo != null ? bamboo.HealHalf() : health.HealHalf();
                    if (healed)
                    {
                        PlayerProgression.UseMedicine();
                        int restored = (bamboo != null ? bamboo.Health : health.CurrentHealth) - before;
                        OneLastTime.Effects.ActionFeedback.Burst(transform.position, new Color(0.6f, 0.9f, 0.4f), 10);
                        OneLastTime.Effects.ActionFeedback.Popup(transform.position + Vector3.up * 0.8f,
                            "+" + restored + " HP", new Color(0.7f, 1f, 0.5f));
                        OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.Checkpoint, 0.45f);
                    }
                    Cancel();
                }
                return;
            }
            if (frames == null || Count <= 0 || !NeedsHealing || !movement.isActiveAndEnabled || !movement.canMove ||
                movement.CombatActionLocked || movement.IsDashing || movement.IsParrying ||
                movement.IsClimbing || !movement.IsGrounded || GameInput.Blocked || Time.timeScale <= 0f ||
                (attack != null && attack.IsAttacking) || !healPressed) return;
            elapsed = 0f;
            nextMote = 0.15f;
            IsHealing = true;
            oldSprite = artwork.sprite;
            oldAnimator = animator != null && animator.enabled;
            if (oldAnimator) animator.enabled = false;
        }

        private void LateUpdate()
        {
            if (IsHealing) artwork.sprite = frames[Mathf.Min(frames.Length - 1, (int)(elapsed / duration * frames.Length))];
            PositionHealthNotice();
        }

        public void Cancel()
        {
            if (!IsHealing) return;
            IsHealing = false;
            if (artwork != null) artwork.sprite = oldSprite;
            if (animator != null && oldAnimator) animator.enabled = true;
        }

        private void ShowFullHealthNotice()
        {
            if (fullHealthNotice == null)
            {
                OneLastTime.Effects.ActionFeedback.Notice(transform.position + Vector3.up * 1.8f, "Health is full");
                return;
            }
            if (noticeCanvas == null)
            {
                noticeCanvas = new GameObject("HealingNotice", typeof(RectTransform), typeof(Canvas),
                    typeof(CanvasScaler), typeof(CanvasGroup)).GetComponent<Canvas>();
                noticeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                noticeCanvas.sortingOrder = 40;
                var scaler = noticeCanvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                noticeGroup = noticeCanvas.GetComponent<CanvasGroup>();
                noticeGroup.blocksRaycasts = false;
                noticeGroup.interactable = false;
                var banner = MenuKit.NewImage(noticeCanvas.transform, "BrushSmear", fullHealthNotice, new Color(0, 0, 0, 0.5f));
                noticeRect = banner.rectTransform;
                noticeRect.anchorMin = noticeRect.anchorMax = Vector2.one * 0.5f;
                noticeRect.pivot = Vector2.one * 0.5f;
                noticeRect.sizeDelta = new Vector2(410, 88);
                var message = MenuKit.NewText(noticeRect, "Message", "Health is full", 32,
                    new Color32(255, 249, 234, 255), TextAlignmentOptions.Center);
                MenuKit.Stretch(message.rectTransform);
                message.rectTransform.offsetMin = new Vector2(28, 8);
                message.rectTransform.offsetMax = new Vector2(-28, -8);
                message.enableWordWrapping = false;
                message.enableAutoSizing = true;
                message.fontSizeMin = MenuKit.UsesPressStart ? 14 : 24;
                message.fontSizeMax = MenuKit.UsesPressStart ? 21 : 32;
            }
            // Refresh the same banner instead of stacking notices when H is pressed repeatedly.
            bool alreadyVisible = noticeRemaining > 0f;
            noticeRemaining = alreadyVisible ? NoticeDuration - 0.12f : NoticeDuration;
            noticeCanvas.enabled = true;
            if (!alreadyVisible) noticeGroup.alpha = 0f;
            if (noticeBody == null) noticeBody = GetComponent<Collider2D>();
            PositionHealthNotice();
        }

        private void UpdateHealthNotice()
        {
            if (noticeCanvas == null || noticeRemaining <= 0f) return;
            noticeRemaining = Mathf.Max(0f, noticeRemaining - GameMenu.GameplayDeltaTime);
            float appear = Mathf.Clamp01((NoticeDuration - noticeRemaining) / 0.12f);
            noticeGroup.alpha = Mathf.Min(appear, Mathf.Clamp01(noticeRemaining / 0.18f));
            if (noticeRemaining <= 0f) noticeCanvas.enabled = false;
        }

        private void PositionHealthNotice()
        {
            if (noticeCanvas == null || noticeRemaining <= 0f) return;
            var camera = Camera.main;
            if (camera == null) { noticeCanvas.enabled = false; return; }
            Vector3 head = noticeBody != null
                ? new Vector3(noticeBody.bounds.center.x, noticeBody.bounds.max.y, transform.position.z)
                : transform.position + Vector3.up * 1.5f;
            Vector3 screen = camera.WorldToScreenPoint(head);
            noticeCanvas.enabled = screen.z > 0;
            if (!noticeCanvas.enabled) return;
            var canvasRect = (RectTransform)noticeCanvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var position);
            float appear = Mathf.Clamp01((NoticeDuration - noticeRemaining) / 0.12f);
            position.y += noticeRect.sizeDelta.y * 0.5f + Mathf.Lerp(8, 14, appear);
            float marginX = noticeRect.sizeDelta.x * 0.5f + 8;
            float marginY = noticeRect.sizeDelta.y * 0.5f + 8;
            position.x = Mathf.Clamp(position.x, canvasRect.rect.xMin + marginX, canvasRect.rect.xMax - marginX);
            position.y = Mathf.Clamp(position.y, canvasRect.rect.yMin + marginY, canvasRect.rect.yMax - marginY);
            noticeRect.anchoredPosition = position;
        }

        private void OnDisable()
        {
            Cancel();
            noticeRemaining = 0f;
            if (noticeCanvas != null) noticeCanvas.enabled = false;
        }
        private void OnDestroy()
        {
            if (noticeCanvas != null) Destroy(noticeCanvas.gameObject);
            if (frames != null) foreach (var frame in frames) Destroy(frame);
        }
    }
}
