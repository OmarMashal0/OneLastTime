using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    public sealed class EndingScreen : MonoBehaviour
    {
        [SerializeField] private Texture2D studioAtlas;
        [SerializeField] private Sprite[] sideArt;
        [SerializeField] private AudioClip creditsMusic;
        public static bool IsRunning { get; private set; }
        private CanvasGroup card, credits, studio, finish;
        private TextMeshProUGUI cardText, hint, nap;
        private RectTransform viewport, roll;
        private RawImage logo;
        private Button returnButton;
        private float rollHeight, studioStarted;
        private bool skip, leaving, logoPlaying;
        private int stage;
        private readonly Color ivory = new Color32(240, 232, 214, 255);
        private readonly Color gold = new Color32(199, 151, 91, 255);

        private static readonly string[,] Copy =
        {
            { "BY GROUP 39", "Mash3aloskie, Hikkimarii, Nazoza, and Zizo.\n\nPowered by caffeine and no sleep." },
            { "GAME DIRECTOR", "The deadline." },
            { "PROGRAMMING", "A random group of four.\n\"It worked on our computers.\"" },
            { "GAME DESIGN", "\"What if we also added...\"" },
            { "LEVEL DESIGN", "Yep, the same four students.\nEvery wall has a purpose.\nSome of them even have collision." },
            { "ART & ANIMATION", "Guess who.\nRyu's chiropractor has requested anonymity." },
            { "COMBAT DESIGN", "Yami\nYes, the villain.\nHe reviewed the balance changes.\nHe disagreed with all of them." },
            { "MUSIC & SOUND", "The same four, again.\nThe same sounds, heard approximately\nnine million times." },
            { "RACCOON SUPERVISION", "Nobody.\nThat explains a lot." },
            { "FINANCIAL DEPARTMENT", "The trader.\nHe gave us coffee instead of skill points." },
            { "FINAL FIGHT CONSULTANT", "Amr San\nA real gamer and Mash3aloskie's friend.\nYami got harder because of him." },
            { "SPECIAL THANKS", "Dr. Nahla Barakat\nTA Meriam Sherif\n\nAnd our friends and families\nfor occasionally reminding us to eat." },
            { "THANK YOU FOR PLAYING", "You could have spent this time sleeping.\nWe appreciate your sacrifice." },
            { "NO RACCOONS WERE HARMED", "" }
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => IsRunning = false;
        private void Awake() => IsRunning = true;

        private void Start()
        {
            Time.timeScale = 1;
            AudioListener.pause = false;
            GameInput.Blocked = true;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Build();
            if (Systems.AudioManager.Instance != null) Systems.AudioManager.Instance.PlayMusic(creditsMusic);
            StartCoroutine(Sequence());
        }

        private void Update()
        {
            if (leaving) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (stage < 3) skip = true;
                else ReturnToMenu();
            }
            if (logoPlaying && studioAtlas != null)
            {
                int frame = (int)((Time.unscaledTime - studioStarted) / .08f) % 35;
                logo.uvRect = new Rect((frame % 7) / 7f, 1f - (frame / 7 + 1) / 5f, 1f / 7f, 1f / 5f);
            }
        }

        private IEnumerator Sequence()
        {
            yield return ShowCard("The End", 3.5f, 1.2f);
            if (!skip) yield return ShowCard("One Last Time", 3f);
            stage = 2;
            Canvas.ForceUpdateCanvases();
            roll.anchoredPosition = new Vector2(0, -viewport.rect.height);
            while (!skip && roll.anchoredPosition.y < rollHeight + 40)
            {
                credits.alpha = Mathf.MoveTowards(credits.alpha, 1, Time.unscaledDeltaTime * 2);
                float speed = Input.GetKey(KeyCode.Space) ? 4f : 1f;
                roll.anchoredPosition += Vector2.up * (60f * speed * Time.unscaledDeltaTime);
                yield return null;
            }
            credits.alpha = 0;
            card.alpha = 0;
            hint.text = "";
            if (Systems.AudioManager.Instance != null) Systems.AudioManager.Instance.StopMusic();
            if (!skip) yield return new WaitForSecondsRealtime(2f);
            stage = 3;
            studioStarted = Time.unscaledTime;
            logoPlaying = true;
            hint.text = "ESC: MAIN MENU";
            yield return Fade(studio, 1, .5f);
            yield return new WaitForSecondsRealtime(6f);
            nap.text = "Our CEO has requested a nap.";
            yield return new WaitForSecondsRealtime(3f);
            yield return Fade(studio, 0, .7f);
            logoPlaying = false;
            stage = 4;
            hint.text = "";
            finish.blocksRaycasts = finish.interactable = true;
            yield return Fade(finish, 1, .5f);
            returnButton.Select();
        }

        private IEnumerator ShowCard(string text, float seconds, float fadeOut = .3f)
        {
            cardText.text = text;
            for (float elapsed = 0; elapsed < seconds && !skip; elapsed += Time.unscaledDeltaTime)
            {
                card.alpha = Mathf.Min(Mathf.Clamp01(elapsed / .25f), Mathf.Clamp01((seconds - elapsed) / fadeOut));
                yield return null;
            }
            card.alpha = 0;
        }

        private IEnumerator Fade(CanvasGroup group, float target, float seconds)
        {
            float start = group.alpha;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }
            group.alpha = target;
        }

        private CanvasGroup Group(string name, Transform parent)
        {
            var rect = MenuKit.NewRect(name, parent);
            MenuKit.Stretch(rect);
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.blocksRaycasts = group.interactable = false;
            return group;
        }

        private TextMeshProUGUI Text(Transform parent, string name, string text, float size, float y, Color color, float height = 80)
        {
            var label = MenuKit.NewText(parent, name, text, size, color);
            label.font = MenuKit.CombatFont;
            label.fontSize = size;
            label.enableAutoSizing = false;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, .5f);
            label.rectTransform.sizeDelta = new Vector2(1100, height);
            label.rectTransform.anchoredPosition = new Vector2(0, y);
            label.lineSpacing = 12;
            return label;
        }

        private void Build()
        {
            var canvas = new GameObject("Credits", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            if (EventSystem.current == null) new GameObject("Credits Input", typeof(EventSystem), typeof(StandaloneInputModule));
            var background = MenuKit.NewImage(canvas.transform, "Black", null, new Color32(9, 8, 11, 255));
            MenuKit.Stretch(background.rectTransform);
            card = Group("Opening", canvas.transform);
            cardText = Text(card.transform, "Ending Title", "", 52, 0, ivory, 160);
            credits = Group("Rolling Credits", canvas.transform);
            viewport = (RectTransform)credits.transform;
            viewport.gameObject.AddComponent<RectMask2D>();
            roll = MenuKit.NewRect("Credit Roll", viewport);
            roll.anchorMin = roll.anchorMax = new Vector2(.5f, 1);
            roll.pivot = new Vector2(.5f, 1);
            for (int i = 0; i < Copy.GetLength(0); i++)
            {
                int lines = string.IsNullOrEmpty(Copy[i, 1]) ? 0 : Copy[i, 1].Split('\n').Length;
                float height = 42 + lines * 32 + 88;
                var block = MenuKit.NewRect("Credit " + i, roll);
                block.anchorMin = block.anchorMax = new Vector2(.5f, 1);
                block.pivot = new Vector2(.5f, 1);
                block.sizeDelta = new Vector2(1600, height);
                block.anchoredPosition = new Vector2(0, -rollHeight);
                Text(block, "Role", Copy[i, 0], 22, height * .5f - 18, gold, 40);
                if (lines > 0) Text(block, "Credit", Copy[i, 1], 19, height * .5f - 54 - lines * 16, ivory, lines * 32 + 12);
                int artIndex = i == 0 ? 0 : i == 5 ? 1 : i == 6 ? 2 : i == 8 ? 3 : i == 9 ? 4 : -1;
                if (artIndex >= 0 && sideArt != null && artIndex < sideArt.Length && sideArt[artIndex] != null)
                {
                    var art = MenuKit.NewImage(block, "Cast", sideArt[artIndex], Color.white);
                    art.preserveAspect = art.useSpriteMesh = true;
                    art.raycastTarget = false;
                    art.rectTransform.anchorMin = art.rectTransform.anchorMax = new Vector2(.5f, .5f);
                    art.rectTransform.anchoredPosition = new Vector2(i % 2 == 0 ? -710 : 710, 20);
                    art.rectTransform.sizeDelta = new Vector2(260, 220);
                }
                rollHeight += height;
            }
            roll.sizeDelta = new Vector2(1600, rollHeight);
            studio = Group("Tota Studio", canvas.transform);
            Text(studio.transform, "Studio Name", "TOTA", 44, 310, ivory);
            Text(studio.transform, "Studio Subtitle", "Cutie Pie Studios", 20, 245, gold);
            var logoRect = MenuKit.NewRect("Tota Animation", studio.transform);
            logoRect.sizeDelta = new Vector2(310, 310);
            logoRect.anchoredPosition = new Vector2(0, 20);
            logo = logoRect.gameObject.AddComponent<RawImage>();
            logo.texture = studioAtlas;
            logo.raycastTarget = false;
            if (studioAtlas != null) studioAtlas.filterMode = FilterMode.Bilinear;
            Text(studio.transform, "Studio Joke", "Creative director.\nCannot hold a controller.", 18, -210, ivory);
            nap = Text(studio.transform, "Nap", "", 18, -325, gold);
            finish = Group("Finished", canvas.transform);
            Text(finish.transform, "Thanks", "THANK YOU FOR PLAYING", 32, 130, ivory);
            Text(finish.transform, "Game", "One Last Time", 22, 50, gold);
            returnButton = MenuKit.AddButton((RectTransform)finish.transform, "RETURN TO MAIN MENU", 18, 70, MenuStyle.Dark, ReturnToMenu);
            var button = (RectTransform)returnButton.transform;
            button.anchorMin = button.anchorMax = new Vector2(.5f, .5f);
            button.sizeDelta = new Vector2(700, 70);
            button.anchoredPosition = new Vector2(0, -130);
            returnButton.GetComponentInChildren<TextMeshProUGUI>().font = MenuKit.CombatFont;
            var hintBacking = MenuKit.NewImage(canvas.transform, "Controls Backing", null, new Color32(9, 8, 11, 245));
            hintBacking.rectTransform.anchorMin = Vector2.zero;
            hintBacking.rectTransform.anchorMax = new Vector2(1, 0);
            hintBacking.rectTransform.pivot = new Vector2(.5f, 0);
            hintBacking.rectTransform.sizeDelta = new Vector2(0, 65);
            hint = Text(canvas.transform, "Credits Controls", "HOLD SPACE: FASTER     ESC: SKIP TO STUDIO", 12, 0, new Color32(167, 155, 138, 255), 40);
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(.5f, 0);
            hint.rectTransform.anchoredPosition = new Vector2(0, 35);
        }

        private void ReturnToMenu()
        {
            if (leaving) return;
            leaving = true;
            StopAllCoroutines();
            SceneFader.Ensure().FadeToScene("00_MainMenu");
        }
        private void OnDestroy() { IsRunning = false; GameInput.Blocked = false; }
    }
}
