using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    // The objectives list in the top-right corner, under the pause and music buttons.
    // It builds itself in the scenes listed in Quests() and watches each puzzle's own state, so the
    // level scripts do not need to know it exists. A finished objective gets a red brush slash and fades.
    public sealed class QuestList : MonoBehaviour
    {
        sealed class Quest
        {
            public string text;
            public Func<bool> done;
            public TextMeshProUGUI label;
            public Image slash, bullet, check;
            public float slashTime = -1f;   // -1 = not finished yet
        }

        static readonly Color Ivory = new Color32(244, 234, 214, 255);
        static readonly Color Gold = new Color32(240, 196, 102, 255);
        static readonly Color Muted = new Color32(170, 140, 80, 255);
        const float SlashSeconds = 0.4f;

        readonly List<Quest> quests = new List<Quest>();
        CanvasGroup group;
        PlayerMovement movement;
        RectTransform scroll;
        float fullHeight, unroll;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || Quests(scene.name) == null) return;
            new GameObject("Quest List").AddComponent<QuestList>();
        }

        // ---------- what each scene asks of Ryu ----------
        static List<(string, Func<bool>)> Quests(string scene)
        {
            switch (scene)
            {
                case "01_MuseumApproach":
                    return new List<(string, Func<bool>)>
                    {
                        ("Hear out the villagers", () => Find("NPCConfrontation", o => Get<bool>(o, "HasTriggered"))),
                        ("Enter the museum", () => Find("DoorTeleport", o => Get<bool>(o, "IsTransitioning"))),
                    };
                case "02_MuseumStealth":
                    return new List<(string, Func<bool>)>
                    {
                        ("Hide from a guard's sight", () => Find("StealthCover", o => Get<bool>(o, "IsPlayerHidden"))),
                        ("Slip past the night guards", () => Find("DoorTeleport", o => Get<bool>(o, "IsTransitioning"))),
                    };
                case "03_MuseumEscape":
                    return new List<(string, Func<bool>)>
                    {
                        ("Find where your katana is kept", () => Find("SwordDisplayCase", o => Get<bool>(o, "hasInspectedOnce"))),
                        ("Raise the jail gate", () => Find("JailGateButton", o => Get<bool>(o, "pressed"))),
                        ("Restore the broken painting", () => Find("PaintingFrameInspect", o => Get<bool>(o, "BothPiecesPlaced"))),
                        ("Take the key from the drawer", () => Find("PuzzleDrawer", o => Get<bool>(o, "KeyCollected"))),
                        ("Reclaim your katana", () => Find("SwordDisplayCase", o => Get<bool>(o, "KatanaRestored"))),
                        ("Break out of the museum", () => Find("BreakableMuseumExit", o => Get<bool>(o, "IsDead"))),
                    };
            }
            return null;
        }

        // true if any object of that script type matches
        static readonly Dictionary<string, MonoBehaviour[]> cache = new Dictionary<string, MonoBehaviour[]>();
        static bool Find(string typeName, Func<MonoBehaviour, bool> test)
        {
            if (!cache.TryGetValue(typeName, out var found) || found == null)
            {
                var list = new List<MonoBehaviour>();
                foreach (var m in FindObjectsOfType<MonoBehaviour>(true))
                    if (m.GetType().Name == typeName) list.Add(m);
                cache[typeName] = found = list.ToArray();
            }
            foreach (var m in found)
                if (m != null && test(m)) return true;
            return false;
        }

        // reads a field or property by name, public or private (the puzzles keep their state private)
        static T Get<T>(object o, string name)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var t = o.GetType();
            var p = t.GetProperty(name, all);
            if (p != null) return (T)p.GetValue(o);
            var f = t.GetField(name, all);
            return f != null ? (T)f.GetValue(o) : default;
        }

        // ---------- UI ----------
        void Start()
        {
            cache.Clear();
            movement = FindObjectOfType<PlayerMovement>();
            var font = Resources.Load<TMP_FontAsset>("Fonts/Lato SDF");

            var canvas = new GameObject("Quest Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            group = canvas.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = group.interactable = false;

            var defs = Quests(SceneManager.GetActiveScene().name);
            var pixel = Resources.Load<TMP_FontAsset>("Fonts/Bitter Medium SDF");   // clean, readable serif
            if (pixel == null) pixel = MenuKit.CombatFont;
            float width = 420f; const float rowH = 46f, top = 62f;
            float height = top + defs.Count * rowH + 14f;
            var probe = Text(canvas.transform, "Probe", "", 21f, Ivory, pixel);
            float longest = 0f;
            foreach (var d in defs) longest = Mathf.Max(longest, probe.GetPreferredValues(d.Item1).x);
            Destroy(probe.gameObject);
            width = Mathf.Max(300f, longest + 62f + 30f);

            // same dark rounded card as the HUD, with a thin gold edge
            var panel = MenuKit.NewImage(canvas.transform, "Objectives", PlayerHUD.Rounded(), new Color32(18, 16, 20, 215));
            panel.type = Image.Type.Sliced;
            var pr = panel.rectTransform;
            pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(1f, 1f);
            pr.anchoredPosition = new Vector2(-22f, -108f);
            pr.sizeDelta = new Vector2(width, height);
            var edge = MenuKit.NewImage(pr, "Edge", PlayerHUD.RoundedOutline(), new Color(Gold.r, Gold.g, Gold.b, 0.55f));
            edge.type = Image.Type.Sliced;
            edge.rectTransform.anchorMin = Vector2.zero; edge.rectTransform.anchorMax = Vector2.one;
            edge.rectTransform.offsetMin = edge.rectTransform.offsetMax = Vector2.zero;
            scroll = pr;
            fullHeight = height;

            var header = Text(pr, "Header", "Objectives", 26f, Gold, pixel);
            header.overflowMode = TextOverflowModes.Overflow;
            Place(header.rectTransform, 24f, -8f, width - 48f, 38f);
            var rule = MenuKit.NewImage(pr, "Rule", null, new Color(Gold.r, Gold.g, Gold.b, 0.35f));
            Place(rule.rectTransform, 24f, -48f, width - 48f, 2f);

            for (int i = 0; i < defs.Count; i++)
            {
                var q = new Quest { text = defs[i].Item1, done = defs[i].Item2 };
                float y = -top - i * rowH;

                // empty box that fills gold when the objective is done
                // small gold diamond: hollow while open, filled once done
                q.bullet = MenuKit.NewImage(pr, "Diamond", null, Muted);
                Place(q.bullet.rectTransform, 32f, y - 17f, 14f, 14f);
                q.bullet.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
                var hole = MenuKit.NewImage(q.bullet.rectTransform, "Hole", null, new Color32(18, 16, 20, 255));
                hole.rectTransform.anchorMin = hole.rectTransform.anchorMax = hole.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                hole.rectTransform.sizeDelta = new Vector2(9f, 9f);
                q.check = MenuKit.NewImage(q.bullet.rectTransform, "Fill", null, Gold);
                var cr = q.check.rectTransform;
                cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(0.5f, 0.5f);
                cr.sizeDelta = new Vector2(14f, 14f);
                cr.localScale = Vector3.zero;

                q.label = Text(pr, "Quest", q.text, 21f, Ivory, pixel);
                Place(q.label.rectTransform, 62f, y, width - 86f, 42f);

                // clean line drawn through the words
                q.slash = MenuKit.NewImage(q.label.rectTransform, "Strike", Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f), Gold);
                q.slash.type = Image.Type.Filled;
                q.slash.fillMethod = Image.FillMethod.Horizontal;
                q.slash.fillAmount = 0f;
                var sr = q.slash.rectTransform;
                sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(0f, 0.5f);
                sr.anchoredPosition = new Vector2(-4f, 0f);
                sr.sizeDelta = new Vector2(Mathf.Min(q.label.preferredWidth, width - 86f) + 8f, 3f);

                if (q.done()) Finish(q, true);   // already done after a checkpoint reload
                quests.Add(q);
            }
        }

        void Update()
        {
            bool show = !GameInput.Blocked && (movement == null || movement.canMove);
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            // the scroll unrolls downward the first time it appears
            if (show && unroll < 1f)
            {
                unroll = Mathf.Min(1f, unroll + Time.unscaledDeltaTime / 0.4f);
                float e = 1f - (1f - unroll) * (1f - unroll);
                scroll.anchoredPosition = new Vector2(Mathf.Lerp(40f, -22f, e), -108f);
            }

            foreach (var q in quests)
            {
                if (q.slashTime < 0f)
                {
                    if (q.done()) Finish(q, false);
                    continue;
                }
                if (q.slashTime >= SlashSeconds) continue;
                q.slashTime += Time.unscaledDeltaTime;
                Draw(q, Mathf.Clamp01(q.slashTime / SlashSeconds));
            }
        }

        void Finish(Quest q, bool instant)
        {
            q.slashTime = instant ? SlashSeconds : 0f;
            if (instant) Draw(q, 1f);
        }

        // p = 0..1 of the slash animation: the cut sweeps across fast, then the words fade
        static void Draw(Quest q, float p)
        {
            float e = 1f - (1f - p) * (1f - p) * (1f - p);
            q.slash.fillAmount = e;
            float pop = p < 0.7f ? Mathf.Lerp(0f, 1.25f, p / 0.7f) : Mathf.Lerp(1.25f, 1f, (p - 0.7f) / 0.3f);
            q.check.rectTransform.localScale = Vector3.one * pop;
            q.bullet.color = Color.Lerp(Muted, Gold, p);
            var c = Ivory; c.a = Mathf.Lerp(1f, 0.45f, p);
            q.label.color = c;
        }

        static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, TMP_FontAsset font)
        {
            var t = MenuKit.NewText(parent, name, text, size, color, TextAlignmentOptions.MidlineLeft);
            if (font != null) t.font = font;
            t.enableAutoSizing = false;
            t.fontSize = size;
            t.margin = Vector4.zero;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
        }
    }
}
