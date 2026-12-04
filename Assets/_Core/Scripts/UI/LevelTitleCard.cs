using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    // Plays the pixel-art level title as a sprite sheet animation:
    // dither fade-in frames, a gold shine pass while it holds, then dither fade-out frames.
    public class LevelTitleCard : MonoBehaviour
    {
        public static LevelTitleCard Instance { get; private set; }

        [Header("UI References")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform containerRect;
        [SerializeField] private TextMeshProUGUI titleText;

        [Header("Sprite Sheet")]
        [SerializeField] private Sprite[] introFrames;
        [SerializeField] private Sprite[] shineFrames;
        [SerializeField] private Sprite[] outroFrames;
        [SerializeField] private float framesPerSecond = 10f;
        [SerializeField] private float displayWidth = 980f;

        [Header("Audio")]
        [SerializeField] private AudioClip soundEffect;
        [Range(0f, 1f)]
        [SerializeField] private float soundVolume = 0.75f;

        [Header("Timing")]
        [SerializeField] private float holdBeforeShine = 0.8f;
        [SerializeField] private float holdAfterShine = 1.6f;

        private Coroutine activeRoutine;
        private AudioSource audioSource;
        private Image titleImage;

        void Awake()
        {
            if (Instance == null) Instance = this;

            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (containerRect == null) containerRect = GetComponent<RectTransform>();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
            }
            if (titleText != null) titleText.gameObject.SetActive(false);

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }

            var go = new GameObject("Title Sprite", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            titleImage = go.GetComponent<Image>();
            titleImage.raycastTarget = false;
            titleImage.preserveAspect = true;
            titleImage.enabled = false;

            var first = introFrames != null && introFrames.Length > 0 ? introFrames[0] : null;
            float aspect = first != null ? first.rect.height / first.rect.width : 0.34f;
            rect.sizeDelta = new Vector2(displayWidth, displayWidth * aspect);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // the title is baked into the sprite sheet, so any text passed in is ignored
        public void PlayTitle(string customText = null)
        {
            if (activeRoutine != null) StopCoroutine(activeRoutine);
            activeRoutine = StartCoroutine(TitleRoutine());
        }

        IEnumerator TitleRoutine()
        {
            if (soundEffect != null && audioSource != null) audioSource.PlayOneShot(soundEffect, soundVolume);
            if (canvasGroup != null) canvasGroup.alpha = 1f;
            titleImage.enabled = true;

            yield return PlayFrames(introFrames);
            yield return new WaitForSeconds(holdBeforeShine);
            yield return PlayFrames(shineFrames);
            if (introFrames != null && introFrames.Length > 0) titleImage.sprite = introFrames[introFrames.Length - 1];
            yield return new WaitForSeconds(holdAfterShine);
            yield return PlayFrames(outroFrames);

            titleImage.enabled = false;
            if (canvasGroup != null) canvasGroup.alpha = 0f;
            activeRoutine = null;
        }

        IEnumerator PlayFrames(Sprite[] frames)
        {
            if (frames == null) yield break;
            float delay = 1f / Mathf.Max(1f, framesPerSecond);
            foreach (var frame in frames)
            {
                if (frame != null) titleImage.sprite = frame;
                yield return new WaitForSeconds(delay);
            }
        }
    }
}
