using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    public struct MenuStyle
    {
        public Color normal, hot, dim, header, rule;

        // dark pause-menu look: ivory text, gold highlight
        public static MenuStyle Dark => new MenuStyle
        {
            normal = new Color32(240, 232, 214, 255),
            hot = new Color32(238, 178, 40, 255),
            dim = new Color32(120, 108, 96, 255),
            header = new Color32(190, 140, 40, 255),
            rule = new Color32(140, 92, 24, 255)
        };

        // ink on a parchment scroll: the pause sub-pages
        public static MenuStyle Scroll => new MenuStyle
        {
            normal = new Color32(52, 32, 24, 255),
            hot = new Color32(176, 34, 28, 255),
            dim = new Color32(150, 128, 100, 255),
            header = new Color32(128, 74, 30, 255),
            rule = new Color32(150, 104, 52, 255)
        };
    }

    // small helpers shared by the pause menu and the main menu: UI builders and generated pixel sprites
    public static class MenuKit
    {
        static TMP_FontAsset font;
        static TMP_FontAsset combatFont;
        public static TMP_FontAsset CombatFont => combatFont != null ? combatFont : (combatFont = Resources.Load<TMP_FontAsset>("Fonts/PressStart2P-Regular SDF"));
        public static void ApplyPressStartMenu(Transform root)
        {
            if (CombatFont == null || root == null) return;
            foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.font = CombatFont;
                bool title = text.name == "Title";
                float size = title ? (text.text == "PAUSED" ? 72f : 40f) : text.name == "Note" ? 20f : text.name.EndsWith(" Header") ? 24f : 30f;
                text.enableAutoSizing = true;
                text.fontSizeMin = title ? 28f : 18f;   // only shrinks a label that truly does not fit
                text.fontSizeMax = size;
                text.fontSize = size;
            }
        }
        public static bool UsesPressStart => UnityEngine.SceneManagement.SceneManager.GetActiveScene().path.StartsWith("Assets/Level1_Museum/") || UnityEngine.SceneManagement.SceneManager.GetActiveScene().path.StartsWith("Assets/Level4_Temple/");
        static TMP_FontAsset forestFont;
        public static TMP_FontAsset Font
        {
            get
            {
                if (UsesPressStart)
                {
                    var museumFont = CombatFont;
                    if (museumFont != null) return museumFont;
                }
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path.StartsWith("Assets/Level3_Bamboo/"))
                {
                    if (forestFont == null)
                        foreach (var candidate in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                            if (candidate.name == "IMFellEnglishSC-Regular SDF") { forestFont = candidate; break; }
                    if (forestFont != null) return forestFont;
                }
                if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts/Lato SDF");
                return font;
            }
        }

        static Sprite rightRoundedBar;
        public static Sprite RightRoundedBar => rightRoundedBar != null ? rightRoundedBar : (rightRoundedBar = CreateRightRoundedBar());

        static Sprite CreateRightRoundedBar()
        {
            const int width = 128, height = 40;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "CounterBar";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float radius = height * 0.5f;
                    float dx = Mathf.Max(0f, x + 0.5f - (width - radius));
                    float dy = y + 0.5f - radius;
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * width + x] = new Color(1, 1, 1, alpha);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * 0.5f,
                100f, 0, SpriteMeshType.FullRect, new Vector4(0, 0, height * 0.5f, 0));
        }

        // ---------------- builders ----------------

        public static GameObject NewScreenUI(UnityEngine.SceneManagement.Scene scene, string name, int sortingOrder, bool interactive = false)
        {
            if (scene.path.StartsWith("Assets/Level4_Temple/Scenes/", System.StringComparison.Ordinal))
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    var shared = System.Array.Find(root.GetComponentsInChildren<Canvas>(), item => item.name == "Canvas");
                    if (shared == null) continue;

                    var rect = NewRect(name, shared.transform);
                    Stretch(rect);
                    if (interactive && shared.GetComponent<GraphicRaycaster>() == null)
                        shared.gameObject.AddComponent<GraphicRaycaster>();
                    if (!interactive) rect.SetAsFirstSibling();
                    return rect.gameObject;
                }
            }

            var screen = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = screen.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = screen.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            if (interactive) screen.AddComponent<GraphicRaycaster>();
            return screen;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        public static Image NewImage(Transform parent, string name, Sprite sprite, Color color, bool raycast = false)
        {
            var rect = NewRect(name, parent);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static TextMeshProUGUI NewText(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rect = NewRect(name, parent);
            var t = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            t.text = text;
            t.fontSize = size;
            if (UsesPressStart) { t.enableAutoSizing = false; t.fontSize = size * 0.8f; t.margin = new Vector4(2, 1, 2, 1); }   // the pixel font runs wide; fixed size so rows never shrink it
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        public static LayoutElement Size(Component c, float height, float width = -1f)
        {
            var le = c.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            if (width >= 0f) le.preferredWidth = width;
            return le;
        }

        // a centred text item with a sword cursor that appears when it is hovered or selected
        public static Button AddButton(RectTransform parent, string label, float fontSize, float height, MenuStyle style, UnityAction onClick)
        {
            var rect = NewRect(label + " Button", parent);
            Size(rect, height);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;

            var text = NewText(rect, "Label", label, fontSize, style.normal);
            Stretch(text.rectTransform);

            var cursor = NewImage(rect, "Cursor", Sword, Color.white);
            var cr = cursor.rectTransform;
            cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.sizeDelta = new Vector2(fontSize * 1.35f, fontSize * 0.5f);
            cr.anchoredPosition = new Vector2(-(text.preferredWidth * 0.5f + fontSize * 1.05f), 0f);
            cursor.enabled = false;

            rect.gameObject.AddComponent<MenuItemFx>().Init(new[] { text }, cursor, style, fontSize * 1.05f);
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        // a left-aligned row (label on the left, room for a value on the right) with the cursor in the margin
        public static RectTransform AddRow(RectTransform parent, string label, float fontSize, float height, MenuStyle style,
            out TextMeshProUGUI labelText, out Image cursor)
        {
            var row = NewRect(label + " Row", parent);
            Size(row, height);
            labelText = NewText(row, "Label", label, fontSize, style.normal, TextAlignmentOptions.MidlineLeft);
            var lr = labelText.rectTransform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = new Vector2(0.5f, 1f);
            float cursorWidth = Mathf.Min(fontSize * 1.9f, 110f);
            lr.offsetMin = new Vector2(Mathf.Max(64f, cursorWidth + 18f), 0f);   // text starts after the sword
            lr.offsetMax = Vector2.zero;

            cursor = NewImage(row, "Cursor", Sword, Color.white);
            var cr = cursor.rectTransform;
            cr.anchorMin = cr.anchorMax = new Vector2(0f, 0.5f);
            cr.pivot = new Vector2(0f, 0.5f);
            cr.anchoredPosition = new Vector2(6f, 0f);
            cr.sizeDelta = new Vector2(cursorWidth, cursorWidth * 0.37f);
            cursor.enabled = false;
            return row;
        }

        // ---------------- generated pixel sprites ----------------

        static Sprite pauseIcon, noteIcon, sword;

        static Texture2D Tex(int w, int h, FilterMode mode)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = mode, wrapMode = TextureWrapMode.Clamp };
        }

        static Sprite ToSprite(Texture2D tex, float ppu, Vector4 border = default(Vector4))
        {
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
        }

        // two bold bars
        public static Sprite PauseIcon
        {
            get
            {
                if (pauseIcon != null) return pauseIcon;
                var tex = Tex(16, 16, FilterMode.Point);
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        bool bar = (x >= 3 && x <= 6) || (x >= 9 && x <= 12);
                        tex.SetPixel(x, y, bar && y >= 2 && y <= 13 ? Color.white : Color.clear);
                    }
                return pauseIcon = ToSprite(tex, 100f);
            }
        }

        // beamed double note
        public static Sprite NoteIcon
        {
            get
            {
                if (noteIcon != null) return noteIcon;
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
                    int top = Mathf.RoundToInt(Mathf.Lerp(26f, 29f, (x - 13) / 15f));
                    for (int y = top - 4; y <= top; y++)
                        if (y >= 0 && y < n) fill[x, y] = true;
                }
                var tex = Tex(n, n, FilterMode.Point);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        tex.SetPixel(x, y, fill[x, y] ? Color.white : Color.clear);
                return noteIcon = ToSprite(tex, 100f);
            }
        }

        // little katana pointing right: used as the menu cursor
        public static Sprite Sword
        {
            get
            {
                if (sword != null) return sword;
                const int w = 36, h = 13;
                var c = new Color32[w, h];
                Color32 clear = new Color32(0, 0, 0, 0);
                for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) c[x, y] = clear;
                Color32 wrap = new Color32(176, 36, 36, 255), wrapDark = new Color32(110, 20, 24, 255);
                Color32 gold = new Color32(236, 176, 40, 255), goldDark = new Color32(160, 104, 24, 255);
                Color32 steel = new Color32(226, 232, 238, 255), steelDark = new Color32(150, 160, 172, 255);
                for (int x = 2; x <= 11; x++) for (int y = 5; y <= 7; y++) c[x, y] = (x % 3 == 0) ? wrapDark : wrap;
                for (int y = 4; y <= 8; y++) { c[0, y] = gold; c[1, y] = goldDark; }
                for (int y = 2; y <= 10; y++) { c[12, y] = gold; c[13, y] = goldDark; }
                for (int x = 14; x <= 34; x++)
                {
                    c[x, 6] = steel;
                    c[x, 7] = steel;
                    if (x < 31) c[x, 5] = steelDark;
                    if (x >= 31) c[x, 5] = clear;
                    if (x >= 33) c[x, 7] = clear;
                }
                c[35, 6] = steel;
                var tex = Tex(w, h, FilterMode.Point);
                Color32 ink = new Color32(26, 16, 18, 255);
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                    {
                        Color32 v = c[x, y];
                        if (v.a == 0)
                        {
                            bool near = (x > 0 && c[x - 1, y].a > 0) || (x < w - 1 && c[x + 1, y].a > 0) ||
                                        (y > 0 && c[x, y - 1].a > 0) || (y < h - 1 && c[x, y + 1].a > 0);
                            if (near) v = ink;
                        }
                        tex.SetPixel(x, y, v);
                    }
                return sword = ToSprite(tex, 100f);
            }
        }

        static Sprite scroll, plaque, slash;

        static Color32 Shade(Color32 c, float k)
        {
            return new Color32((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), c.a);
        }

        // pixel-art hanging scroll: lacquered wooden rods with gold caps, aged parchment between.
        // 9-sliced: the rods stretch sideways, the parchment stretches both ways.
        public static Sprite Scroll
        {
            get
            {
                if (scroll != null) return scroll;
                const int w = 48, h = 48, rod = 7;
                var tex = Tex(w, h, FilterMode.Point);
                var wood = new Color32(74, 38, 24, 255);
                var gold = new Color32(214, 160, 58, 255);
                var paper = new Color32(232, 214, 176, 255);

                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Color32 v = new Color32(0, 0, 0, 0);
                        bool rodRow = y < rod || y >= h - rod;
                        if (rodRow)
                        {
                            int ry = y < rod ? y : h - 1 - y;          // 0 = outer edge
                            bool cap = x < 4 || x >= w - 4;
                            if (ry == 0 || ry == rod - 1) v = cap ? Shade(gold, 0.55f) : Shade(wood, 0.55f);
                            else
                            {
                                v = cap ? gold : wood;
                                if (ry == 2) v = cap ? Shade(gold, 1.25f) : Shade(wood, 1.45f);   // shine line
                                if (ry == rod - 2) v = Shade(v, 0.75f);
                            }
                            if (cap && (x == 0 || x == w - 1)) v = Shade(gold, 0.5f);
                        }
                        else if (x >= 3 && x < w - 3)
                        {
                            int ex = Mathf.Min(x - 3, w - 4 - x);
                            v = paper;
                            if (ex == 0) v = Shade(paper, 0.55f);
                            else if (ex == 1) v = Shade(paper, 0.8f);
                            else if (ex == 2) v = Shade(paper, 0.9f);
                            if (y == rod || y == h - rod - 1) v = Shade(paper, 0.7f);   // shadow under the rods

                        }
                        tex.SetPixel(x, y, v);
                    }
                return scroll = ToSprite(tex, 100f, new Vector4(10, 10, 10, 10));
            }
        }

        // small lacquered wooden plaque with a gold bevel, for the corner buttons
        public static Sprite Plaque
        {
            get
            {
                if (plaque != null) return plaque;
                const int n = 20;
                var tex = Tex(n, n, FilterMode.Point);
                var wood = new Color32(58, 30, 22, 235);
                var gold = new Color32(200, 146, 52, 255);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(n - 1 - x, n - 1 - y));
                        bool corner = (x == 0 || x == n - 1) && (y == 0 || y == n - 1);
                        Color32 v = wood;
                        if (corner) v = new Color32(0, 0, 0, 0);
                        else if (edge == 0) v = new Color32(24, 12, 10, 255);
                        else if (edge == 1) v = (y >= n - 2 || x <= 1) ? Shade(gold, 1.2f) : Shade(gold, 0.7f);
                        else if (edge == 2) v = new Color32(30, 15, 12, 245);
                        else if ((x + y * 3) % 7 == 0) v = Shade(wood, 1.18f);   // wood grain flecks
                        tex.SetPixel(x, y, v);
                    }
                return plaque = ToSprite(tex, 100f);
            }
        }

        // pixel diagonal slash shown over the note when music is off
        public static Sprite Slash
        {
            get
            {
                if (slash != null) return slash;
                const int n = 16;
                var tex = Tex(n, n, FilterMode.Point);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        int d = x - (n - 1 - y);
                        Color c = Color.clear;
                        if (d == 0 || d == 1) c = new Color32(210, 44, 40, 255);
                        else if (d == -1 || d == 2) c = new Color32(40, 10, 10, 255);
                        tex.SetPixel(x, y, c);
                    }
                return slash = ToSprite(tex, 100f);
            }
        }

    }

    // colours a menu item's labels and shows its cursor while hovered or selected (keyboard and mouse share one highlight)
    public class MenuItemFx : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
    {
        TextMeshProUGUI[] labels;
        Image cursor;
        MenuStyle style;
        float centeredGap;

        public void Init(TextMeshProUGUI[] texts, Image cursorImage, MenuStyle menuStyle, float centredCursorGap = 0f)
        {
            labels = texts;
            cursor = cursorImage;
            style = menuStyle;
            centeredGap = centredCursorGap;
            Apply(false);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            var s = GetComponent<Selectable>();
            if (s != null && s.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnSelect(BaseEventData e)
        {
            Apply(true);
            MenuSfx.Move();
        }
        public void OnDeselect(BaseEventData e) { Apply(false); }

        void OnEnable()
        {
            Apply(EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject);
        }

        public void Refresh()
        {
            Apply(EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject);
        }

        void Apply(bool on)
        {
            if (labels == null) return;
            var s = GetComponent<Selectable>();
            bool dim = s != null && !s.IsInteractable();
            foreach (var t in labels)
                if (t != null) t.color = dim ? style.dim : (on ? style.hot : style.normal);
            if (cursor != null)
            {
                if (on && centeredGap > 0f && labels.Length > 0 && labels[0] != null)
                    cursor.rectTransform.anchoredPosition = new Vector2(-(labels[0].preferredWidth * 0.5f + centeredGap), 0f);
                cursor.enabled = on && !dim;
            }
        }
    }
}
