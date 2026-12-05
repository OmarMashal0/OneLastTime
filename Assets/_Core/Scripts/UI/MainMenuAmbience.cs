using UnityEngine;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    // Brings the main menu artwork to life: falling sakura petals with wind gusts,
    // drifting mist over the hills, a flickering lantern and a shine across the title.
    // Positions are normalised (0..1) over the artwork, so new art only needs new numbers.
    public class MainMenuAmbience : MonoBehaviour
    {
        public Vector2 lanternPoint = new Vector2(0.958f, 0.2f);
        public Rect titleArea = new Rect(0.04f, 0.63f, 0.42f, 0.35f);
        public Rect petalSource = new Rect(0.55f, 0.55f, 0.45f, 0.45f);
        public int petalCount = 28;
        public float mistStrength = 1f;

        RectTransform area;
        RectTransform[] petals;
        Vector4[] petalState;   // x speed, y sway phase, z spin, w size
        RectTransform[] mist = new RectTransform[3];
        Image glow;
        RectTransform shine;
        float gust, gustTarget, nextGust = 3f;

        // petals, mist, lantern glow and shine are spawned under this object when the menu starts
        void Start()
        {
            area = (RectTransform)transform;
            var soft = SoftBlob();
            for (int i = 0; i < mist.Length; i++)
            {
                var m = MenuKit.NewImage(area, "Mist " + i, soft, new Color(1f, 1f, 1f, 0.35f));
                m.raycastTarget = false;
                mist[i] = m.rectTransform;
                mist[i].anchorMin = mist[i].anchorMax = new Vector2(0f, 0f);
                mist[i].sizeDelta = new Vector2(900f + i * 260f, 120f + i * 30f);
            }

            glow = MenuKit.NewImage(area, "Lantern Glow", soft, new Color(1f, 0.72f, 0.35f, 0.4f));
            glow.raycastTarget = false;
            glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = lanternPoint;
            glow.rectTransform.sizeDelta = new Vector2(170f, 170f);

            var titleMask = MenuKit.NewRect("Title Shine Mask", area);
            titleMask.anchorMin = titleArea.min;
            titleMask.anchorMax = titleArea.max;
            titleMask.offsetMin = titleMask.offsetMax = Vector2.zero;
            titleMask.gameObject.AddComponent<RectMask2D>();
            var s = MenuKit.NewImage(titleMask, "Shine", soft, new Color(1f, 0.95f, 0.8f, 0.55f));
            s.raycastTarget = false;
            shine = s.rectTransform;
            shine.anchorMin = shine.anchorMax = new Vector2(0f, 0.5f);
            shine.sizeDelta = new Vector2(70f, 900f);
            shine.localRotation = Quaternion.Euler(0f, 0f, -25f);

            var petal = Petal();
            petals = new RectTransform[petalCount];
            petalState = new Vector4[petalCount];
            for (int i = 0; i < petalCount; i++)
            {
                var p = MenuKit.NewImage(area, "Petal", petal, Color.white);
                p.raycastTarget = false;
                petals[i] = p.rectTransform;
                petals[i].anchorMin = petals[i].anchorMax = Vector2.zero;
                Respawn(i, true);
            }
        }

        void Respawn(int i, bool anywhere)
        {
            float size = Random.Range(16f, 26f);
            petalState[i] = new Vector4(Random.Range(0.035f, 0.07f), Random.Range(0f, 6.3f), Random.Range(-160f, 160f), size);
            petals[i].sizeDelta = new Vector2(size, size * 0.75f);
            Vector2 n = anywhere
                ? new Vector2(Random.Range(0.1f, 1f), Random.Range(0f, 1f))
                : new Vector2(Random.Range(petalSource.xMin, petalSource.xMax), Random.Range(petalSource.yMin, petalSource.yMax));
            petals[i].anchoredPosition = Vector2.Scale(n, area.rect.size);
            petals[i].GetComponent<Image>().color = new Color(1f, 1f, 1f, Random.Range(0.7f, 1f));
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            Vector2 size = area.rect.size;

            // wind gusts every few seconds push the petals sideways
            nextGust -= dt;
            if (nextGust <= 0f) { gustTarget = Random.Range(0.6f, 1.4f); nextGust = Random.Range(4f, 8f); }
            gustTarget = Mathf.MoveTowards(gustTarget, 0f, dt * 0.35f);
            gust = Mathf.Lerp(gust, gustTarget, dt * 2f);

            for (int i = 0; i < petals.Length; i++)
            {
                var st = petalState[i];
                var pos = petals[i].anchoredPosition;
                pos.y -= st.x * size.y * dt;
                pos.x += (Mathf.Sin(t * 1.6f + st.y) * 0.012f - 0.018f - gust * 0.06f) * size.x * dt;
                petals[i].anchoredPosition = pos;
                petals[i].localRotation = Quaternion.Euler(0f, 0f, st.z * t);
                petals[i].localScale = new Vector3(Mathf.Abs(Mathf.Sin(t * 2.2f + st.y)) * 0.6f + 0.4f, 1f, 1f);
                if (pos.y < -20f || pos.x < -20f) Respawn(i, false);
            }

            for (int i = 0; i < mist.Length; i++)
            {
                float speed = 0.006f + i * 0.004f;
                float x = Mathf.Repeat(t * speed + i * 0.37f, 1.6f) - 0.3f;
                mist[i].anchoredPosition = new Vector2(x * size.x, size.y * (0.33f - i * 0.1f));
                mist[i].GetComponent<Image>().color = new Color(1f, 1f, 1f, (0.22f + 0.12f * Mathf.Sin(t * 0.4f + i)) * mistStrength);
            }

            float flicker = Mathf.PerlinNoise(t * 3f, 0.3f);
            glow.color = new Color(1f, 0.72f, 0.35f, 0.25f + flicker * 0.3f);
            glow.rectTransform.localScale = Vector3.one * (0.9f + flicker * 0.2f);

            // a glint crosses the title every 5 seconds
            float cycle = Mathf.Repeat(t, 5f) / 1.1f;
            var maskSize = ((RectTransform)shine.parent).rect.size;
            shine.anchoredPosition = new Vector2(Mathf.Lerp(-120f, maskSize.x + 120f, cycle), 0f);
        }

        public static Sprite SoftBlob()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        // a tiny pixel-art sakura petal
        static Sprite Petal()
        {
            string[] rows = { ".11..", "12221", "12221", ".122.", "..1.." };
            var c1 = new Color32(233, 140, 168, 255);
            var c2 = new Color32(252, 205, 218, 255);
            var tex = new Texture2D(5, 5, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < 5; y++)
                for (int x = 0; x < 5; x++)
                {
                    char ch = rows[4 - y][x];
                    tex.SetPixel(x, y, ch == '1' ? (Color)c1 : ch == '2' ? (Color)c2 : Color.clear);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 5, 5), new Vector2(0.5f, 0.5f), 5f);
        }
    }
}
