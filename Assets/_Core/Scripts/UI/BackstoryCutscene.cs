using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    // The prologue that plays after "New Journey": painted backdrops with slow camera moves, animated sprites
    // and weather on top, narrated voice-over with subtitles, a score and a closing title, then the first level.
    public class BackstoryCutscene : MonoBehaviour
    {
        public enum Weather { None, Rain, Gas, Embers, Petals, Dust }

        [System.Serializable]
        public class Actor
        {
            public Sprite[] frames;
            public float fps = 10f;
            public Vector2 from, to;                 // feet position, 0..1 of the frame (x from left, y from bottom)
            public float start, moveTime = 1f;       // seconds after the shot begins
            public Sprite[] arriveFrames;            // optional pose once it has arrived (e.g. idle)
            public float scale = 1f;
            public Color tint = Color.white;
            public bool faceLeft;
        }

        [System.Serializable]
        public class Cue
        {
            public AudioClip clip;
            public float delay;
            [Range(0f, 1f)] public float volume = 0.6f;
        }

        [System.Serializable]
        public class Shot
        {
            public Sprite image;
            public AudioClip voice;
            [TextArea] public string subtitle;
            public AudioClip voice2;                 // optional second line (Ryu himself)
            [TextArea] public string subtitle2;
            public string titleCard;                 // optional card shown over black before the panel
            public float voiceDelay = 0.5f;
            public Vector2 panFrom = new Vector2(-0.03f, 0f);
            public Vector2 panTo = new Vector2(0.03f, 0f);
            public float zoomFrom = 1.08f;
            public float zoomTo = 1.16f;
            public float hold = 0.8f;
            public Weather weather;
            public Actor[] actors;
            public Cue[] cues;
            public Sprite prop;                      // optional object drawn on the panel (the note)
            public Vector2 propAt;
        }

        public Shot[] shots;
        public AudioClip music;
        [Range(0f, 1f)] public float musicVolume = 0.22f;
        [Range(0.8f, 1.1f)] public float musicPitch = 1f;   // lets the score's sections line up with the shots
        public AudioClip rainLoop;
        public string nextScene = "01_MuseumApproach";
        public string closingTitle = "ONE LAST TIME";

        static readonly Color Gold = new Color(0.95f, 0.78f, 0.42f);
        const float Fade = 1.0f, PixelScale = 4f;   // panels are 480x270 art drawn at 4x

        RectTransform frame, fxLayer;
        Image[] layers = new Image[2];
        int front;
        TextMeshProUGUI subtitle, card, skipHint;
        Image black, skipFill;
        AudioSource voiceSource, musicSource, rainSource, sfxSource;
        TMP_FontAsset bodyFont, titleFont;
        bool leaving;
        float skipHeld;
        bool wasHolding, nextShot;
        Weather weather;
        Sprite dot, softDot, streak;
        readonly List<Particle> particles = new List<Particle>();

        class Particle { public RectTransform rt; public Image img; public Vector2 vel; public float life, age, sway, phase, alpha; }

        void Start()
        {
            bodyFont = Resources.Load<TMP_FontAsset>("Fonts/Bitter Medium SDF");
            titleFont = Resources.Load<TMP_FontAsset>("Fonts/Cinzel-Bold SDF");
            dot = MakeSquare(); softDot = MakeSoft(); streak = MakeStreak();
            BuildUI();
            voiceSource = NewSource("Voice", GameMenu.VoiceVolume, false);
            sfxSource = NewSource("Sfx", GameMenu.SfxVolume, false);
            rainSource = NewSource("Rain", 0f, true);
            rainSource.clip = rainLoop;
            // Named "music" so the pause menu's music button applies to it.
            musicSource = NewSource("Backstory Music", 0f, false);
            musicSource.mute = !GameMenu.MusicOn;
            musicSource.clip = music;
            musicSource.pitch = musicPitch;
            if (music != null) musicSource.Play();
            StartCoroutine(Run());
        }

        AudioSource NewSource(string name, float volume, bool loop)
        {
            var s = new GameObject(name).AddComponent<AudioSource>();
            s.transform.SetParent(transform, false);
            s.playOnAwake = false;
            s.loop = loop;
            s.volume = volume;
            return s;
        }

        float MusicLevel => musicVolume * GameMenu.MusicVolume / 0.8f;

        void Update()
        {
            bool paused = Time.timeScale <= 0f;
            foreach (var s in new[] { voiceSource, musicSource, rainSource, sfxSource })
                if (paused) s.Pause(); else s.UnPause();
            if (paused) return;
            UpdateWeather(Time.deltaTime);
            float rainTarget = weather == Weather.Rain && !leaving ? 0.05f * GameMenu.SfxVolume : 0f;
            rainSource.volume = Mathf.MoveTowards(rainSource.volume, rainTarget, Time.deltaTime * 0.4f);
            if (rainSource.volume > 0f && !rainSource.isPlaying && rainLoop != null) rainSource.Play();
            if (leaving) return;
            bool holding = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Return) || Input.GetMouseButton(0);
            if (holding) skipHeld += Time.unscaledDeltaTime;
            else
            {
                if (wasHolding && skipHeld < 0.3f) nextShot = true;   // a quick tap skips just this photo
                skipHeld = Mathf.Max(0f, skipHeld - Time.unscaledDeltaTime * 2f);
            }
            wasHolding = holding;
            skipFill.fillAmount = skipHeld;
            skipHint.alpha = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(skipHeld * 4f));
            if (skipHeld >= 1f) { StopAllCoroutines(); StartCoroutine(Leave(0.8f)); }
        }

        IEnumerator Run()
        {
            black.color = Color.black;
            StartCoroutine(FadeVolume(musicSource, MusicLevel, 2.5f));
            for (int i = 0; i < shots.Length; i++)
            {
                var shot = shots[i];
                if (!string.IsNullOrEmpty(shot.titleCard))
                {
                    weather = Weather.None;
                    yield return FadeBlack(1f, Fade);
                    yield return ShowCard(shot.titleCard, 1.2f);
                }
                float voiceLen = shot.voice != null ? shot.voice.length : 3f;
                float voice2Len = shot.voice2 != null ? shot.voice2.length + 1.6f : 0f;
                float duration = shot.voiceDelay + voiceLen + voice2Len + shot.hold;
                weather = shot.weather;
                nextShot = false;
                StartCoroutine(Present(shot, duration + Fade * 2f));
                var cues = new System.Collections.Generic.List<Coroutine>();
                if (shot.cues != null) foreach (var c in shot.cues) cues.Add(StartCoroutine(PlayCue(c)));
                if (black.color.a > 0f) StartCoroutine(FadeBlack(0f, Fade));
                var body = StartCoroutine(ShotBody(shot));
                bodyDone = false;
                while (!bodyDone && !nextShot) yield return null;
                if (!bodyDone)
                {
                    StopCoroutine(body);
                    foreach (var c in cues) StopCoroutine(c);
                    voiceSource.Stop();
                    sfxSource.Stop();
                    subtitle.text = "";
                    black.color = Color.clear;
                }
            }
            yield return Leave(1.6f);
        }

        bool bodyDone;

        IEnumerator ShotBody(Shot shot)
        {
            {
                yield return Wait(shot.voiceDelay);
                yield return Speak(shot.voice, shot.subtitle, Color.white, false);
                if (shot.voice2 != null)
                {
                    yield return Wait(1.1f);
                    yield return Speak(shot.voice2, shot.subtitle2, Gold, true);
                    yield return Wait(0.3f);
                }
                yield return Wait(shot.hold);
            }
            bodyDone = true;
        }

        IEnumerator PlayCue(Cue cue)
        {
            yield return Wait(cue.delay);
            if (cue.clip != null && !leaving) sfxSource.PlayOneShot(cue.clip, cue.volume);
        }

        IEnumerator Leave(float fade)
        {
            leaving = true;
            weather = Weather.None;
            skipHint.transform.parent.gameObject.SetActive(false);
            voiceSource.Stop();
            subtitle.text = "";
            yield return FadeBlack(1f, fade);
            card.font = titleFont;
            card.fontStyle = FontStyles.Normal;
            card.fontSize = 92;
            card.characterSpacing = 18;
            card.color = Gold;
            yield return ShowCard(closingTitle, 2.6f);
            yield return FadeVolume(musicSource, 0f, 1.2f);
            SceneFader.Ensure().FadeToScene(nextScene);
        }

        // One panel: crossfade it in over the other layer, drift the camera and play its actors.
        IEnumerator Present(Shot shot, float life)
        {
            front = 1 - front;
            var img = layers[front];
            var back = layers[1 - front];
            for (int c = img.transform.childCount - 1; c >= 0; c--) Destroy(img.transform.GetChild(c).gameObject);
            img.sprite = shot.image;
            img.transform.SetAsLastSibling();
            var rt = img.rectTransform;
            if (shot.prop != null) AddProp(img, shot);
            if (shot.actors != null) foreach (var a in shot.actors) StartCoroutine(Animate(img, a));
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                if (layers[front] != img) yield break;   // a newer panel took over
                float k = Mathf.SmoothStep(0f, 1f, t / life);
                float s = Mathf.Lerp(shot.zoomFrom, shot.zoomTo, k);
                rt.localScale = new Vector3(s, s, 1f);
                Vector2 p = Vector2.Lerp(shot.panFrom, shot.panTo, k);
                rt.anchoredPosition = new Vector2(p.x * frame.rect.width, p.y * frame.rect.height);
                float alpha = Mathf.Clamp01(t / Fade);
                img.color = new Color(1, 1, 1, alpha);
                if (alpha >= 1f) back.color = new Color(1, 1, 1, 0);
                yield return null;
            }
        }

        IEnumerator Animate(Image panel, Actor a)
        {
            if (a.frames == null || a.frames.Length == 0) yield break;
            var img = NewImage("Actor", panel.transform, new Color(a.tint.r, a.tint.g, a.tint.b, 0f));
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = a.frames[0].rect.size * PixelScale * a.scale;
            rt.localScale = new Vector3(a.faceLeft ? -1f : 1f, 1f, 1f);
            float clock = 0f;
            for (float t = -a.start; panel != null && img != null; t += Time.deltaTime)
            {
                if (t >= 0f)
                {
                    bool arrived = t >= a.moveTime;
                    var set = arrived && a.arriveFrames != null && a.arriveFrames.Length > 0 ? a.arriveFrames : a.frames;
                    clock += Time.deltaTime;
                    img.sprite = set[(int)(clock * a.fps) % set.Length];
                    Vector2 p = Vector2.Lerp(a.from, a.to, Mathf.Clamp01(t / Mathf.Max(0.01f, a.moveTime)));
                    var size = ((RectTransform)panel.transform).rect.size;
                    rt.anchoredPosition = new Vector2(p.x * size.x, p.y * size.y);
                    float fadeIn = Mathf.Clamp01(t / 0.3f);
                    img.color = new Color(a.tint.r, a.tint.g, a.tint.b, a.tint.a * fadeIn * panel.color.a);
                }
                yield return null;
            }
        }

        void AddProp(Image panel, Shot shot)
        {
            var img = NewImage("Prop", panel.transform, Color.white);
            img.sprite = shot.prop;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = shot.propAt;
            rt.sizeDelta = shot.prop.rect.size * PixelScale;
            StartCoroutine(Flutter(rt, panel));
        }

        IEnumerator Flutter(RectTransform rt, Image panel)
        {
            var img = rt.GetComponent<Image>();
            for (float t = 0; rt != null; t += Time.deltaTime)
            {
                rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 2.3f) * 4f);
                float glow = 0.85f + 0.15f * Mathf.Sin(t * 3f);
                img.color = new Color(glow, glow, glow * 0.92f, panel.color.a);
                yield return null;
            }
        }

        // ---------------- weather ----------------

        void UpdateWeather(float dt)
        {
            var size = fxLayer.rect.size;
            float rate = weather == Weather.Rain ? 90f : weather == Weather.Gas ? 2.2f : weather == Weather.Embers ? 9f :
                         weather == Weather.Petals ? 5f : weather == Weather.Dust ? 4f : 0f;
            int spawn = rate > 0f ? Mathf.FloorToInt(rate * dt + Random.value) : 0;
            for (int i = 0; i < spawn && particles.Count < 260; i++) Spawn(size);
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                p.age += dt;
                if (p.age >= p.life) { Destroy(p.rt.gameObject); particles.RemoveAt(i); continue; }
                float k = p.age / p.life;
                p.rt.anchoredPosition += (p.vel + new Vector2(Mathf.Sin(p.age * 2f + p.phase) * p.sway, 0f)) * dt;
                var c = p.img.color; c.a = p.alpha * Mathf.Clamp01(k * 5f) * Mathf.Clamp01((1f - k) * 3f); p.img.color = c;
            }
        }

        void Spawn(Vector2 size)
        {
            var p = new Particle();
            p.img = NewImage("fx", fxLayer, Color.white);
            p.rt = p.img.rectTransform;
            p.rt.anchorMin = p.rt.anchorMax = Vector2.zero;
            p.phase = Random.value * 6f;
            switch (weather)
            {
                case Weather.Rain:
                    p.img.sprite = streak; p.img.color = new Color(0.75f, 0.82f, 0.95f, 0f); p.alpha = Random.Range(0.25f, 0.5f);
                    p.rt.sizeDelta = new Vector2(4, Random.Range(36, 60));
                    p.rt.localRotation = Quaternion.Euler(0, 0, 10f);
                    p.rt.anchoredPosition = new Vector2(Random.Range(0f, size.x * 1.2f), size.y + 40);
                    p.vel = new Vector2(-260f, -1500f) * Random.Range(0.85f, 1.15f); p.life = 1f;
                    break;
                case Weather.Gas:
                    p.img.sprite = softDot; p.img.color = new Color(0.45f, 0.95f, 0.3f, 0f); p.alpha = Random.Range(0.12f, 0.22f);
                    float g = Random.Range(260f, 520f); p.rt.sizeDelta = new Vector2(g, g * 0.7f);
                    p.rt.anchoredPosition = new Vector2(Random.Range(-100f, size.x), Random.Range(0f, size.y * 0.5f));
                    p.vel = new Vector2(Random.Range(30f, 70f), Random.Range(5f, 25f)); p.life = Random.Range(6f, 9f); p.sway = 10f;
                    break;
                case Weather.Embers:
                    p.img.sprite = dot; p.img.color = new Color(1f, Random.Range(0.45f, 0.75f), 0.2f, 0f); p.alpha = Random.Range(0.6f, 1f);
                    p.rt.sizeDelta = Vector2.one * (Random.value < 0.3f ? 8 : 4);
                    p.rt.anchoredPosition = new Vector2(Random.Range(0f, size.x), -10f);
                    p.vel = new Vector2(Random.Range(-20f, 40f), Random.Range(60f, 140f)); p.life = Random.Range(4f, 7f); p.sway = 30f;
                    break;
                case Weather.Petals:
                    p.img.sprite = dot; p.img.color = new Color(1f, Random.Range(0.72f, 0.85f), Random.Range(0.82f, 0.9f), 0f); p.alpha = 0.95f;
                    p.rt.sizeDelta = new Vector2(8, 4) * (Random.value < 0.4f ? 2f : 1f);
                    p.rt.anchoredPosition = new Vector2(Random.Range(size.x * 0.2f, size.x * 1.2f), size.y + 20f);
                    p.vel = new Vector2(Random.Range(-140f, -60f), Random.Range(-110f, -60f)); p.life = Random.Range(7f, 10f); p.sway = 50f;
                    break;
                case Weather.Dust:
                    p.img.sprite = dot; p.img.color = new Color(1f, 0.9f, 0.7f, 0f); p.alpha = Random.Range(0.25f, 0.55f);
                    p.rt.sizeDelta = Vector2.one * 4;
                    p.rt.anchoredPosition = new Vector2(Random.Range(0f, size.x), Random.Range(0f, size.y));
                    p.vel = new Vector2(Random.Range(-8f, 12f), Random.Range(-6f, 10f)); p.life = Random.Range(5f, 8f); p.sway = 8f;
                    break;
            }
            particles.Add(p);
        }

        // ---------------- text and fades ----------------

        IEnumerator Speak(AudioClip clip, string line, Color color, bool italic)
        {
            subtitle.color = color;
            subtitle.fontStyle = italic ? FontStyles.Italic : FontStyles.Normal;
            subtitle.text = line;
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { subtitle.alpha = t / 0.3f; yield return null; }
            subtitle.alpha = 1f;
            float len = 2.5f;
            if (clip != null) { voiceSource.clip = clip; voiceSource.Play(); len = clip.length; }
            yield return Wait(len + 0.15f);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { subtitle.alpha = 1f - t / 0.3f; yield return null; }
            subtitle.text = "";
        }

        IEnumerator ShowCard(string text, float hold)
        {
            card.text = text;
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { card.alpha = t / 0.8f; yield return null; }
            card.alpha = 1f;
            yield return Wait(hold);
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { card.alpha = 1f - t / 0.8f; yield return null; }
            card.alpha = 0f;
        }

        IEnumerator FadeBlack(float target, float time)
        {
            float start = black.color.a;
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                black.color = new Color(0, 0, 0, Mathf.Lerp(start, target, t / time));
                yield return null;
            }
            black.color = new Color(0, 0, 0, target);
        }

        static IEnumerator FadeVolume(AudioSource source, float target, float time)
        {
            float start = source.volume;
            for (float t = 0; t < time; t += Time.deltaTime) { source.volume = Mathf.Lerp(start, target, t / time); yield return null; }
            source.volume = target;
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime) yield return null;
        }

        // ---------------- layout ----------------

        void BuildUI()
        {
            var canvasGo = new GameObject("Backstory Canvas", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvasGo.transform;

            Stretch(NewImage("Backdrop", root, Color.black).rectTransform);

            // The panel area, masked so the slow zoom never spills past the frame.
            frame = Stretch(new GameObject("Frame", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>(), root);
            for (int i = 0; i < 2; i++)
            {
                layers[i] = NewImage("Panel " + i, frame, new Color(1, 1, 1, 0));
                Stretch(layers[i].rectTransform);
            }
            fxLayer = Stretch(new GameObject("Weather", typeof(RectTransform)).GetComponent<RectTransform>(), root);

            var vignette = NewImage("Vignette", root, Color.white);
            vignette.sprite = MakeVignette();
            Stretch(vignette.rectTransform);

            for (int i = 0; i < 2; i++)
            {
                var bar = NewImage(i == 0 ? "Bar Top" : "Bar Bottom", root, Color.black).rectTransform;
                bar.anchorMin = new Vector2(0, i == 0 ? 1 : 0);
                bar.anchorMax = new Vector2(1, i == 0 ? 1 : 0);
                bar.pivot = new Vector2(0.5f, i == 0 ? 1 : 0);
                bar.sizeDelta = new Vector2(0, i == 0 ? 120 : 165);
                bar.anchoredPosition = Vector2.zero;
            }

            subtitle = NewText("Subtitle", root, 36, TextAlignmentOptions.Center, bodyFont);
            subtitle.enableAutoSizing = true;
            subtitle.fontSizeMin = 26;
            subtitle.fontSizeMax = 36;
            var srt = subtitle.rectTransform;
            srt.anchorMin = new Vector2(0.1f, 0);
            srt.anchorMax = new Vector2(0.9f, 0);
            srt.pivot = new Vector2(0.5f, 0);
            srt.sizeDelta = new Vector2(0, 135);
            srt.anchoredPosition = new Vector2(0, 15);
            subtitle.outlineWidth = 0.22f;
            subtitle.outlineColor = new Color32(0, 0, 0, 230);
            subtitle.text = "";

            black = NewImage("Fade", root, Color.black);
            Stretch(black.rectTransform);

            card = NewText("Card", root, 58, TextAlignmentOptions.Center, bodyFont);
            Stretch(card.rectTransform);
            card.color = new Color(0.92f, 0.88f, 0.8f);
            card.fontStyle = FontStyles.Italic;
            card.alpha = 0f;

            var hint = new GameObject("Skip", typeof(RectTransform)).GetComponent<RectTransform>();
            hint.SetParent(root, false);
            hint.anchorMin = hint.anchorMax = hint.pivot = new Vector2(0, 1);
            hint.anchoredPosition = new Vector2(36, -40);
            hint.sizeDelta = new Vector2(480, 44);
            var ring = NewImage("Ring", hint, new Color(1, 1, 1, 0.18f));
            ring.sprite = MakeCircle();
            ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = new Vector2(0, 0.5f);
            ring.rectTransform.sizeDelta = new Vector2(34, 34);
            ring.rectTransform.anchoredPosition = new Vector2(17, 0);
            skipFill = NewImage("Fill", ring.rectTransform, Gold);
            skipFill.sprite = ring.sprite;
            skipFill.type = Image.Type.Filled;
            skipFill.fillMethod = Image.FillMethod.Radial360;
            skipFill.fillOrigin = 2;
            skipFill.fillAmount = 0f;
            Stretch(skipFill.rectTransform);
            skipHint = NewText("Label", hint, 22, TextAlignmentOptions.Left, bodyFont);
            skipHint.rectTransform.anchorMin = Vector2.zero;
            skipHint.rectTransform.anchorMax = Vector2.one;
            skipHint.rectTransform.offsetMin = new Vector2(48, 0);
            skipHint.rectTransform.offsetMax = Vector2.zero;
            skipHint.text = "Tap SPACE: next  ·  Hold: skip all";
            skipHint.alpha = 0.35f;
        }

        static Image NewImage(string name, Transform parent, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static TextMeshProUGUI NewText(string name, Transform parent, float size, TextAlignmentOptions align, TMP_FontAsset font)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            t.transform.SetParent(parent, false);
            if (font != null) t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.enableWordWrapping = true;
            t.raycastTarget = false;
            return t;
        }

        static RectTransform Stretch(RectTransform rt, Transform parent = null)
        {
            if (parent != null) rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static Sprite MakeSquare()
        {
            var tex = new Texture2D(2, 2) { filterMode = FilterMode.Point };
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeStreak()
        {
            var tex = new Texture2D(1, 8) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 8; y++) tex.SetPixel(0, y, new Color(1, 1, 1, y / 7f));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 1, 8), new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeSoft()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeVignette()
        {
            const int w = 256, h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                    tex.SetPixel(x, y, new Color(0, 0, 0, Mathf.SmoothStep(0f, 0.75f, (d - 0.55f) / 0.7f)));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeCircle()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f));
                    float a = Mathf.Clamp01(s / 2f - d) * Mathf.Clamp01(d - (s / 2f - 7f));
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        }
    }
}
