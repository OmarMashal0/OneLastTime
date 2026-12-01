using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    // Pause button + music toggle (top right) and the full pause menu:
    // Continue, Settings (master/music/sfx/voice, display), Controls (rebinding), Reset Sounds, Main Menu.
    // Everything is built at runtime with pixel-art sprites drawn in the level's lacquer-and-gold style.
    public class GameMenu : MonoBehaviour
    {
        public static GameMenu Instance { get; private set; }

        // ---- settings ----
        const string MasterKey = "volume_master", MusicKey = "volume_music", SfxKey = "volume_sfx", VoiceKey = "volume_voice";
        const string MusicOnKey = "music_on", VSyncKey = "vsync";
        const float DefaultVolume = 0.8f;

        public static float MasterVolume => PlayerPrefs.GetFloat(MasterKey, DefaultVolume);
        public static float MusicVolume => PlayerPrefs.GetFloat(MusicKey, DefaultVolume);
        public static float SfxVolume => PlayerPrefs.GetFloat(SfxKey, DefaultVolume);
        public static float VoiceVolume => PlayerPrefs.GetFloat(VoiceKey, 1f);
        public static bool MusicOn => PlayerPrefs.GetInt(MusicOnKey, 1) == 1;
        public static bool IsPaused => Instance != null && Instance.paused;

        // ---- palette (matches the title card and museum UI) ----
        static readonly Color32 Lacquer = new Color32(28, 18, 20, 255);
        static readonly Color32 LacquerLight = new Color32(48, 30, 30, 255);
        static readonly Color32 Gold = new Color32(229, 168, 35, 255);
        static readonly Color32 GoldDark = new Color32(140, 92, 22, 255);
        static readonly Color32 Crimson = new Color32(178, 34, 34, 255);
        static readonly Color32 Ivory = new Color32(247, 240, 225, 255);
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        Sprite panelSprite, buttonSprite, buttonHoverSprite, slotSprite, knobSprite, pauseIcon, musicIcon, musicOffIcon, rowSprite;
        TMP_FontAsset titleFont;

        RectTransform root;
        GameObject overlay, mainPage, settingsPage, controlsPage, confirmPage;
        Image musicIconImage;
        readonly Dictionary<GameInput.Action, TextMeshProUGUI> keyLabels = new Dictionary<GameInput.Action, TextMeshProUGUI>();
        readonly List<Slider> sliders = new List<Slider>();
        GameInput.Action? rebinding;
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
            titleFont = Resources.Load<TMP_FontAsset>("Fonts/Cinzel-Bold SDF");
            BuildSprites();
            Build();
            ApplyAudio();
            QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncKey, 1);
        }

        void Update()
        {
            if (rebinding.HasValue)
            {
                CaptureRebind();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (!paused) SetPaused(true);
                else if (!mainPage.activeSelf) ShowPage(mainPage);
                else SetPaused(false);
            }
            if (EventSystem.current == null)
            {
                var es = new GameObject("Menu Event System", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(transform, false);
            }
        }

        // ---------------- audio ----------------

        public static void ApplyAudio()
        {
            AudioListener.volume = MasterVolume;
            if (Systems.AudioManager.Instance != null) Systems.AudioManager.Instance.RefreshMusicVolume();
        }

        void SetVolume(string key, float value)
        {
            PlayerPrefs.SetFloat(key, value);
            ApplyAudio();
        }

        void ResetSounds()
        {
            foreach (var k in new[] { MasterKey, MusicKey, SfxKey, VoiceKey, MusicOnKey }) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            foreach (var s in sliders) s.SetValueWithoutNotify(DefaultFor(s.name));
            foreach (var s in sliders) s.onValueChanged.Invoke(s.value);
            RefreshMusicIcon();
            ApplyAudio();
        }

        static float DefaultFor(string sliderName) => sliderName.StartsWith("Voice") ? 1f : DefaultVolume;

        void ToggleMusic()
        {
            PlayerPrefs.SetInt(MusicOnKey, MusicOn ? 0 : 1);
            PlayerPrefs.Save();
            RefreshMusicIcon();
            ApplyAudio();
        }

        void RefreshMusicIcon()
        {
            if (musicIconImage != null) musicIconImage.sprite = MusicOn ? musicIcon : musicOffIcon;
        }

        // ---------------- pause flow ----------------

        void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            GameInput.Blocked = paused;
            if (paused)
            {
                timeScaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
                AudioListener.pause = true;
                ShowPage(mainPage);
            }
            else
            {
                Time.timeScale = timeScaleBeforePause;
                AudioListener.pause = false;
            }
            overlay.SetActive(paused);
        }

        void ShowPage(GameObject page)
        {
            foreach (var p in new[] { mainPage, settingsPage, controlsPage, confirmPage }) p.SetActive(p == page);
            rebinding = null;
        }

        void BackToMainMenu()
        {
            SetPaused(false);
            Time.timeScale = 1f;
            SceneManager.LoadScene(0);
        }

        // ---------------- controls ----------------

        void StartRebind(GameInput.Action action)
        {
            rebinding = action;
            keyLabels[action].text = "PRESS A KEY";
            keyLabels[action].color = Gold;
        }

        void CaptureRebind()
        {
            if (!Input.anyKeyDown) return;
            var action = rebinding.Value;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                rebinding = null;
                RefreshKeyLabels();
                return;
            }
            foreach (KeyCode key in System.Enum.GetValues(typeof(KeyCode)))
            {
                if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6) continue;
                if (key >= KeyCode.JoystickButton0) continue;
                if (!Input.GetKeyDown(key)) continue;
                // a key can only do one thing: swap with whatever action already used it
                foreach (var other in GameInput.All)
                    if (other != action && GameInput.Get(other) == key) GameInput.Set(other, GameInput.Get(action));
                GameInput.Set(action, key);
                break;
            }
            rebinding = null;
            RefreshKeyLabels();
        }

        void RefreshKeyLabels()
        {
            foreach (var kv in keyLabels)
            {
                kv.Value.text = KeyName(GameInput.Get(kv.Key));
                kv.Value.color = Ivory;
            }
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

            // corner buttons
            var pauseBtn = IconButton(root, "Pause Button", pauseIcon, new Vector2(-36f, -36f));
            pauseBtn.onClick.AddListener(() => SetPaused(!paused));
            var musicBtn = IconButton(root, "Music Button", MusicOn ? musicIcon : musicOffIcon, new Vector2(-124f, -36f));
            musicIconImage = musicBtn.transform.Find("Icon").GetComponent<Image>();
            musicBtn.onClick.AddListener(ToggleMusic);

            // dim background
            overlay = new GameObject("Pause Overlay", typeof(RectTransform), typeof(Image));
            var ov = (RectTransform)overlay.transform;
            ov.SetParent(root, false);
            Stretch(ov);
            overlay.GetComponent<Image>().color = new Color(0.02f, 0.01f, 0.03f, 0.72f);
            overlay.transform.SetSiblingIndex(0);

            mainPage = Page(ov, "Main", "PAUSED", new Vector2(560f, 640f));
            var mainList = List(mainPage, 0f);
            MenuButton(mainList, "CONTINUE", () => SetPaused(false));
            MenuButton(mainList, "SETTINGS", () => ShowPage(settingsPage));
            MenuButton(mainList, "CONTROLS", () => ShowPage(controlsPage));
            MenuButton(mainList, "RESET SOUNDS", ResetSounds);
            MenuButton(mainList, "MAIN MENU", () => ShowPage(confirmPage));

            settingsPage = Page(ov, "Settings", "SETTINGS", new Vector2(760f, 760f));
            var setList = List(settingsPage, 10f);
            Section(setList, "AUDIO");
            SliderRow(setList, "Master", "MASTER", MasterKey, DefaultVolume);
            SliderRow(setList, "Music", "MUSIC", MusicKey, DefaultVolume);
            SliderRow(setList, "Sfx", "SOUND EFFECTS", SfxKey, DefaultVolume);
            SliderRow(setList, "Voice", "VOICE", VoiceKey, 1f);
            Section(setList, "DISPLAY");
            ToggleRow(setList, "FULLSCREEN", () => Screen.fullScreen, v => Screen.fullScreen = v);
            ToggleRow(setList, "V-SYNC", () => QualitySettings.vSyncCount > 0, v =>
            {
                QualitySettings.vSyncCount = v ? 1 : 0;
                PlayerPrefs.SetInt(VSyncKey, v ? 1 : 0);
            });
            MenuButton(setList, "BACK", () => ShowPage(mainPage));

            controlsPage = Page(ov, "Controls", "CONTROLS", new Vector2(760f, 820f));
            var ctlList = List(controlsPage, 0f);
            foreach (var action in GameInput.All) KeyRow(ctlList, action);
            Note(ctlList, "Click a key, then press the new one. Arrow keys always move.");
            MenuButton(ctlList, "RESET CONTROLS", () => { GameInput.ResetAll(); RefreshKeyLabels(); });
            MenuButton(ctlList, "BACK", () => ShowPage(mainPage));

            confirmPage = Page(ov, "Confirm", "MAIN MENU", new Vector2(620f, 420f));
            var cList = List(confirmPage, 0f);
            Note(cList, "Leave the level? Progress since the last door is lost.");
            MenuButton(cList, "YES, LEAVE", BackToMainMenu);
            MenuButton(cList, "STAY", () => ShowPage(mainPage));

            overlay.SetActive(false);
        }

        GameObject Page(RectTransform parent, string name, string title, Vector2 size)
        {
            var panel = Img(parent, name + " Page", panelSprite, Color.white);
            panel.GetComponent<Image>().type = Image.Type.Sliced;
            panel.sizeDelta = size;
            var t = Text(panel, "Title", title, 56f, Gold, titleFont);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            t.rectTransform.anchoredPosition = new Vector2(0f, -70f);
            t.rectTransform.sizeDelta = new Vector2(size.x, 80f);
            var rule = Img(panel, "Rule", null, (Color)GoldDark);
            rule.anchorMin = rule.anchorMax = new Vector2(0.5f, 1f);
            rule.anchoredPosition = new Vector2(0f, -118f);
            rule.sizeDelta = new Vector2(size.x * 0.6f, 3f);
            var seal = Img(panel, "Seal", null, (Color)Crimson);
            seal.anchorMin = seal.anchorMax = new Vector2(0.5f, 1f);
            seal.anchoredPosition = new Vector2(0f, -118f);
            seal.sizeDelta = new Vector2(14f, 14f);
            seal.localRotation = Quaternion.Euler(0, 0, 45f);
            return panel.gameObject;
        }

        RectTransform List(GameObject page, float extraTop)
        {
            var list = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup));
            var rect = (RectTransform)list.transform;
            rect.SetParent(page.transform, false);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(60f, 40f);
            rect.offsetMax = new Vector2(-60f, -140f - extraTop);
            var layout = list.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 14f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rect;
        }

        void MenuButton(RectTransform list, string label, UnityEngine.Events.UnityAction onClick)
        {
            var b = Img(list, label + " Button", buttonSprite, Color.white);
            b.sizeDelta = new Vector2(0f, 64f);
            var img = b.GetComponent<Image>();
            img.type = Image.Type.Sliced;
            var btn = b.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState { highlightedSprite = buttonHoverSprite, pressedSprite = buttonHoverSprite, selectedSprite = buttonSprite };
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var t = Text(b, "Label", label, 30f, Ivory, titleFont);
            Stretch(t.rectTransform);
        }

        void Section(RectTransform list, string label)
        {
            var t = Text(list, label, label, 24f, Gold, titleFont);
            t.alignment = TextAlignmentOptions.Left;
            t.rectTransform.sizeDelta = new Vector2(0f, 34f);
        }

        void Note(RectTransform list, string label)
        {
            var t = Text(list, "Note", label, 20f, new Color(0.85f, 0.78f, 0.66f, 1f), null);
            t.enableWordWrapping = true;
            t.rectTransform.sizeDelta = new Vector2(0f, 56f);
        }

        RectTransform Row(RectTransform list, string label, float height = 58f)
        {
            var row = Img(list, label + " Row", rowSprite, Color.white);
            row.GetComponent<Image>().type = Image.Type.Sliced;
            row.sizeDelta = new Vector2(0f, height);
            var t = Text(row, "Label", label, 24f, Ivory, titleFont);
            t.alignment = TextAlignmentOptions.Left;
            t.rectTransform.anchorMin = new Vector2(0f, 0f);
            t.rectTransform.anchorMax = new Vector2(0.45f, 1f);
            t.rectTransform.offsetMin = new Vector2(22f, 0f);
            t.rectTransform.offsetMax = Vector2.zero;
            return row;
        }

        void SliderRow(RectTransform list, string id, string label, string key, float def)
        {
            var row = Row(list, label);
            float value = PlayerPrefs.GetFloat(key, def);

            var value01 = Text(row, "Value", Mathf.RoundToInt(value * 100f).ToString(), 26f, Gold, titleFont);
            value01.rectTransform.anchorMin = new Vector2(0.88f, 0f);
            value01.rectTransform.anchorMax = new Vector2(1f, 1f);
            value01.rectTransform.offsetMin = value01.rectTransform.offsetMax = Vector2.zero;

            var go = new GameObject(id + " Slider", typeof(RectTransform), typeof(Slider));
            var rect = (RectTransform)go.transform;
            rect.SetParent(row, false);
            rect.anchorMin = new Vector2(0.45f, 0.5f);
            rect.anchorMax = new Vector2(0.86f, 0.5f);
            rect.sizeDelta = new Vector2(0f, 18f);
            var track = Img(rect, "Track", slotSprite, Color.white);
            track.GetComponent<Image>().type = Image.Type.Sliced;
            Stretch(track);
            var fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
            fillArea.SetParent(rect, false);
            Stretch(fillArea);
            fillArea.offsetMin = new Vector2(4f, 4f);
            fillArea.offsetMax = new Vector2(-4f, -4f);
            var fill = Img(fillArea, "Fill", null, (Color)Gold);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.sizeDelta = Vector2.zero;
            var handleArea = new GameObject("Handle Area", typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(rect, false);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(12f, 0f);
            handleArea.offsetMax = new Vector2(-12f, 0f);
            var handle = Img(handleArea, "Knob", knobSprite, Color.white);
            handle.sizeDelta = new Vector2(30f, 30f);

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            slider.onValueChanged.AddListener(v =>
            {
                value01.text = Mathf.RoundToInt(v * 100f).ToString();
                SetVolume(key, v);
            });
            sliders.Add(slider);
        }

        void ToggleRow(RectTransform list, string label, System.Func<bool> get, System.Action<bool> set)
        {
            var row = Row(list, label);
            var box = Img(row, "Box", buttonSprite, Color.white);
            box.GetComponent<Image>().type = Image.Type.Sliced;
            box.anchorMin = box.anchorMax = new Vector2(1f, 0.5f);
            box.pivot = new Vector2(1f, 0.5f);
            box.anchoredPosition = new Vector2(-18f, 0f);
            box.sizeDelta = new Vector2(130f, 44f);
            var t = Text(box, "State", get() ? "ON" : "OFF", 24f, get() ? (Color)Gold : (Color)Ivory, titleFont);
            Stretch(t.rectTransform);
            var btn = box.gameObject.AddComponent<Button>();
            btn.targetGraphic = box.GetComponent<Image>();
            btn.onClick.AddListener(() =>
            {
                bool v = !get();
                set(v);
                t.text = v ? "ON" : "OFF";
                t.color = v ? (Color)Gold : (Color)Ivory;
            });
        }

        void KeyRow(RectTransform list, GameInput.Action action)
        {
            var row = Row(list, GameInput.Label(action), 54f);
            var box = Img(row, "Key", buttonSprite, Color.white);
            box.GetComponent<Image>().type = Image.Type.Sliced;
            box.anchorMin = box.anchorMax = new Vector2(1f, 0.5f);
            box.pivot = new Vector2(1f, 0.5f);
            box.anchoredPosition = new Vector2(-14f, 0f);
            box.sizeDelta = new Vector2(240f, 42f);
            var t = Text(box, "Key Label", KeyName(GameInput.Get(action)), 22f, Ivory, titleFont);
            Stretch(t.rectTransform);
            keyLabels[action] = t;
            var btn = box.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState { highlightedSprite = buttonHoverSprite, pressedSprite = buttonHoverSprite };
            btn.targetGraphic = box.GetComponent<Image>();
            btn.onClick.AddListener(() => StartRebind(action));
        }

        Button IconButton(RectTransform parent, string name, Sprite icon, Vector2 pos)
        {
            var b = Img(parent, name, buttonSprite, Color.white);
            b.GetComponent<Image>().type = Image.Type.Sliced;
            b.anchorMin = b.anchorMax = b.pivot = new Vector2(1f, 1f);
            b.anchoredPosition = pos;
            b.sizeDelta = new Vector2(76f, 76f);
            var i = Img(b, "Icon", icon, Color.white);
            i.sizeDelta = new Vector2(48f, 48f);
            var btn = b.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState { highlightedSprite = buttonHoverSprite, pressedSprite = buttonHoverSprite };
            btn.targetGraphic = b.GetComponent<Image>();
            return btn;
        }

        // ---------------- helpers ----------------

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        RectTransform Img(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            return rect;
        }

        TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.enableWordWrapping = false;
            return t;
        }

        // ---------------- pixel-art sprites ----------------

        void BuildSprites()
        {
            panelSprite = Frame(48, Lacquer, LacquerLight, Gold, GoldDark, 4, true);
            buttonSprite = Frame(24, LacquerLight, Lacquer, GoldDark, Lacquer, 3, false);
            buttonHoverSprite = Frame(24, new Color32(92, 48, 34, 255), LacquerLight, Gold, GoldDark, 3, false);
            rowSprite = Frame(16, new Color32(36, 24, 24, 255), new Color32(40, 27, 26, 255), new Color32(70, 46, 30, 255), Lacquer, 2, false);
            slotSprite = Frame(12, new Color32(16, 10, 12, 255), new Color32(16, 10, 12, 255), GoldDark, Lacquer, 2, false);
            knobSprite = Pixels(new[]
            {
                "....GGGG....",
                "..GGYYYYGG..",
                ".GYYIIIIYYG.",
                ".GYIIIIIIYG.",
                "GYIIICCIIIYG",
                "GYIICCCCIIYG",
                "GYIICCCCIIYG",
                "GYIIICCIIIYG",
                ".GYIIIIIIYG.",
                ".GYYIIIIYYG.",
                "..GGYYYYGG..",
                "....GGGG....",
            });
            pauseIcon = Pixels(new[]
            {
                "................",
                "................",
                "...YYYY..YYYY...",
                "...YIIY..YIIY...",
                "...YIIY..YIIY...",
                "...YIIY..YIIY...",
                "...YIIY..YIIY...",
                "...YIIY..YIIY...",
                "...YIIY..YIIY...",
                "...YIIY..YIIY...",
                "...YIIY..YIIY...",
                "...YIIY..YIIY...",
                "...YYYY..YYYY...",
                "................",
                "................",
                "................",
            });
            musicIcon = MusicNote(false);
            musicOffIcon = MusicNote(true);
        }

        // beamed double note drawn at 32x32: gold fill, dark outline; "off" adds a crimson slash
        static Sprite MusicNote(bool off)
        {
            const int n = 32;
            var fill = new bool[n, n];
            System.Action<float, float> head = (cx, cy) =>
            {
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = x - cx, dy = y - cy;
                        float rx = dx * 0.94f + dy * 0.34f, ry = -dx * 0.34f + dy * 0.94f;
                        if (rx * rx / 21f + ry * ry / 10f <= 1f) fill[x, y] = true;
                    }
            };
            head(9f, 7f);
            head(23f, 10f);
            for (int y = 7; y <= 26; y++) { fill[13, y] = true; fill[14, y] = true; }
            for (int y = 10; y <= 29; y++) { fill[27, y] = true; fill[28, y] = true; }
            for (int x = 13; x <= 28; x++)
            {
                float top = Mathf.Lerp(26f, 29f, (x - 13) / 15f);
                for (int y = Mathf.RoundToInt(top) - 4; y <= Mathf.RoundToInt(top); y++)
                    if (y >= 0 && y < n) fill[x, y] = true;
            }

            var slash = new bool[n, n];
            if (off)
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        if (Mathf.Abs((x - 2) - (29 - y)) <= 2 && x >= 2 && x <= 29) slash[x, y] = true;

            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            System.Func<bool[,], int, int, bool> near = (m, x, y) =>
            {
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int px = x + ox, py = y + oy;
                        if (px >= 0 && py >= 0 && px < n && py < n && m[px, py]) return true;
                    }
                return false;
            };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Color32 c = Clear;
                    if (fill[x, y]) c = (y > 6 && x % 4 == 0 && fill[x, y]) ? Gold : Gold;
                    else if (near(fill, x, y)) c = Lacquer;
                    if (fill[x, y] && (!near(fill, x + 1, y + 1) || (x + 1 < n && y + 1 < n && !fill[x + 1, y + 1]))) c = new Color32(255, 214, 120, 255);
                    if (off)
                    {
                        if (slash[x, y]) c = Crimson;
                        else if (near(slash, x, y)) c = Lacquer;
                    }
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        // rounded lacquer box with a gold rim and corner studs, sliced so it scales cleanly
        Sprite Frame(int size, Color32 fill, Color32 fillLight, Color32 rim, Color32 rimDark, int border, bool studs)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                    bool corner = (x < 1 || x > size - 2) && (y < 1 || y > size - 2);
                    Color32 c;
                    if (corner) c = Clear;
                    else if (edge == 0) c = rimDark;
                    else if (edge < border) c = rim;
                    else if (edge == border) c = rimDark;
                    else c = y > size / 2 ? fillLight : fill;
                    if (studs && edge >= 2 && edge <= 3 &&
                        ((x >= 2 && x <= 3) || (x >= size - 4 && x <= size - 3)) &&
                        ((y >= 2 && y <= 3) || (y >= size - 4 && y <= size - 3))) c = Crimson;
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            int b = border + 2;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite Pixels(string[] rows)
        {
            int h = rows.Length, w = rows[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char ch = rows[h - 1 - y][x];
                    Color32 c = ch == 'Y' ? GoldDark : ch == 'I' ? Gold : ch == 'G' ? GoldDark : ch == 'C' ? Crimson : Clear;
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
