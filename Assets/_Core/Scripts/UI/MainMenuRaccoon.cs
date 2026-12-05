using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    // The raccoon's title-screen routine, separate from its in-game movement: it bounds between spots with a
    // springy hop, does little playful jumps, leaps after falling petals, sits facing Ryu, and dozes off
    // with a few rising "z"s. Positions are normalised over the parent (the artwork).
    [RequireComponent(typeof(Image))]
    public class MainMenuRaccoon : MonoBehaviour
    {
        public Sprite[] idleFrames;
        public Sprite[] runFrames;
        public float minX = 0.36f, maxX = 0.6f;
        public float speed = 0.09f;     // artwork widths per second

        enum Mode { Sit, Bound, Hop, Leap, Nap }

        Image image;
        RectTransform rect;
        Mode mode = Mode.Sit;
        float x, targetX, timer, modeTime, frameTime, baseY;
        int frame, hopsLeft;
        float facing = 1f;
        TextMeshProUGUI[] zs;

        void Start()
        {
            image = GetComponent<Image>();
            rect = (RectTransform)transform;
            x = (minX + maxX) * 0.5f;
            baseY = rect.anchorMin.y;
            timer = 2f;

            zs = new TextMeshProUGUI[3];
            for (int i = 0; i < zs.Length; i++)
            {
                zs[i] = MenuKit.NewText(transform.parent, "Z", "z", 30f, new Color(1f, 1f, 1f, 0f));
                zs[i].raycastTarget = false;
                zs[i].rectTransform.sizeDelta = new Vector2(40f, 40f);
            }
        }

        void Next()
        {
            float r = Random.value;
            modeTime = 0f;
            if (r < 0.4f)
            {
                mode = Mode.Bound;
                do targetX = Random.Range(minX, maxX); while (Mathf.Abs(targetX - x) < 0.06f);
            }
            else if (r < 0.58f) { mode = Mode.Hop; hopsLeft = Random.Range(2, 4); timer = 0.45f; }
            else if (r < 0.72f) { mode = Mode.Leap; timer = 0.8f; }
            else if (r < 0.88f) { mode = Mode.Sit; timer = Random.Range(2f, 4f); facing = 1f; }   // face Ryu
            else { mode = Mode.Nap; timer = Random.Range(5f, 8f); }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            modeTime += dt;
            float lift = 0f, sx = 1f, sy = 1f;
            Sprite[] frames = idleFrames;
            float fps = 8f;

            switch (mode)
            {
                case Mode.Bound:
                    {
                        frames = runFrames;
                        fps = 14f;
                        facing = Mathf.Sign(targetX - x);
                        x = Mathf.MoveTowards(x, targetX, speed * dt);
                        float ph = Mathf.Abs(Mathf.Sin(modeTime * 9f));
                        lift = ph * 14f;
                        sy = 1f + (ph - 0.5f) * 0.08f;
                        sx = 2f - sy;
                        if (Mathf.Approximately(x, targetX)) Next();
                        break;
                    }
                case Mode.Hop:
                    {
                        float t = 1f - timer / 0.45f;
                        lift = Mathf.Sin(t * Mathf.PI) * 34f;
                        float land = t < 0.12f ? 1f - t / 0.12f : 0f;
                        sy = 1f - land * 0.15f + (lift > 0f ? 0.06f : 0f);
                        sx = 2f - sy;
                        timer -= dt;
                        if (timer <= 0f)
                        {
                            if (--hopsLeft > 0) timer = 0.45f;
                            else { mode = Mode.Sit; timer = 1.2f; modeTime = 0f; }
                        }
                        break;
                    }
                case Mode.Leap:
                    {
                        // a big stretched leap up after a petal, with a flip of the tail on the way
                        float t = 1f - timer / 0.8f;
                        lift = Mathf.Sin(t * Mathf.PI) * 90f;
                        sy = 1f + Mathf.Sin(t * Mathf.PI) * 0.12f;
                        sx = 2f - sy;
                        if (t > 0.5f && t < 0.56f) facing = -facing;
                        timer -= dt;
                        if (timer <= 0f) { mode = Mode.Sit; timer = 1.5f; modeTime = 0f; }
                        break;
                    }
                case Mode.Sit:
                    {
                        sy = 1f + Mathf.Sin(modeTime * 2.4f) * 0.02f;
                        timer -= dt;
                        if (timer <= 0f) Next();
                        break;
                    }
                case Mode.Nap:
                    {
                        // curled up: lower and wider, slow breathing
                        fps = 0f;
                        float breath = Mathf.Sin(modeTime * 1.6f);
                        sy = 0.86f + breath * 0.03f;
                        sx = 1.08f - breath * 0.015f;
                        timer -= dt;
                        if (timer <= 0f) { mode = Mode.Hop; hopsLeft = 1; timer = 0.45f; modeTime = 0f; }
                        break;
                    }
            }

            rect.anchorMin = rect.anchorMax = new Vector2(x, baseY);
            rect.anchoredPosition = new Vector2(0f, lift);
            rect.localScale = new Vector3(sx * facing, sy, 1f);
            rect.localRotation = Quaternion.Euler(0f, 0f, mode == Mode.Bound ? Mathf.Sin(modeTime * 9f) * 4f * facing : 0f);

            if (frames == null || frames.Length == 0) frames = idleFrames;
            if (frames != null && frames.Length > 0)
            {
                if (fps > 0f)
                {
                    frameTime += dt;
                    if (frameTime >= 1f / fps) { frameTime = 0f; frame++; }
                }
                else frame = 0;
                image.sprite = frames[frame % frames.Length];
            }

            UpdateZs();
        }

        void UpdateZs()
        {
            for (int i = 0; i < zs.Length; i++)
            {
                var z = zs[i];
                if (mode != Mode.Nap) { z.color = new Color(1f, 1f, 1f, 0f); continue; }
                float t = Mathf.Repeat(modeTime * 0.5f + i / 3f, 1f);
                z.rectTransform.anchorMin = z.rectTransform.anchorMax = rect.anchorMin;
                z.rectTransform.anchoredPosition = new Vector2(40f + t * 30f + Mathf.Sin(t * 6f) * 6f, 110f + t * 70f);
                z.fontSize = 22f + t * 16f;
                z.color = new Color(1f, 1f, 1f, Mathf.Sin(t * Mathf.PI) * 0.9f);
            }
        }
    }
}
