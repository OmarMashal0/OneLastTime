using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    // The title screen. Everything you see is laid out in the scene under UI/Canvas_MainMenu: the painted artwork
    // (logo and menu words are part of the painting), an invisible hotspot over each word, the sword cursor,
    // the glow, Ryu's breathing layer and the raccoon. This script only drives them: it moves the cursor and glow
    // to the selected hotspot, slashes the chosen word, and runs its action. Mouse, W/S/arrows and Enter/Space/E.
    public class MainMenu : MonoBehaviour
    {
        [Header("Scene objects")]
        [SerializeField] private RectTransform art;
        [SerializeField] private RectTransform[] hotspots = new RectTransform[5];   // New Journey, Continue, Memories, Settings, Exit
        [SerializeField] private Image cursor;
        [SerializeField] private Image glow;
        [SerializeField] private Image veil;
        [SerializeField] private RectTransform ryu;
        [SerializeField] private Image fade;
        [SerializeField] private AudioSource music;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.6f;
        [SerializeField] private string newGameScene = "01_MuseumApproach";

        // artwork size in pixels; boxes are (x0, y0, x1, y1) from the top-left, read from the hotspots
        const float ArtW = 1280f, ArtH = 714f;

        class Entry
        {
            public string name;
            public Vector4 box;
            public System.Action action;
            public bool enabled = true;
        }

        readonly Entry[] entries = new Entry[5];
        RectTransform memoriesPanel;
        int selected;
        bool memoriesOpen, loading, cutting;
        float fadeIn = 1f;

        static readonly string[,] Levels =
        {
            { "01_MuseumApproach", "LEVEL 1  -  APPROACH", "2" },
            { "02_MuseumStealth", "LEVEL 1  -  STEALTH", "3" },
            { "03_MuseumEscape", "LEVEL 1  -  ESCAPE", "4" },
            { "L2_A_VillageChase", "LEVEL 2  -  VILLAGE CHASE", "5" },
            { "L2_B_NoticeboardDecode", "LEVEL 2  -  NOTICEBOARD", "6" },
            { "Hidden_Rabbit_Boss", "LEVEL 2  -  HIDDEN RABBIT", "16" },
            { "L3_A_BambooTrail", "LEVEL 3  -  BAMBOO TRAIL", "7" },
            { "L3_B_RiverCrossing", "LEVEL 3  -  RIVER CROSSING", "8" },
            { "L4_A_TempleCollapse", "LEVEL 4  -  TEMPLE COLLAPSE", "9" },
            { "L4_B_VisionsAndReina", "LEVEL 4  -  VISIONS", "10" },
            { "L4_C_Reina", "LEVEL 4  -  REINA", "11" },
            { "L5_A_HallwayCollapse", "LEVEL 5  -  HIDEOUT", "13" },
            { "L5_B_YamiFinalBattle", "LEVEL 5  -  YAMI", "14" },
        };

        void Start()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            GameInput.Blocked = false;
            System.Action[] actions = { NewJourney, Continue, OpenMemories, OpenSettings, Quit };
            for (int i = 0; i < entries.Length; i++)
            {
                int index = i;
                entries[i] = new Entry { name = hotspots[i].name, box = Box(hotspots[i]), action = actions[i] };
                var h = hotspots[i].gameObject.AddComponent<Hotspot>();
                h.onEnter = () => { if (!Blocked && entries[index].enabled) Select(index); };
                h.onClick = () => { if (!Blocked && entries[index].enabled) Activate(index); };
            }
            entries[1].enabled = GameSave.HasSave;
            veil.enabled = !GameSave.HasSave;

            BuildMemories((RectTransform)art.parent);
            MenuSfx.QuietThisFrame();
            Select(GameSave.HasSave ? 1 : 0);
            if (music != null) music.volume = 0f;
        }

        static Vector2 Norm(float x, float y) { return new Vector2(x / ArtW, 1f - y / ArtH); }

        // a hotspot's anchors as a pixel box on the artwork
        static Vector4 Box(RectTransform r)
        {
            return new Vector4(r.anchorMin.x * ArtW, (1f - r.anchorMax.y) * ArtH, r.anchorMax.x * ArtW, (1f - r.anchorMin.y) * ArtH);
        }

        bool Blocked => memoriesOpen || loading || GameMenu.OverlayOpen;

        void Update()
        {
            if (ryu != null)
            {
                float b = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / 4.2f);
                ryu.localScale = new Vector3(1f + b * 0.012f, 1f + b * 0.035f, 1f);
            }
            if (music != null)
            {
                float target = musicVolume * GameMenu.MasterVolume * GameMenu.MusicVolume * (GameMenu.MusicOn ? 1f : 0f);
                if (loading) target = 0f;
                music.volume = Mathf.MoveTowards(music.volume, target, Time.unscaledDeltaTime * (loading ? 1.2f : 0.35f));
            }

            if (fadeIn > 0f && !loading)
            {
                fadeIn -= Time.unscaledDeltaTime / 1.2f;
                fade.color = new Color(0f, 0f, 0f, Mathf.Max(0f, fadeIn));
            }

            // the sword bobs beside the selected word and the glow breathes
            var bx = entries[selected].box;
            if (!cutting)
            {
                cursor.rectTransform.anchorMin = cursor.rectTransform.anchorMax = Norm(bx.x - 44f, (bx.y + bx.w) * 0.5f);
                cursor.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(Time.unscaledTime * 4f) * 6f, 0f);
            }
            glow.color = new Color(1f, 0.82f, 0.45f, 0.28f + 0.1f * Mathf.Sin(Time.unscaledTime * 2.5f));

            if (loading) return;
            if (memoriesOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) CloseMemories();
                return;
            }
            if (GameMenu.OverlayOpen) return;

            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Move(1);
            else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Move(-1);
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
                     Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E)) Activate(selected);
        }

        void Move(int dir)
        {
            int i = selected;
            for (int n = 0; n < entries.Length; n++)
            {
                i = (i + dir + entries.Length) % entries.Length;
                if (entries[i].enabled) { Select(i); return; }
            }
        }

        void Select(int index)
        {
            if (index != selected) MenuSfx.Move();
            selected = index;
            var b = entries[index].box;
            glow.rectTransform.anchorMin = Norm(b.x - 40f, b.w + 18f);
            glow.rectTransform.anchorMax = Norm(b.z + 40f, b.y - 18f);
            glow.rectTransform.offsetMin = glow.rectTransform.offsetMax = Vector2.zero;
        }

        void Activate(int index)
        {
            if (loading || cutting || !entries[index].enabled) return;
            StartCoroutine(SwordCut(index));
        }

        // the sword cursor slashes through the chosen word: the word splits along the cut, then the action runs
        IEnumerator SwordCut(int index)
        {
            cutting = true;
            MenuSfx.Confirm();
            var b = entries[index].box;
            float midY = (b.y + b.w) * 0.5f;

            var gap = MenuKit.NewImage(art, "Cut Gap", MainMenuAmbience.SoftBlob(), new Color(0.05f, 0.08f, 0.1f, 0f));
            gap.raycastTarget = false;
            gap.rectTransform.anchorMin = Norm(b.x - 14f, b.w + 6f);
            gap.rectTransform.anchorMax = Norm(b.z + 14f, b.y - 6f);
            gap.rectTransform.offsetMin = gap.rectTransform.offsetMax = Vector2.zero;
            var top = Half(b.x, b.y, b.z, midY);
            var bottom = Half(b.x, midY, b.z, b.w);

            var streak = MenuKit.NewImage(art, "Slash", null, new Color(1f, 0.97f, 0.88f, 0.95f));
            streak.raycastTarget = false;
            var sr = streak.rectTransform;
            sr.anchorMin = sr.anchorMax = Norm(b.x - 30f, midY);
            sr.pivot = new Vector2(0f, 0.5f);
            sr.localRotation = Quaternion.Euler(0f, 0f, -4f);

            float width = ((b.z - b.x) + 70f) / ArtW * art.rect.width;
            cursor.transform.SetAsLastSibling();
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.16f)
            {
                float e = 1f - (1f - t) * (1f - t);
                cursor.rectTransform.anchorMin = cursor.rectTransform.anchorMax = Norm(Mathf.Lerp(b.x - 44f, b.z + 30f, e), midY);
                sr.sizeDelta = new Vector2(width * e, 5f);
                yield return null;
            }

            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.3f)
            {
                float e = 1f - (1f - t) * (1f - t);
                top.anchoredPosition = new Vector2(-10f * e, 7f * e);
                top.localRotation = Quaternion.Euler(0f, 0f, 2.5f * e);
                bottom.anchoredPosition = new Vector2(10f * e, -7f * e);
                bottom.localRotation = Quaternion.Euler(0f, 0f, -1.5f * e);
                gap.color = new Color(0.05f, 0.08f, 0.1f, 0.85f * e);
                streak.color = new Color(1f, 0.97f, 0.88f, 0.95f * (1f - t));
                sr.sizeDelta = new Vector2(width, 5f * (1f - t) + 1f);
                yield return null;
            }

            entries[index].action();
            yield return new WaitForSecondsRealtime(0.25f);
            if (!loading)
            {
                Destroy(gap.gameObject);
                Destroy(top.gameObject);
                Destroy(bottom.gameObject);
                Destroy(streak.gameObject);
            }
            cutting = false;
        }

        // a copy of one strip of the painting, laid exactly over the original
        RectTransform Half(float x0, float y0, float x1, float y1)
        {
            var go = new GameObject("Cut Half", typeof(RectTransform), typeof(RawImage));
            var r = (RectTransform)go.transform;
            r.SetParent(art, false);
            r.anchorMin = Norm(x0, y1);
            r.anchorMax = Norm(x1, y0);
            r.offsetMin = r.offsetMax = Vector2.zero;
            var img = go.GetComponent<RawImage>();
            img.raycastTarget = false;
            img.texture = art.GetComponent<Image>().sprite.texture;
            img.uvRect = new Rect(x0 / ArtW, 1f - y1 / ArtH, (x1 - x0) / ArtW, (y1 - y0) / ArtH);
            return r;
        }

        // ---------------- actions ----------------

        void NewJourney()
        {
            GameSave.ClearLast();
            LoadScene(newGameScene);
        }

        void Continue()
        {
            string scene = GameSave.LastScene;
            if (string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene)) scene = newGameScene;
            LoadScene(scene);
        }

        void OpenSettings()
        {
            if (GameMenu.Instance != null) GameMenu.Instance.OpenSettingsFromMainMenu();
        }

        void Quit()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        void LoadScene(string scene)
        {
            if (loading) return;
            loading = true;
            StartCoroutine(FadeAndLoad(scene));
        }

        IEnumerator FadeAndLoad(string scene)
        {
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
            {
                fade.color = new Color(0f, 0f, 0f, t / 0.5f);
                yield return null;
            }
            fade.color = Color.black;
            SceneManager.LoadScene(scene);
        }

        // ---------------- memories (level select) ----------------

        void BuildMemories(RectTransform root)
        {
            var style = MenuStyle.Scroll;
            var dim = MenuKit.NewImage(root, "Memories Dim", null, new Color(0.02f, 0.01f, 0.03f, 0.6f), true);
            MenuKit.Stretch(dim.rectTransform);

            var panel = MenuKit.NewRect("Memories Panel", dim.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(880f, 100f);
            var bg = panel.gameObject.AddComponent<Image>();
            bg.sprite = MenuKit.Scroll;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 0.25f;
            var vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(64, 64, 56, 60);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var title = MenuKit.NewText(panel, "Title", "MEMORIES", 52f, style.normal);
            MenuKit.Size(title.rectTransform, 72f);
            var rule = MenuKit.NewImage(panel, "Rule", null, style.rule);
            MenuKit.Size(rule.rectTransform, 3f);
            MenuKit.Size(MenuKit.NewRect("Gap", panel), 12f);

            var viewport = MenuKit.NewRect("Chapters", panel);
            MenuKit.Size(viewport, 520f);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35f;
            var content = MenuKit.NewRect("Chapter List", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = new Vector2(-28f, 0);
            content.anchoredPosition = new Vector2(-14f, 0);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;

            var track = MenuKit.NewImage(viewport, "Scroll Track", null, new Color(style.rule.r, style.rule.g, style.rule.b, .22f), true);
            track.rectTransform.anchorMin = new Vector2(1, 0);
            track.rectTransform.anchorMax = Vector2.one;
            track.rectTransform.offsetMin = new Vector2(-14, 8);
            track.rectTransform.offsetMax = new Vector2(-4, -8);
            var thumb = MenuKit.NewImage(track.transform, "Scroll Handle", null, style.header, true);
            MenuKit.Stretch(thumb.rectTransform);
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = thumb.rectTransform;
            scrollbar.targetGraphic = thumb;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            for (int i = 0; i < Levels.GetLength(0); i++)
            {
                if (i > 0 && Levels[i, 1].Substring(0, 7) != Levels[i - 1, 1].Substring(0, 7))
                {
                    var separator = MenuKit.NewRect("Level Separator", content);
                    MenuKit.Size(separator, 16f);
                    var line = MenuKit.NewImage(separator, "Line", null, new Color(style.rule.r, style.rule.g, style.rule.b, .5f));
                    line.raycastTarget = false;
                    line.rectTransform.anchorMin = new Vector2(.08f, .5f);
                    line.rectTransform.anchorMax = new Vector2(.92f, .5f);
                    line.rectTransform.offsetMin = new Vector2(0, -1);
                    line.rectTransform.offsetMax = new Vector2(0, 1);
                }
                string scene = Levels[i, 0];
                int build = int.Parse(Levels[i, 2]);
                bool unlocked = i == 0 || GameSave.FurthestBuildIndex >= build;
                var b = MenuKit.AddButton(content, Levels[i, 1] + (unlocked ? "" : " [LOCKED]"), 18f, 48f, style, () => { CloseMemories(); LoadScene(scene); });
                b.interactable = unlocked;
                b.gameObject.AddComponent<MemoryScrollFocus>().scroll = scroll;
                b.GetComponent<MenuItemFx>().Refresh();
            }
            MenuKit.AddButton(panel, "BACK", 30f, 56f, style, CloseMemories);
            MenuKit.ApplyPressStartMenu(panel);

            memoriesPanel = (RectTransform)dim.transform;
            memoriesPanel.SetSiblingIndex(fade.transform.GetSiblingIndex());   // under the fade
            memoriesPanel.gameObject.SetActive(false);
        }

        void OpenMemories()
        {
            memoriesOpen = true;
            memoriesPanel.gameObject.SetActive(true);
            var first = memoriesPanel.GetComponentInChildren<Selectable>(false);
            if (first != null && first.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        void CloseMemories()
        {
            memoriesOpen = false;
            memoriesPanel.gameObject.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        class Hotspot : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
        {
            public System.Action onEnter, onClick;
            public void OnPointerEnter(PointerEventData e) { if (onEnter != null) onEnter(); }
            public void OnPointerClick(PointerEventData e) { if (onClick != null) onClick(); }
        }
    }

    sealed class MemoryScrollFocus : MonoBehaviour, ISelectHandler
    {
        public ScrollRect scroll;
        public void OnSelect(BaseEventData data)
        {
            Canvas.ForceUpdateCanvases();
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, transform);
            Rect viewport = scroll.viewport.rect;
            float shift = bounds.max.y > viewport.yMax ? viewport.yMax - bounds.max.y :
                bounds.min.y < viewport.yMin ? viewport.yMin - bounds.min.y : 0;
            scroll.StopMovement();
            scroll.content.anchoredPosition += Vector2.up * shift;
        }
    }
}
