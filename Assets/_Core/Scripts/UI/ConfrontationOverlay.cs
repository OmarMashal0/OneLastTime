using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace OneLastTime.UI
{
    public class ConfrontationOverlay : MonoBehaviour
    {
        public static ConfrontationOverlay Instance { get; private set; }
        public static bool SpaceAdvancesDialogue => Instance != null
            && (Instance.advanceOwner != null || Instance.lastSpaceFrame == Time.frameCount);

        [Header("UI Elements")]
        [SerializeField] private CanvasGroup vignetteCanvasGroup;
        private CanvasGroup subtitleCanvasGroup;
        private TextMeshProUGUI subtitleText;
        [SerializeField] private Sprite ryuPortrait;
        [SerializeField] private Sprite ryuDialogueArtwork;
        [SerializeField] private Sprite[] ryuDialogueFrames;
        [SerializeField] private Font ryuDialogueTypeface;
        [SerializeField] private Sprite villagerDialogueArtwork;
        [SerializeField] private TMP_FontAsset dialogueFont;
        [SerializeField] private TMP_FontAsset speakerFont;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip wordAppearClip;
        [SerializeField] private AudioClip wordFinalClimaxClip;

        public AudioSource OverlayAudioSource { get => audioSource; set => audioSource = value; }
        public AudioClip WordAppearClip { get => wordAppearClip; set => wordAppearClip = value; }
        public AudioClip WordFinalClimaxClip { get => wordFinalClimaxClip; set => wordFinalClimaxClip = value; }
        public bool SuppressMovementLockLetterbox { get; set; }
        // extra bar height for big moments: the bars creep in slowly while this is on and snap back fast when it goes off
        public bool DramaticLetterbox { get; set; }

        private GameObject advanceButton;
        private GameObject parryPrompt;
        private RectTransform parryTop;
        private RectTransform parryBottom;
        private readonly RectTransform[] parryFaces = new RectTransform[2];
        private CanvasGroup parryFade;
        private Image parryFlash;
        private Coroutine parryAnimation;
        private Image advanceBackground;
        private TextMeshProUGUI advanceLabel;
        private object advanceOwner;
        private bool advanceClicked;
        private int lastSpaceFrame = -1;
        private RectTransform topRail;
        private RectTransform bottomRail;
        private RectTransform dialogueCard;
        private RectTransform plainCard;
        private RectTransform illustratedCard;
        private Image illustratedArtwork;
        private AspectRatioFitter illustratedFit;
        private TextMeshProUGUI illustratedName;
        [SerializeField] private Canvas dialogueCanvas;
        private TextMeshProUGUI speakerName;
        private TextMeshProUGUI plainLine;
        private TextMeshProUGUI illustratedLine;
        private TMP_FontAsset pressStartFont;
        private TMP_FontAsset illustratedTitleFont;
        private TMP_FontAsset illustratedBodyFont;
        private bool playingRyuPortrait;
        private float portraitElapsed;
        private Image speakerPortrait;
        private MonoBehaviour ambientSpeaker;
        private PlayerMovement player;
        private float letterboxAmount;
        private float dramaticAmount;
        private float revealCount;
        private float revealRate = CharactersPerSecond;
        private Coroutine dialogueRoutine;
        private int lineCharacters;
        private const float CharactersPerSecond = 76f;
        private const float PortraitFramesPerSecond = 7f;

        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            if (vignetteCanvasGroup != null)
            {
                vignetteCanvasGroup.alpha = 0f;
                vignetteCanvasGroup.blocksRaycasts = false;
            }

            if (subtitleCanvasGroup != null)
            {
                subtitleCanvasGroup.alpha = 0f;
                subtitleCanvasGroup.blocksRaycasts = false;
            }

            if (dialogueCanvas != null)
            {
                if (ryuDialogueTypeface != null)
                {
                    pressStartFont = TMP_FontAsset.CreateFontAsset(ryuDialogueTypeface);
                    if (HasUsableAtlas(pressStartFont) && HasUsableAtlas(TMP_Settings.defaultFontAsset))
                        pressStartFont.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>
                        {
                            TMP_Settings.defaultFontAsset
                        };
                }
                BuildPresentation();
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                }
            }
        }

        void LateUpdate()
        {
            if (topRail == null) return;
            if (player == null) player = FindObjectOfType<PlayerMovement>();
            // a movement lock only means a cutscene when the screen is not fading and ryu is not dying
            bool screenFading = ScreenFader.Instance != null && ScreenFader.Instance.IsVisible;
            var health = player != null ? player.GetComponent<OneLastTime.Player.PlayerHealth>() : null;
            bool cinematicLock = player != null && !player.canMove && !SuppressMovementLockLetterbox
                && !screenFading && (health == null || !health.IsDead);
            bool inScene = cinematicLock || advanceOwner != null
                || (subtitleCanvasGroup != null && subtitleCanvasGroup.alpha > 0.01f);
            letterboxAmount = Mathf.MoveTowards(letterboxAmount, inScene ? 1f : 0f, OneLastTime.UI.GameMenu.GameplayDeltaTime * 4.8f);
            dramaticAmount = Mathf.MoveTowards(dramaticAmount, DramaticLetterbox ? 1f : 0f, OneLastTime.UI.GameMenu.GameplayDeltaTime * (DramaticLetterbox ? 0.4f : 3.5f));
            float height = Mathf.SmoothStep(0f, 0.112f, letterboxAmount) + Mathf.SmoothStep(0f, 0.11f, dramaticAmount);
            topRail.anchorMin = new Vector2(0f, 1f - height);
            bottomRail.anchorMax = new Vector2(1f, height);

            if (playingRyuPortrait && ryuDialogueFrames != null && ryuDialogueFrames.Length > 0)
            {
                bool dialogueVisible = subtitleCanvasGroup.alpha > 0.01f;
                portraitElapsed = dialogueVisible ? portraitElapsed + OneLastTime.UI.GameMenu.GameplayDeltaTime : 0f;
                int frame = (int)(portraitElapsed * PortraitFramesPerSecond) % ryuDialogueFrames.Length;
                Sprite sprite = ryuDialogueFrames[frame];
                if (sprite != null && illustratedArtwork.sprite != sprite) illustratedArtwork.sprite = sprite;
            }
        }

        void OnDestroy()
        {
            if (pressStartFont == null) return;
            if (pressStartFont.material != null) Destroy(pressStartFont.material);
            if (pressStartFont.atlasTextures != null)
            {
                foreach (var atlas in pressStartFont.atlasTextures)
                {
                    if (atlas != null) Destroy(atlas);
                }
            }
            Destroy(pressStartFont);
        }

        private void BuildPresentation()
        {
            var canvas = (RectTransform)dialogueCanvas.transform;
            var fallbackFont = TMP_Settings.defaultFontAsset;
            var titleFont = HasUsableAtlas(speakerFont) ? speakerFont
                : subtitleText != null && HasUsableAtlas(subtitleText.font) ? subtitleText.font : fallbackFont;
            var bodyFont = HasUsableAtlas(dialogueFont) ? dialogueFont : fallbackFont;
            if (MenuKit.UsesPressStart) { titleFont = MenuKit.CombatFont; bodyFont = MenuKit.CombatFont; }
            illustratedTitleFont = titleFont;
            illustratedBodyFont = bodyFont;
            var ink = new Color32(49, 33, 31, 255);
            var brass = new Color32(173, 126, 81, 255);
            var rail = new Color32(12, 9, 13, 255);
            topRail = CreateImage("Top Cinema Rail", canvas, Vector2.up, Vector2.one, Vector2.zero, Vector2.zero, rail).rectTransform;
            bottomRail = CreateImage("Bottom Cinema Rail", canvas, Vector2.zero, Vector2.right, Vector2.zero, Vector2.zero, rail).rectTransform;
            CreateImage("Top Rail Edge", topRail, Vector2.zero, Vector2.right, Vector2.zero,
                new Vector2(0f, 2f), new Color32(110, 75, 58, 175));
            CreateImage("Bottom Rail Edge", bottomRail, Vector2.up, Vector2.one, new Vector2(0f, -2f),
                Vector2.zero, new Color32(110, 75, 58, 175));

            dialogueCard = CreateRect("Parchment Dialogue", canvas, new Vector2(0.21f, 0.112f),
                new Vector2(0.79f, 0.112f), new Vector2(0f, 10f), new Vector2(0f, 172f));
            subtitleCanvasGroup = dialogueCard.gameObject.AddComponent<CanvasGroup>();
            subtitleCanvasGroup.alpha = 0f;
            subtitleCanvasGroup.blocksRaycasts = true;
            plainCard = CreateRect("Dialogue Without Illustration", dialogueCard, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            CreateImage("Ink Shadow", plainCard, Vector2.zero, Vector2.one, new Vector2(-4f, -7f),
                new Vector2(4f, 0f), new Color32(31, 21, 23, 210));
            CreateImage("Brass Rim", plainCard, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, brass);
            CreateImage("Paper", plainCard, Vector2.zero, Vector2.one, new Vector2(4f, 4f),
                new Vector2(-4f, -4f), new Color32(245, 228, 193, 255));
            CreateImage("Paper Rule", plainCard, new Vector2(0f, 0.77f), new Vector2(1f, 0.77f),
                new Vector2(148f, 0f), new Vector2(-22f, 1f), new Color32(175, 129, 87, 155));
            CreateImage("Portrait Backplate", plainCard, Vector2.zero, Vector2.up, new Vector2(12f, 12f),
                new Vector2(126f, -12f), new Color32(82, 50, 46, 255));
            speakerPortrait = CreateImage("Speaker Portrait", plainCard, Vector2.zero, Vector2.up,
                new Vector2(23f, 20f), new Vector2(115f, -20f), Color.white);
            speakerPortrait.preserveAspect = true;

            speakerName = CreateText("Speaker", plainCard, new Vector2(0f, 0.77f), Vector2.one,
                new Vector2(148f, 1f), new Vector2(-24f, -3f), titleFont, 27f, new Color32(116, 62, 46, 255));
            speakerName.characterSpacing = 5f;
            plainLine = CreateText("Line", plainCard, Vector2.zero, new Vector2(1f, 0.76f),
                new Vector2(148f, 48f), new Vector2(-30f, -6f), bodyFont, 33f, ink);
            StyleLine(plainLine);
            if (ryuDialogueArtwork != null || villagerDialogueArtwork != null)
            {
                illustratedArtwork = CreateImage("Illustrated Dialogue", dialogueCard, Vector2.zero, Vector2.right,
                    Vector2.zero, Vector2.zero, Color.white);
                illustratedCard = illustratedArtwork.rectTransform;
                illustratedCard.pivot = new Vector2(0.5f, 0f);
                illustratedFit = illustratedArtwork.gameObject.AddComponent<AspectRatioFitter>();
                illustratedFit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
                illustratedName = CreateText("Illustrated Speaker", illustratedCard, new Vector2(0.39f, 0.51f), new Vector2(0.86f, 0.61f),
                    Vector2.zero, Vector2.zero, titleFont, 31f, new Color32(113, 53, 44, 255));
                illustratedName.characterSpacing = 5f;
                illustratedLine = CreateText("Illustrated Line", illustratedCard, new Vector2(0.39f, 0.30f), new Vector2(0.89f, 0.50f),
                    Vector2.zero, Vector2.zero, bodyFont, 33f, ink);
                StyleLine(illustratedLine);
            }
            SetSpeaker("RYU", ryuPortrait);
        }

        private static bool HasUsableAtlas(TMP_FontAsset font)
        {
            if (font == null || font.material == null) return false;
            var atlases = font.atlasTextures;
            if (atlases == null || atlases.Length == 0 || atlases[0] == null) return false;

            return atlases[0].width > 0 ||
                (font.atlasPopulationMode == AtlasPopulationMode.Dynamic
                    && font.sourceFontFile != null && atlases[0].isReadable);
        }

        private static void StyleLine(TextMeshProUGUI line)
        {
            line.enableAutoSizing = true;
            line.fontSizeMin = MenuKit.UsesPressStart ? 14f : 22f;
            line.fontSizeMax = MenuKit.UsesPressStart ? 22f : 33f;
            line.alignment = TextAlignmentOptions.Left;
            line.useMaxVisibleDescender = false;
        }

        private static RectTransform CreateRect(string label, RectTransform parent, Vector2 low, Vector2 high,
            Vector2 insetLow, Vector2 insetHigh)
        {
            var rect = (RectTransform)new GameObject(label, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = low;
            rect.anchorMax = high;
            rect.offsetMin = insetLow;
            rect.offsetMax = insetHigh;
            return rect;
        }

        private static Image CreateImage(string label, RectTransform parent, Vector2 low, Vector2 high,
            Vector2 insetLow, Vector2 insetHigh, Color tint)
        {
            var image = CreateRect(label, parent, low, high, insetLow, insetHigh).gameObject.AddComponent<Image>();
            image.color = tint;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI CreateText(string label, RectTransform parent, Vector2 low, Vector2 high,
            Vector2 insetLow, Vector2 insetHigh, TMP_FontAsset font, float size, Color tint)
        {
            var text = CreateRect(label, parent, low, high, insetLow, insetHigh).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = MenuKit.UsesPressStart ? size * 0.65f : size;
            if (MenuKit.UsesPressStart) { text.enableAutoSizing = true; text.fontSizeMin = Mathf.Min(10, size * 0.65f); text.fontSizeMax = size * 0.65f; }
            text.color = tint;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            return text;
        }

        public IEnumerator FadeVignette(float targetAlpha, float duration)
        {
            if (vignetteCanvasGroup == null) yield break;

            targetAlpha *= 0.58f;
            float startAlpha = vignetteCanvasGroup.alpha;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                vignetteCanvasGroup.alpha = Mathf.SmoothStep(startAlpha, targetAlpha, elapsed / duration);
                yield return null;
            }

            vignetteCanvasGroup.alpha = targetAlpha;
        }

        // each step can carry its own voice clip: the clip plays as the text appears and the step lasts as long as the speech
        public IEnumerator PlayWordByWord(string[] steps, float[] pauses, System.Action onFinalWord, AudioClip[] voices = null)
        {
            if (subtitleText == null || subtitleCanvasGroup == null) yield break;

            ambientSpeaker = null;
            SetSpeaker("RYU", ryuPortrait);
            int priorCharacters = 0;

            for (int i = 0; i < steps.Length; i++)
            {
                SetDialogueLine(steps[i], priorCharacters);
                priorCharacters = lineCharacters;

                bool isFinalWord = (i == steps.Length - 1);
                AudioClip voice = (voices != null && i < voices.Length) ? voices[i] : null;

                if (voice != null)
                {
                    PlayVoice(voice);
                }
                else if (audioSource != null)
                {
                    if (isFinalWord)
                    {
                        if (wordFinalClimaxClip != null)
                        {
                            audioSource.pitch = 1.0f;
                            audioSource.PlayOneShot(wordFinalClimaxClip, 1.0f);
                        }
                    }
                    else
                    {
                        if (wordAppearClip != null)
                        {
                            audioSource.pitch = Random.Range(0.96f, 1.04f);
                            audioSource.PlayOneShot(wordAppearClip, 0.85f);
                        }
                    }
                }

                if (isFinalWord && onFinalWord != null)
                {
                    onFinalWord.Invoke();
                }

                float waitTime = (pauses != null && i < pauses.Length) ? pauses[i] : 0.35f;
                if (voice != null) waitTime = voice.length + ((pauses != null && i < pauses.Length) ? pauses[i] : 0.12f);
                yield return WaitForAdvance(waitTime);
            }
        }

        // shows one spoken line, revealing each word at the moment the voice says it; skipping cuts the voice and shows the rest
        public IEnumerator PlaySyncedLine(string[] words, float[] times, AudioClip voice)
        {
            if (subtitleText == null || subtitleCanvasGroup == null || words == null || words.Length == 0) yield break;

            ambientSpeaker = null;
            SetSpeaker("RYU", ryuPortrait);
            PlayVoice(voice);

            float clipLength = voice != null ? voice.length : words.Length * 0.35f;
            float t = 0f;
            int shown = 0;
            int firstFrame = Time.frameCount;
            bool skipped = false;
            ShowAdvanceButton(this);
            try
            {
                while (t < clipLength + 0.9f)
                {
                    int target = shown;
                    while (target < words.Length && (times == null || target >= times.Length ? (target + 1) * 0.35f : times[target]) <= t)
                        target++;
                    if (target != shown)
                    {
                        shown = target;
                        ShowWords(words, shown);
                    }

                    if (!GameMenu.IsPaused && Time.frameCount != firstFrame && ReferenceEquals(advanceOwner, this) &&
                        (Input.GetKeyDown(KeyCode.Space) || advanceClicked))
                    {
                        if (Input.GetKeyDown(KeyCode.Space)) lastSpaceFrame = Time.frameCount;
                        skipped = true;
                        break;
                    }

                    yield return null;
                    t += Time.deltaTime;
                }
            }
            finally
            {
                HideAdvanceButton(this);
            }

            if (skipped) StopVoice();
            ShowWords(words, words.Length);
            if (skipped) yield return new WaitForSeconds(0.35f);
        }

        void ShowWords(string[] words, int count)
        {
            subtitleText.text = "\"" + string.Join(" ", words, 0, count) + (count >= words.Length ? "\"" : "");
            subtitleText.maxVisibleCharacters = int.MaxValue;
            subtitleText.ForceMeshUpdate();
            revealCount = lineCharacters = subtitleText.textInfo.characterCount;
            subtitleCanvasGroup.alpha = 1f;
        }

        public void StopVoice()
        {
            if (voiceSource != null) voiceSource.Stop();
        }

        public static IEnumerator WaitForAdvance(float duration, KeyCode alternate = KeyCode.None,
            MonoBehaviour owner = null, System.Action onAdvance = null)
        {
            var overlay = Instance;
            object token = owner != null ? (object)owner : new object();
            if (overlay != null) overlay.ShowAdvanceButton(token);

            int firstFrame = Time.frameCount;
            try
            {
                float elapsed = 0f;
                while (GameMenu.IsPaused || elapsed < duration || (overlay != null && overlay.voiceSource != null && overlay.voiceSource.isPlaying))
                {
                    bool ownsPrompt = overlay == null || ReferenceEquals(overlay.advanceOwner, token);
                    if (!GameMenu.IsPaused && Time.frameCount != firstFrame && ownsPrompt)
                    {
                        bool space = Input.GetKeyDown(KeyCode.Space);
                        bool alternatePressed = alternate != KeyCode.None && Input.GetKeyDown(alternate);
                        if (space || alternatePressed || (overlay != null && overlay.advanceClicked))
                        {
                            if (space && overlay != null) overlay.lastSpaceFrame = Time.frameCount;
                            // skipping a line also cuts its voice
                            if (overlay != null && overlay.voiceSource != null) overlay.voiceSource.Stop();
                            onAdvance?.Invoke();
                            yield break;
                        }
                    }

                    yield return null;
                    elapsed += Time.deltaTime;
                }
            }
            finally
            {
                if (overlay != null) overlay.HideAdvanceButton(token);
            }
        }

        public void HideAdvanceButton(object owner)
        {
            if (!ReferenceEquals(advanceOwner, owner)) return;
            advanceOwner = null;
            advanceClicked = false;
            if (advanceButton != null) advanceButton.SetActive(false);
        }

        private void ShowAdvanceButton(object owner)
        {
            if (owner is MonoBehaviour && advanceOwner != null && !(advanceOwner is MonoBehaviour)) return;
            if (advanceButton == null) CreateAdvanceButton();
            advanceOwner = owner;
            advanceClicked = false;
            if (!(owner is MonoBehaviour) && subtitleCanvasGroup != null && subtitleCanvasGroup.alpha > 0.01f)
            {
                revealRate = Mathf.Max(CharactersPerSecond, lineCharacters / 1.3f);
            }
            if (advanceButton != null)
            {
                PositionAdvanceButton();
                advanceButton.SetActive(true);
            }
        }

        private void PositionAdvanceButton()
        {
            var rect = advanceButton.GetComponent<RectTransform>();
            bool hasCard = dialogueCard != null && subtitleCanvasGroup.alpha > 0.01f;
            bool illustrated = hasCard && illustratedCard != null && illustratedCard.gameObject.activeSelf;
            RectTransform parent = illustrated ? illustratedCard
                : hasCard ? plainCard : (RectTransform)dialogueCanvas.transform;
            rect.SetParent(parent, false);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchorMin = rect.anchorMax = illustrated ? new Vector2(0.88f, 0.185f)
                : new Vector2(1f, hasCard ? 0f : 0.034f);
            rect.anchoredPosition = illustrated ? Vector2.zero : new Vector2(-18f, hasCard ? 10f : 0f);
            rect.sizeDelta = new Vector2(150f, 38f);
            advanceBackground.color = hasCard ? Color.clear : new Color32(245, 228, 193, 255);
            advanceLabel.alignment = hasCard ? TextAlignmentOptions.Right : TextAlignmentOptions.Center;
        }

        public void ShowParryPrompt(bool visible)
        {
            if (parryAnimation != null) StopCoroutine(parryAnimation);
            parryAnimation = null;
            if (parryPrompt == null && visible && dialogueCanvas != null)
            {
                var rect = CreateRect("ParryKey", (RectTransform)dialogueCanvas.transform,
                    new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.65f),
                    new Vector2(-70f, -70f), new Vector2(70f, 70f));
                parryPrompt = rect.gameObject;
                parryFade = parryPrompt.AddComponent<CanvasGroup>();
                parryFade.blocksRaycasts = false;
                parryTop = CreateParryHalf(rect, true);
                parryBottom = CreateParryHalf(rect, false);
                parryFlash = CreateImage("CutFlash", rect, Vector2.one * 0.5f, Vector2.one * 0.5f,
                    new Vector2(-90f, -2f), new Vector2(90f, 2f), new Color32(255, 235, 173, 255));
            }
            if (parryPrompt == null) return;
            parryPrompt.SetActive(visible);
            if (!visible) return;

            parryFade.alpha = 1f;
            parryTop.anchoredPosition = parryBottom.anchoredPosition = Vector2.zero;
            parryTop.localRotation = parryBottom.localRotation = Quaternion.identity;
            parryFlash.gameObject.SetActive(false);
            parryPrompt.transform.localScale = Vector3.one;
            ((RectTransform)parryPrompt.transform).anchoredPosition = Vector2.zero;
            SetParryKeyPressed(false);
            parryAnimation = StartCoroutine(AnimateParryKeyPresses());
        }

        private RectTransform CreateParryHalf(RectTransform parent, bool top)
        {
            var half = CreateRect(top ? "TopHalf" : "BottomHalf", parent,
                new Vector2(0f, top ? 0.5f : 0f), new Vector2(1f, top ? 1f : 0.5f),
                Vector2.zero, Vector2.zero);
            half.gameObject.AddComponent<RectMask2D>();
            var key = CreateRect("Keycap", half, Vector2.zero, Vector2.one,
                new Vector2(0f, top ? -70f : 0f), new Vector2(0f, top ? 0f : 70f));
            CreateImage("Shadow", key, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color32(43, 27, 31, 255));
            var face = CreateRect("Face", key, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            parryFaces[top ? 0 : 1] = face;
            CreateImage("Rim", face, Vector2.zero, Vector2.one, new Vector2(4f, 8f), new Vector2(-4f, -4f),
                new Color32(169, 108, 64, 255));
            CreateImage("Paper", face, Vector2.zero, Vector2.one, new Vector2(8f, 14f), new Vector2(-8f, -8f),
                new Color32(244, 225, 184, 255));
            var font = HasUsableAtlas(pressStartFont) ? pressStartFont : TMP_Settings.defaultFontAsset;
            var label = CreateText("J", face, Vector2.zero, Vector2.one, new Vector2(0f, 6f), Vector2.zero,
                font, 58f, new Color32(54, 34, 35, 255));
            label.text = "J";
            label.alignment = TextAlignmentOptions.Center;
            return half;
        }

        private void SetParryKeyPressed(bool pressed)
        {
            foreach (var face in parryFaces)
            {
                if (face != null) face.anchoredPosition = pressed ? Vector2.down * 7f : Vector2.zero;
            }
        }

        private IEnumerator AnimateParryKeyPresses()
        {
            while (parryPrompt.activeSelf)
            {
                SetParryKeyPressed(true);
                yield return OneLastTime.UI.GameMenu.WaitGameplayRealtime(0.12f);
                SetParryKeyPressed(false);
                yield return OneLastTime.UI.GameMenu.WaitGameplayRealtime(0.18f);
            }
        }

        public void PressParryPrompt()
        {
            if (parryPrompt == null) return;
            if (parryAnimation != null) StopCoroutine(parryAnimation);
            parryAnimation = null;
            SetParryKeyPressed(true);
        }

        public void SliceParryPrompt()
        {
            if (parryPrompt == null || !parryPrompt.activeSelf) return;
            if (parryAnimation != null) StopCoroutine(parryAnimation);
            parryAnimation = StartCoroutine(SplitParryKey());
        }

        private IEnumerator SplitParryKey()
        {
            parryPrompt.transform.localScale = Vector3.one;
            ((RectTransform)parryPrompt.transform).anchoredPosition = Vector2.zero;
            parryFlash.gameObject.SetActive(true);
            for (float elapsed = 0f; elapsed < 0.35f; elapsed += OneLastTime.UI.GameMenu.GameplayDeltaTime)
            {
                float progress = elapsed / 0.35f;
                parryTop.anchoredPosition = new Vector2(18f, 100f) * progress;
                parryBottom.anchoredPosition = new Vector2(-18f, -100f) * progress;
                parryTop.localRotation = Quaternion.Euler(0f, 0f, progress * 14f);
                parryBottom.localRotation = Quaternion.Euler(0f, 0f, -progress * 14f);
                parryFade.alpha = 1f - progress;
                parryFlash.color = new Color(1f, 0.92f, 0.68f, Mathf.Clamp01(1f - progress * 5f));
                parryFlash.rectTransform.localScale = new Vector3(1f + progress * 3f, 1f, 1f);
                yield return null;
            }
            parryAnimation = null;
            parryPrompt.SetActive(false);
        }

        public void NextSentence()
        {
            advanceClicked = true;
        }

        private void CreateAdvanceButton()
        {
            if (subtitleText == null) return;
            Canvas canvas = dialogueCanvas;
            if (canvas == null) return;

            if (EventSystem.current == null && FindObjectOfType<EventSystem>() == null)
            {
                new GameObject("Dialogue Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            }

            advanceButton = new GameObject("Dialogue Advance", typeof(RectTransform), typeof(Image), typeof(Button));
            advanceButton.layer = canvas.gameObject.layer;
            var rect = advanceButton.GetComponent<RectTransform>();
            advanceBackground = advanceButton.GetComponent<Image>();
            var promptFont = HasUsableAtlas(pressStartFont) ? pressStartFont : subtitleText.font;
            advanceLabel = CreateText("Space Prompt", rect, Vector2.zero, Vector2.one, Vector2.zero,
                new Vector2(-6f, 0f), promptFont, 16f, new Color32(113, 53, 44, 255));
            advanceLabel.text = "SPACE  >";
            advanceLabel.raycastTarget = true;
            var button = advanceButton.GetComponent<Button>();
            button.targetGraphic = advanceLabel;
            var colors = button.colors;
            colors.highlightedColor = new Color32(255, 191, 153, 255);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(NextSentence);
        }

        public void ShowDirectSubtitle(string text)
        {
            ambientSpeaker = null;
            SetSpeaker("RYU", ryuPortrait);
            SetDialogueLine(text, 0);
            var clip = FindVoice(text);
            PlayVoice(clip);
            // the text types out at the pace of the voice, so both start and end together
            if (clip != null && lineCharacters > 0) revealRate = lineCharacters / Mathf.Max(0.3f, clip.length * 0.9f);
        }

        [System.Serializable]
        public class VoiceLine
        {
            [TextArea(1, 3)] public string text;
            public AudioClip clip;
        }

        [Header("Voice Acting")]
        [SerializeField] private VoiceLine[] voiceLines;
        [Range(0f, 1f)]
        [SerializeField] private float voiceVolume = 1f;
        private AudioSource voiceSource;

        // matches a spoken line to its subtitle, ignoring rich text tags, quotes and punctuation
        public AudioClip FindVoice(string text)
        {
            if (voiceLines == null || string.IsNullOrEmpty(text)) return null;
            string key = NormalizeLine(text);
            foreach (var line in voiceLines)
                if (line != null && line.clip != null && NormalizeLine(line.text) == key) return line.clip;
            return null;
        }

        static string NormalizeLine(string text)
        {
            text = System.Text.RegularExpressions.Regex.Replace(text ?? "", "<[^>]*>", "");
            var sb = new System.Text.StringBuilder();
            foreach (char c in text.ToLowerInvariant())
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        void PlayVoice(AudioClip clip)
        {
            if (clip == null) return;
            if (voiceSource == null)
            {
                // Ryu's thoughts play on their own child object so the "inside his head" filters
                // (a soft, close echo and a slight muffle) touch only the voice, not the UI sounds.
                var thought = new GameObject("Thought Voice");
                thought.transform.SetParent(transform, false);
                voiceSource = thought.AddComponent<AudioSource>();
                voiceSource.playOnAwake = false;
                voiceSource.spatialBlend = 0f;
                var muffle = thought.AddComponent<AudioLowPassFilter>();
                muffle.cutoffFrequency = 5200f;
                var echo = thought.AddComponent<AudioReverbFilter>();
                echo.reverbPreset = AudioReverbPreset.User;
                echo.dryLevel = 0f;
                echo.room = -1400f;
                echo.roomHF = -1800f;
                echo.decayTime = 1.1f;
                echo.reflectionsLevel = -600f;
                echo.reverbLevel = -500f;
                echo.diffusion = 100f;
                echo.density = 100f;
            }
            voiceSource.Stop();
            voiceSource.clip = clip;
            voiceSource.volume = voiceVolume * GameMenu.VoiceVolume;
            voiceSource.Play();
        }

        public bool TryShowAmbientSubtitle(string text, Sprite portrait, MonoBehaviour owner)
        {
            if (subtitleCanvasGroup == null || subtitleText == null) return false;
            if (subtitleCanvasGroup.alpha > 0.01f && ambientSpeaker != owner) return false;
            ambientSpeaker = owner;
            SetSpeaker("VILLAGERS", portrait);
            SetDialogueLine(text, 0);
            return true;
        }

        public void HideAmbientSubtitle(MonoBehaviour owner)
        {
            if (ambientSpeaker != owner) return;
            ambientSpeaker = null;
            StopVoice();
            subtitleCanvasGroup.alpha = 0f;
            revealCount = lineCharacters = 0;
            subtitleText.text = "";
        }

        private void SetSpeaker(string name, Sprite portrait)
        {
            bool isRyu = name == "RYU";
            Sprite art = isRyu ? ryuDialogueArtwork : villagerDialogueArtwork;
            bool hasIllustration = illustratedCard != null && art != null;
            if (!playingRyuPortrait || !isRyu) portraitElapsed = 0f;
            playingRyuPortrait = hasIllustration && isRyu;
            if (illustratedCard != null)
            {
                illustratedCard.gameObject.SetActive(hasIllustration);
                if (hasIllustration)
                {
                    illustratedArtwork.sprite = art;
                    illustratedFit.aspectRatio = art.rect.width / art.rect.height;
                    illustratedName.text = name;
                    bool usePixelFont = isRyu && HasUsableAtlas(pressStartFont);
                    illustratedName.font = usePixelFont ? pressStartFont : illustratedTitleFont;
                    illustratedName.fontSize = MenuKit.UsesPressStart ? 20f : 30f;
                    illustratedName.characterSpacing = usePixelFont ? 0f : 5f;
                    illustratedLine.font = usePixelFont ? pressStartFont : illustratedBodyFont;
                    illustratedLine.fontSizeMin = MenuKit.UsesPressStart ? 13f : 20f;
                    illustratedLine.fontSizeMax = MenuKit.UsesPressStart ? 20f : 30f;
                }
            }
            if (plainCard != null)
            {
                plainCard.gameObject.SetActive(!hasIllustration);
                subtitleText = hasIllustration ? illustratedLine : plainLine;
            }
            if (speakerName != null) speakerName.text = name;
            if (speakerPortrait != null)
            {
                speakerPortrait.sprite = portrait;
                speakerPortrait.enabled = portrait != null;
            }
        }

        private void SetDialogueLine(string text, int priorCharacters)
        {
            if (subtitleText == null || subtitleCanvasGroup == null) return;
            subtitleText.text = text;
            subtitleText.maxVisibleCharacters = int.MaxValue;
            subtitleText.ForceMeshUpdate();
            lineCharacters = subtitleText.textInfo.characterCount;
            revealCount = Mathf.Min(priorCharacters, lineCharacters);
            revealRate = CharactersPerSecond;
            subtitleText.maxVisibleCharacters = (int)revealCount;
            subtitleCanvasGroup.alpha = 1f;
            if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
            dialogueRoutine = StartCoroutine(TypeDialogue());
        }

        private IEnumerator TypeDialogue()
        {
            while (subtitleText != null && revealCount < lineCharacters)
            {
                yield return null;
                revealCount += OneLastTime.UI.GameMenu.GameplayDeltaTime * revealRate;
                subtitleText.maxVisibleCharacters = Mathf.Min(lineCharacters, (int)revealCount);
            }
            dialogueRoutine = null;
        }

        private void OnDisable()
        {
            ShowParryPrompt(false);
            if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
            dialogueRoutine = null;
        }

        private void OnEnable()
        {
            if (subtitleText != null && revealCount < lineCharacters)
                dialogueRoutine = StartCoroutine(TypeDialogue());
        }

        public IEnumerator FadeOutSubtitle(float duration)
        {
            if (subtitleCanvasGroup == null) yield break;
            StopVoice();

            float startAlpha = subtitleCanvasGroup.alpha;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                subtitleCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, elapsed / duration);
                yield return null;
            }

            subtitleCanvasGroup.alpha = 0f;
            revealCount = lineCharacters = 0;
            if (subtitleText != null) subtitleText.text = "";
        }
    }
}
