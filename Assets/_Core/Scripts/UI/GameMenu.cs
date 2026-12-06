using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    // Corner buttons (pause, music) and the pause menu: Continue, Settings (sound + display), Controls, Main Menu.
    // Simple on purpose: a dark panel, a text list and a sword cursor. Works with mouse, W/S/arrows and Enter/Space.
    public class GameMenu : MonoBehaviour
    {
        public static GameMenu Instance { get; private set; }

        const string MasterKey = "volume_master", MusicKey = "volume_music", SfxKey = "volume_sfx", VoiceKey = "volume_voice";
        const string MusicOnKey = "music_on", VSyncKey = "vsync";
        const float DefaultVolume = 0.8f;

        public static float MasterVolume => PlayerPrefs.GetFloat(MasterKey, DefaultVolume);
        public static float MusicVolume => PlayerPrefs.GetFloat(MusicKey, DefaultVolume);
        public static float SfxVolume => PlayerPrefs.GetFloat(SfxKey, DefaultVolume);
        public static float VoiceVolume => PlayerPrefs.GetFloat(VoiceKey, 1f);
        public static bool MusicOn => PlayerPrefs.GetInt(MusicOnKey, 1) == 1;
        public static bool IsPaused => Instance != null && Instance.paused;
        public static float GameplayDeltaTime => IsPaused ? 0f : Time.unscaledDeltaTime;
        public static System.Collections.IEnumerator WaitGameplayRealtime(float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                yield return null;
                elapsed += GameplayDeltaTime;
            }
        }
        public static void TogglePause()
        {
            if (Instance == null || ProgressionMenu.IsOpen || ProgressionMenu.CloseFrame == Time.frameCount ||
                (SceneFader.Instance != null && SceneFader.Instance.IsTransitioning)) return;
            if (OverlayOpen) Instance.Back();
            else if (!Instance.InMainMenuScene) Instance.SetPaused(true);
        }
        public static bool OverlayOpen => Instance != null && Instance.overlay != null && Instance.overlay.activeSelf;

        readonly MenuStyle style = MenuStyle.Scroll;

        class SliderInfo
        {
            public Slider slider;
            public string key;
            public float def;
            public TextMeshProUGUI value;
        }

        RectTransform root;
        GameObject overlay, cornerRoot;
        RectTransform mainPage, settingsPage, controlsPage, confirmPage, current;
        Image musicSlash;
        Button pauseFontButton;
        int pauseFontIndex;
        static readonly string[] PauseFontNames = { "Lato", "Cinzel Bold", "IM Fell English SC", "Marcellus", "Bitter Medium", "Rajdhani SemiBold" };
        static readonly string[] PauseFontPaths = { "Fonts/Lato SDF", "Fonts/Cinzel-Bold SDF", "Fonts/IMFellEnglishSC-Regular SDF", "Fonts/Marcellus SDF", "Fonts/Bitter Medium SDF", "Fonts/Rajdhani SDF" };
        readonly List<SliderInfo> sliders = new List<SliderInfo>();
        readonly Dictionary<GameInput.Action, TextMeshProUGUI> keyTexts = new Dictionary<GameInput.Action, TextMeshProUGUI>();
        readonly Stack<RectTransform> history = new Stack<RectTransform>();
        GameInput.Action? rebinding;
        int rebindFrame;
        bool paused;
        float timeScaleBeforePause = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Instance != null) return;
            var go = new GameObject("GameMenu");
            DontDestroyOnLoad(go);
            go.AddComponent<GameMenu>();
        }

        void Awake()
        {
            Instance = this;
            Build();
            ApplyAudio();
            QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncKey, 1);
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        bool InMainMenuScene => SceneManager.GetActiveScene().buildIndex == 0;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            bool main = scene.buildIndex == 0;
            bool hasLevel3Hud = scene.name == "L3_A_BambooTrail" || scene.name == "L3_B_RiverCrossing";
            if (cornerRoot != null) cornerRoot.SetActive(!main && !hasLevel3Hud);
            GameSave.Record(scene);
            if (main && Systems.AudioManager.Instance != null) Systems.AudioManager.Instance.StopMusic();
            if (OverlayOpen) CloseOverlay();
        }

        void Update()
        {
            if (ProgressionMenu.IsOpen || ProgressionMenu.CloseFrame == Time.frameCount) return;
            EnsureEventSystem();
            if (rebinding.HasValue)
            {
                CaptureRebind();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (OverlayOpen) Back();
                else if (!InMainMenuScene) SetPaused(true);
            }
        }

        void LateUpdate()
        {
            if (!paused) return;
            Time.timeScale = 0f;
            GameInput.Blocked = true;
        }

        void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("Menu Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            es.transform.SetParent(transform, false);
        }

        // ---------------- audio ----------------

        public static void ApplyAudio()
        {
            AudioListener.volume = MasterVolume;
            if (VillageAudioManager.Instance != null) VillageAudioManager.Instance.RefreshMusicMute();
            if (Systems.AudioManager.Instance != null) Systems.AudioManager.Instance.RefreshMusicVolume();
        }

        void ResetSounds()
        {
            foreach (var k in new[] { MasterKey, MusicKey, SfxKey, VoiceKey, MusicOnKey }) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            foreach (var s in sliders)
            {
                s.slider.SetValueWithoutNotify(s.def);
                s.value.text = Mathf.RoundToInt(s.def * 100f).ToString();
            }
            RefreshMusicIcon();
            ApplyAudio();
        }

        void ToggleMusic()
        {
            PlayerPrefs.SetInt(MusicOnKey, MusicOn ? 0 : 1);
            PlayerPrefs.Save();
            RefreshMusicIcon();
            ApplyAudio();
        }

        void RefreshMusicIcon()
        {
            if (musicSlash != null) musicSlash.enabled = !MusicOn;
        }

        // ---------------- open / close / pages ----------------

        void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            GameInput.Blocked = paused;
            if (paused)
            {
                timeScaleBeforePause = Effects.ActionFeedback.UnpausedTimeScale > 0f ? Effects.ActionFeedback.UnpausedTimeScale : 1f;
                Time.timeScale = 0f;
                AudioListener.pause = true;
                history.Clear();
                current = null;
                overlay.SetActive(true);
                Show(mainPage);
            }
            else
            {
                Time.timeScale = Effects.ActionFeedback.ResumeTimeScale(timeScaleBeforePause);
                AudioListener.pause = false;
                overlay.SetActive(false);
            }
        }

        // used by the main menu's Settings entry
        public void OpenSettingsFromMainMenu()
        {
            history.Clear();
            current = null;
            overlay.SetActive(true);
            Show(settingsPage);
        }

        void CloseOverlay()
        {
            if (paused) SetPaused(false);
            overlay.SetActive(false);
            history.Clear();
        }

        void Open(RectTransform page)
        {
            if (current != null) history.Push(current);
            Show(page);
        }

        void Back()
        {
            if (history.Count > 0) Show(history.Pop());
            else CloseOverlay();
        }

        void Show(RectTransform page)
        {
            ApplyPauseFont();
            bool underPause = page != mainPage && history.Contains(mainPage);
            foreach (var p in new[] { mainPage, settingsPage, controlsPage, confirmPage })
                p.gameObject.SetActive(p == page || (p == mainPage && underPause));
            var group = mainPage.GetComponent<CanvasGroup>();
            if (group == null) group = mainPage.gameObject.AddComponent<CanvasGroup>();
            group.interactable = page == mainPage;
            group.blocksRaycasts = page == mainPage;
            // behind a sub page only the dark gradient stays; the pause list and title step aside
            foreach (Transform child in mainPage)
                child.gameObject.SetActive(page == mainPage || child.name == "Left Shade");
            MenuSfx.QuietThisFrame();
            current = page;
            rebinding = null;
            overlay.GetComponent<Image>().color = new Color(0.02f, 0.01f, 0.03f, (page == mainPage || underPause) ? 0.3f : 0.74f);
            RefreshKeyTexts();
            var first = page.GetComponentInChildren<Selectable>(false);
            if (first != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        void BackToMainMenu()
        {
            SetPaused(false);
            overlay.SetActive(false);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            GameInput.Blocked = false;
            SceneManager.LoadScene(0);
        }

        // ---------------- controls ----------------

        void StartRebind(GameInput.Action action)
        {
            rebinding = action;
            rebindFrame = Time.frameCount;
            keyTexts[action].text = "PRESS A KEY";
        }

        void CaptureRebind()
        {
            if (Time.frameCount <= rebindFrame || !Input.anyKeyDown) return;
            var action = rebinding.Value;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                rebinding = null;
                RefreshKeyTexts();
                return;
            }
            foreach (KeyCode key in System.Enum.GetValues(typeof(KeyCode)))
            {
                if (key == KeyCode.None || (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6) || key >= KeyCode.JoystickButton0) continue;
                if (!Input.GetKeyDown(key)) continue;
                // a key does one thing: swap with whichever action used it
                foreach (var other in GameInput.All)
                    if (other != action && GameInput.Get(other) == key) GameInput.Set(other, GameInput.Get(action));
                GameInput.Set(action, key);
                rebinding = null;
                RefreshKeyTexts();
                return;
            }
        }

        void RefreshKeyTexts()
        {
            foreach (var kv in keyTexts) kv.Value.text = KeyName(GameInput.Get(kv.Key));
        }

        static string KeyName(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.LeftShift: return "L-SHIFT";
                case KeyCode.RightShift: return "R-SHIFT";
                case KeyCode.LeftControl: return "L-CTRL";
                case KeyCode.RightControl: return "R-CTRL";
                case KeyCode.Space: return "SPACE";
                default: return key.ToString().ToUpper();
            }
        }

        // ---------------- layout ----------------

        void Build()
        {
            var canvasGo = new GameObject("Menu Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root = (RectTransform)canvasGo.transform;

            // dim backdrop
            var dim = MenuKit.NewImage(root, "Overlay", null, new Color(0.02f, 0.01f, 0.03f, 0.74f), true);
            MenuKit.Stretch(dim.rectTransform);
            overlay = dim.gameObject;

            BuildMainPage();
            BuildSettingsPage();
            BuildControlsPage();
            BuildConfirmPage();
            overlay.SetActive(false);

            BuildCornerButtons();
        }

        RectTransform NewPage(string title, float width)
        {
            var page = MenuKit.NewRect(title + " Page", overlay.transform);
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(0.5f, 0.5f);
            page.anchoredPosition = Vector2.zero;
            page.sizeDelta = new Vector2(width, 100f);

            var bg = page.gameObject.AddComponent<Image>();
            bg.sprite = MenuKit.Scroll;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 0.25f;   // each scroll pixel is 4 screen pixels
            bg.color = Color.white;

            var vlg = page.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(64, 64, 56, 60);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = page.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var t = MenuKit.NewText(page, "Title", title, 54f, style.normal);
            MenuKit.Size(t.rectTransform, 74f);
            var rule = MenuKit.NewImage(page, "Rule", null, style.rule);
            MenuKit.Size(rule.rectTransform, 3f);
            var gap = MenuKit.NewRect("Gap", page);
            MenuKit.Size(gap, 14f);
            return page;
        }

        void Header(RectTransform page, string label)
        {
            var t = MenuKit.NewText(page, label + " Header", label, 22f, style.header, TextAlignmentOptions.MidlineLeft);
            MenuKit.Size(t.rectTransform, 40f);
        }

        void Note(RectTransform page, string text)
        {
            var t = MenuKit.NewText(page, "Note", text, 20f, style.dim);
            t.enableWordWrapping = true;
            MenuKit.Size(t.rectTransform, 46f);
        }

        // the pause screen proper: the game stays visible on the right, the left fades to black under the logo
        void BuildMainPage()
        {
            mainPage = MenuKit.NewRect("PAUSED Page", overlay.transform);
            MenuKit.Stretch(mainPage);

            var shade = MenuKit.NewImage(mainPage, "Left Shade", LeftShade(), Color.white);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = new Vector2(0.7f, 1f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;

            var title = MenuKit.NewText(mainPage, "Title", "PAUSED", 120f, Color.white, TextAlignmentOptions.Left);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(150f, -170f);
            title.rectTransform.sizeDelta = new Vector2(900f, 150f);
            title.characterSpacing = 14f;
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(new Color32(250, 240, 218, 255), new Color32(250, 240, 218, 255), new Color32(238, 178, 52, 255), new Color32(238, 178, 52, 255));
            var ts = title.gameObject.AddComponent<Shadow>();
            ts.effectColor = new Color(0f, 0f, 0f, 0.9f);
            ts.effectDistance = new Vector2(4f, -4f);
            var titleRule = MenuKit.NewImage(mainPage, "Title Rule", null, new Color32(238, 178, 52, 255));
            titleRule.rectTransform.anchorMin = titleRule.rectTransform.anchorMax = titleRule.rectTransform.pivot = new Vector2(0f, 1f);
            titleRule.rectTransform.anchoredPosition = new Vector2(156f, -330f);
            titleRule.rectTransform.sizeDelta = new Vector2(480f, 4f);

            var list = MenuKit.NewRect("List", mainPage);
            list.anchorMin = list.anchorMax = list.pivot = new Vector2(0f, 1f);
            list.anchoredPosition = new Vector2(150f, -470f);
            list.sizeDelta = new Vector2(620f, 400f);
            var vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            LeftButton(list, "CONTINUE", () => SetPaused(false));
            LeftButton(list, "SETTINGS", () => Open(settingsPage));
            LeftButton(list, "CONTROLS", () => Open(controlsPage));
            LeftButton(list, "MAIN MENU", () => Open(confirmPage));

            var hint = MenuKit.NewText(mainPage, "Hint", "W / S   CHOOSE        ENTER   CONFIRM        ESC   RESUME", 26f, new Color32(255, 244, 222, 255), TextAlignmentOptions.Left);
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = new Vector2(0f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(90f, 44f);
            hint.rectTransform.sizeDelta = new Vector2(1200f, 40f);
            hint.characterSpacing = 2f;
            hint.outlineWidth = 0.22f;
            hint.outlineColor = new Color32(20, 10, 8, 255);
        }

        void LeftButton(RectTransform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            TextMeshProUGUI text;
            Image cursor;
            var row = MenuKit.AddRow(parent, label, 58f, 84f, MenuStyle.Dark, out text, out cursor);
            text.characterSpacing = 4f;
            text.rectTransform.anchorMax = new Vector2(1f, 1f);
            text.rectTransform.offsetMin = new Vector2(128f, 0f);
            var sh = text.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(3f, -3f);
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);
            row.gameObject.AddComponent<MenuItemFx>().Init(new[] { text }, cursor, MenuStyle.Dark);
        }

        static Sprite leftShade;
        static Sprite LeftShade()
        {
            if (leftShade != null) return leftShade;
            var tex = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 128; x++)
            {
                float a = 1f - x / 127f;
                tex.SetPixel(x, 0, new Color(0.01f, 0.005f, 0.015f, Mathf.Clamp01(0.95f * Mathf.Pow(a, 0.8f))));
            }
            tex.Apply();
            return leftShade = Sprite.Create(tex, new Rect(0, 0, 128, 1), new Vector2(0.5f, 0.5f));
        }

        void BuildSettingsPage()
        {
            settingsPage = NewPage("SETTINGS", 800f);
            Header(settingsPage, "SOUND");
            SliderRow(settingsPage, "MASTER", MasterKey, DefaultVolume);
            SliderRow(settingsPage, "MUSIC", MusicKey, DefaultVolume);
            SliderRow(settingsPage, "SOUND EFFECTS", SfxKey, DefaultVolume);
            SliderRow(settingsPage, "VOICE", VoiceKey, 1f);
            MenuKit.AddButton(settingsPage, "RESET SOUNDS", 26f, 46f, style, ResetSounds);
            Header(settingsPage, "DISPLAY");
            ToggleRow(settingsPage, "FULLSCREEN", () => Screen.fullScreen, v => Screen.fullScreen = v);
            ToggleRow(settingsPage, "V-SYNC", () => QualitySettings.vSyncCount > 0, v =>
            {
                QualitySettings.vSyncCount = v ? 1 : 0;
                PlayerPrefs.SetInt(VSyncKey, v ? 1 : 0);
            });
            pauseFontIndex = Mathf.Clamp(PlayerPrefs.GetInt("pause_font", 0), 0, PauseFontNames.Length - 1);
            pauseFontButton = MenuKit.AddButton(settingsPage, "Pause font: " + PauseFontNames[pauseFontIndex], 26f, 46f, style, () =>
            {
                pauseFontIndex = (pauseFontIndex + 1) % PauseFontNames.Length;
                PlayerPrefs.SetInt(SceneManager.GetActiveScene().path.StartsWith("Assets/Level1_Museum/") ? "pause_font_museum_rajdhani" : "pause_font", pauseFontIndex);
                PlayerPrefs.Save();
                ApplyPauseFont();
            });
            MenuKit.AddButton(settingsPage, "CONTROLS", 30f, 52f, style, () => Open(controlsPage));
            MenuKit.AddButton(settingsPage, "BACK", 30f, 52f, style, Back);
        }

        void ApplyPauseFont()
        {
            if (pauseFontButton == null) return;
            pauseFontButton.gameObject.SetActive(!InMainMenuScene && !MenuKit.UsesPressStart);
            pauseFontButton.GetComponentInChildren<TextMeshProUGUI>().text = "Pause font: " + PauseFontNames[pauseFontIndex];
            bool museum = SceneManager.GetActiveScene().path.StartsWith("Assets/Level1_Museum/");
            if (museum)
            {
                pauseFontIndex = Mathf.Clamp(PlayerPrefs.GetInt("pause_font_museum_rajdhani", 5), 0, PauseFontNames.Length - 1);
                pauseFontButton.GetComponentInChildren<TextMeshProUGUI>().text = "Pause font: " + PauseFontNames[pauseFontIndex];
            }
            var selectedFont = InMainMenuScene || MenuKit.UsesPressStart ? MenuKit.Font : Resources.Load<TMP_FontAsset>(PauseFontPaths[pauseFontIndex]);
            if (selectedFont == null) return;
            foreach (var text in overlay.GetComponentsInChildren<TextMeshProUGUI>(true)) text.font = selectedFont;
        }

        void BuildControlsPage()
        {
            controlsPage = NewPage("CONTROLS", 800f);
            foreach (var action in GameInput.All) KeyRow(controlsPage, action);
            Note(controlsPage, "Select a key, then press the new one. Arrow keys always move.");
            MenuKit.AddButton(controlsPage, "RESET CONTROLS", 28f, 50f, style, () =>
            {
                GameInput.ResetAll();
                RefreshKeyTexts();
            });
            MenuKit.AddButton(controlsPage, "BACK", 30f, 52f, style, Back);
        }

        void BuildConfirmPage()
        {
            confirmPage = NewPage("MAIN MENU", 620f);
            Note(confirmPage, "Leave the level and go back to the main menu? Progress since the last checkpoint is lost.");
            MenuKit.AddButton(confirmPage, "YES, LEAVE", 34f, 58f, style, BackToMainMenu);
            MenuKit.AddButton(confirmPage, "STAY", 34f, 58f, style, Back);
        }

        void SliderRow(RectTransform page, string label, string key, float def)
        {
            TextMeshProUGUI labelText;
            Image cursor;
            var row = MenuKit.AddRow(page, label, 26f, 48f, style, out labelText, out cursor);
            float value = PlayerPrefs.GetFloat(key, def);

            var valueText = MenuKit.NewText(row, "Value", Mathf.RoundToInt(value * 100f).ToString(), 24f, style.normal, TextAlignmentOptions.MidlineRight);
            var vr = valueText.rectTransform;
            vr.anchorMin = new Vector2(0.88f, 0f);
            vr.anchorMax = Vector2.one;
            vr.offsetMin = vr.offsetMax = Vector2.zero;

            var sr = MenuKit.NewRect("Slider", row);
            sr.anchorMin = new Vector2(0.5f, 0.5f);
            sr.anchorMax = new Vector2(0.86f, 0.5f);
            sr.offsetMin = new Vector2(0f, -14f);
            sr.offsetMax = new Vector2(0f, 14f);

            var track = MenuKit.NewImage(sr, "Track", null, new Color32(44, 33, 34, 255));
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.offsetMin = new Vector2(0f, -5f);
            track.rectTransform.offsetMax = new Vector2(0f, 5f);
            var outline = track.gameObject.AddComponent<Outline>();
            outline.effectColor = style.rule;
            outline.effectDistance = new Vector2(1f, -1f);

            var fillArea = MenuKit.NewRect("Fill Area", sr);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.offsetMin = new Vector2(0f, -5f);
            fillArea.offsetMax = new Vector2(0f, 5f);
            var fill = MenuKit.NewImage(fillArea, "Fill", null, style.hot);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.sizeDelta = Vector2.zero;

            var handleArea = MenuKit.NewRect("Handle Area", sr);
            MenuKit.Stretch(handleArea);
            handleArea.offsetMin = new Vector2(8f, 0f);
            handleArea.offsetMax = new Vector2(-8f, 0f);
            var handle = MenuKit.NewImage(handleArea, "Handle", null, style.normal, true);
            // the slider drives the horizontal anchors; height comes from the handle area (28), width is fixed
            handle.rectTransform.anchorMin = Vector2.zero;
            handle.rectTransform.anchorMax = new Vector2(0f, 1f);
            handle.rectTransform.sizeDelta = new Vector2(14f, 0f);

            var slider = sr.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.transition = Selectable.Transition.None;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(value);

            var info = new SliderInfo { slider = slider, key = key, def = def, value = valueText };
            sliders.Add(info);
            slider.onValueChanged.AddListener(v =>
            {
                valueText.text = Mathf.RoundToInt(v * 100f).ToString();
                PlayerPrefs.SetFloat(key, v);
                ApplyAudio();
            });
            sr.gameObject.AddComponent<MenuItemFx>().Init(new[] { labelText, valueText }, cursor, style);
        }

        void ToggleRow(RectTransform page, string label, System.Func<bool> get, System.Action<bool> set)
        {
            TextMeshProUGUI labelText;
            Image cursor;
            var row = MenuKit.AddRow(page, label, 26f, 48f, style, out labelText, out cursor);
            var state = MenuKit.NewText(row, "State", get() ? "ON" : "OFF", 26f, style.normal, TextAlignmentOptions.MidlineRight);
            var sr = state.rectTransform;
            sr.anchorMin = new Vector2(0.5f, 0f);
            sr.anchorMax = Vector2.one;
            sr.offsetMin = Vector2.zero;
            sr.offsetMax = new Vector2(-8f, 0f);

            var hit = row.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                bool v = !get();
                set(v);
                state.text = v ? "ON" : "OFF";
            });
            row.gameObject.AddComponent<MenuItemFx>().Init(new[] { labelText, state }, cursor, style);
        }

        void KeyRow(RectTransform page, GameInput.Action action)
        {
            TextMeshProUGUI labelText;
            Image cursor;
            var row = MenuKit.AddRow(page, GameInput.Label(action), 26f, 46f, style, out labelText, out cursor);
            var key = MenuKit.NewText(row, "Key", KeyName(GameInput.Get(action)), 26f, style.normal, TextAlignmentOptions.MidlineRight);
            var kr = key.rectTransform;
            kr.anchorMin = new Vector2(0.5f, 0f);
            kr.anchorMax = Vector2.one;
            kr.offsetMin = Vector2.zero;
            kr.offsetMax = new Vector2(-8f, 0f);
            keyTexts[action] = key;

            var hit = row.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => StartRebind(action));
            row.gameObject.AddComponent<MenuItemFx>().Init(new[] { labelText, key }, cursor, style);
        }

        void BuildCornerButtons()
        {
            cornerRoot = MenuKit.NewRect("Corner Buttons", root).gameObject;
            MenuKit.Stretch((RectTransform)cornerRoot.transform);

            // pause first, music to its right
            var pause = CornerButton("Pause Button", MenuKit.PauseIcon, new Vector2(-102f, -24f), 34f);
            pause.onClick.AddListener(() =>
            {
                if (OverlayOpen) Back();
                else SetPaused(true);
            });

            var music = CornerButton("Music Button", MenuKit.NoteIcon, new Vector2(-24f, -24f), 38f);
            music.onClick.AddListener(ToggleMusic);
            musicSlash = MenuKit.NewImage(music.transform, "Slash", MenuKit.Slash, Color.white);
            musicSlash.rectTransform.anchorMin = musicSlash.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            musicSlash.rectTransform.sizeDelta = new Vector2(44f, 44f);
            RefreshMusicIcon();
        }

        Button CornerButton(string name, Sprite icon, Vector2 pos, float iconSize)
        {
            var r = MenuKit.NewRect(name, cornerRoot.transform);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(64f, 64f);

            var back = MenuKit.NewImage(r, "Back", MenuKit.Plaque, Color.white, true);
            MenuKit.Stretch(back.rectTransform);

            var ic = MenuKit.NewImage(r, "Icon", icon, Color.white);
            ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            ic.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            ic.preserveAspect = true;
            var shadow = ic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(2f, -2f);

            r.gameObject.AddComponent<PlaqueHover>();
            var btn = r.gameObject.AddComponent<Button>();
            btn.targetGraphic = ic;
            btn.transition = Selectable.Transition.ColorTint;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = btn.colors;
            colors.normalColor = MenuStyle.Dark.normal;
            colors.highlightedColor = MenuStyle.Dark.hot;
            colors.pressedColor = new Color(0.7f, 0.5f, 0.2f, 1f);
            colors.selectedColor = MenuStyle.Dark.normal;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            return btn;
        }
    }

    // corner plaques: lift a little on hover, sink on press
    public class PlaqueHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler,
        UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler
    {
        float target = 1f;
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { target = 1.08f; }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { target = 1f; }
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { target = 0.94f; }
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { target = 1.08f; }
        void Update()
        {
            if (ProgressionMenu.IsOpen || ProgressionMenu.CloseFrame == Time.frameCount) return;
            float s = Mathf.Lerp(transform.localScale.x, target, Time.unscaledDeltaTime * 18f);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
