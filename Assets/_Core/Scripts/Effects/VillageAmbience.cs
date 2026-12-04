using System.Collections.Generic;
using UnityEngine;

namespace OneLastTime.Effects
{
    // Brings the village to life at runtime: drifting petals, fireflies near the ground,
    // birds crossing the sky, low drifting mist and gently swaying props.
    public class VillageAmbience : MonoBehaviour
    {
        [Header("Petals")]
        [SerializeField] private Color petalColor = new Color(1f, 0.72f, 0.78f, 0.9f);
        [SerializeField] private float petalRate = 3f;

        [Header("Fireflies")]
        [SerializeField] private Color fireflyColor = new Color(1f, 0.85f, 0.45f, 1f);
        [SerializeField] private float fireflyRate = 2.5f;
        [SerializeField] private float groundY = -2.3f;

        [Header("Birds")]
        [SerializeField] private float birdInterval = 7f;
        [SerializeField] private Color birdColor = new Color(0.16f, 0.13f, 0.2f, 0.85f);

        [Header("Mist")]
        [SerializeField] private Color mistColor = new Color(0.85f, 0.88f, 0.95f, 0.16f);

        [Header("Sway")]
        [Tooltip("Objects whose name contains one of these words get a gentle sway.")]
        [SerializeField] private string[] swayNameHints = { "Banner", "Tree", "Pine", "Flag", "Bush", "Grass", "Lantern" };

        private Camera cam;
        private readonly List<Object> created = new List<Object>();
        private readonly List<Bird> birds = new List<Bird>();
        private Sprite birdUp, birdDown;
        private float birdTimer;
        private Transform mistA, mistB;

        private class Bird { public SpriteRenderer sr; public float speed, phase, baseY; }
        private class Follower { public Transform t; public float y; public bool fixedY; }
        private readonly List<Follower> followers = new List<Follower>();

        // emitters stay centred on the camera horizontally
        void LateUpdate()
        {
            if (cam == null) return;
            foreach (var f in followers)
            {
                float py = f.fixedY ? f.y : cam.transform.position.y + f.y;
                f.t.position = new Vector3(cam.transform.position.x, py, 0f);
            }
        }

        void Start()
        {
            cam = Camera.main;
            if (cam == null) return;

            var dot = MakeDotSprite(8, true);
            var petal = MakePetalSprite();
            CreateParticles("Petals", petal, petalColor, petalRate, 0.18f, 0.28f, 9f,
                new Vector2(-1.1f, -0.9f), new Vector2(-0.4f, -0.4f), true, 6, top: true);
            CreateParticles("Fireflies", dot, fireflyColor, fireflyRate, 0.08f, 0.14f, 5f,
                new Vector2(-0.25f, -0.15f), new Vector2(0.25f, 0.3f), false, 7, top: false);

            birdUp = MakeBirdSprite(true);
            birdDown = MakeBirdSprite(false);
            birdTimer = 2f;

            var mist = MakeMistSprite();
            mistA = CreateMist("Mist A", mist, 0f);
            mistB = CreateMist("Mist B", mist, 0.6f);

            AddSway();
        }

        void Update()
        {
            if (cam == null) return;
            float halfW = cam.orthographicSize * cam.aspect;
            Vector3 c = cam.transform.position;

            birdTimer -= Time.deltaTime;
            if (birdTimer <= 0f)
            {
                birdTimer = birdInterval * Random.Range(0.7f, 1.4f);
                SpawnFlock(c, halfW);
            }

            for (int i = birds.Count - 1; i >= 0; i--)
            {
                var b = birds[i];
                b.phase += Time.deltaTime;
                var t = b.sr.transform;
                t.position += Vector3.right * b.speed * Time.deltaTime;
                t.position = new Vector3(t.position.x, b.baseY + Mathf.Sin(b.phase * 1.3f) * 0.25f, 0f);
                b.sr.sprite = Mathf.Repeat(b.phase * 4f, 1f) < 0.5f ? birdUp : birdDown;
                if (Mathf.Abs(t.position.x - c.x) > halfW + 4f && b.phase > 1f)
                {
                    Destroy(t.gameObject);
                    birds.RemoveAt(i);
                }
            }

            // mist bands slide slowly and wrap around the camera
            float drift = Time.time * 0.35f;
            float span = halfW * 2.4f;
            if (mistA != null) mistA.position = new Vector3(c.x - halfW + Mathf.Repeat(drift, span) - span * 0.25f, groundY + 0.6f, 0f);
            if (mistB != null) mistB.position = new Vector3(c.x - halfW + Mathf.Repeat(drift * 0.7f + span * 0.5f, span) - span * 0.25f, groundY + 1.2f, 0f);
        }

        void SpawnFlock(Vector3 camPos, float halfW)
        {
            int count = Random.Range(2, 5);
            bool leftToRight = Random.value > 0.5f;
            float startX = camPos.x + (leftToRight ? -halfW - 1.5f : halfW + 1.5f);
            float y = camPos.y + cam.orthographicSize * Random.Range(0.35f, 0.75f);
            float speed = Random.Range(1.6f, 2.6f) * (leftToRight ? 1f : -1f);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Bird");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(startX - Mathf.Sign(speed) * i * 0.7f, y - i * 0.25f, 0f);
                go.transform.localScale = Vector3.one * Random.Range(0.8f, 1.1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = birdUp;
                sr.color = birdColor;
                sr.sortingOrder = -6;
                birds.Add(new Bird { sr = sr, speed = speed, phase = Random.value, baseY = go.transform.position.y });
            }
        }

        void CreateParticles(string name, Sprite sprite, Color color, float rate, float minSize, float maxSize,
            float lifetime, Vector2 minVel, Vector2 maxVel, bool spin, int sortingOrder, bool top)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = color;
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            if (spin) main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            var emission = ps.emission;
            emission.rateOverTime = rate;

            float halfW = cam.orthographicSize * cam.aspect;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = top ? new Vector3(halfW * 3f, 0.5f, 0.1f) : new Vector3(halfW * 2.4f, 2.2f, 0.1f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(minVel.x, maxVel.x);
            vel.y = new ParticleSystem.MinMaxCurve(minVel.y, maxVel.y);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = top ? 0.4f : 0.6f;
            noise.frequency = 0.4f;

            if (spin)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            if (top)
            {
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
            }
            else
            {
                // fireflies pulse on and off
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.2f, 0.4f),
                        new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0.3f, 0.8f), new GradientAlphaKey(0f, 1f) });
            }
            col.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find(top ? "Sprites/Default" : "Legacy Shaders/Particles/Additive"));
            if (mat.shader == null || !mat.shader.isSupported) mat = new Material(Shader.Find("Sprites/Default"));
            mat.mainTexture = sprite.texture;
            created.Add(mat);
            renderer.sharedMaterial = mat;
            renderer.sortingOrder = sortingOrder;

            followers.Add(new Follower { t = go.transform, y = top ? cam.orthographicSize + 0.3f : groundY + 1.1f, fixedY = !top });
            LateUpdate();
            ps.Play();
        }

        Transform CreateMist(string name, Sprite sprite, float offset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = mistColor;
            sr.sortingOrder = 3;
            float halfW = cam.orthographicSize * cam.aspect;
            go.transform.localScale = new Vector3(halfW * 1.6f / (sprite.rect.width / sprite.pixelsPerUnit), 1.4f, 1f);
            return go.transform;
        }

        void AddSway()
        {
            var world = GameObject.Find("World");
            if (world == null) return;
            foreach (var sr in world.GetComponentsInChildren<SpriteRenderer>())
            {
                if (sr.GetComponent<AmbientSway>() != null || sr.GetComponent<Collider2D>() != null) continue;
                foreach (var hint in swayNameHints)
                {
                    if (sr.name.IndexOf(hint, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    sr.gameObject.AddComponent<AmbientSway>();
                    break;
                }
            }
        }

        // ---- tiny generated pixel sprites ----

        Sprite Register(Texture2D tex, float ppu)
        {
            tex.filterMode = FilterMode.Point;
            tex.Apply();
            created.Add(tex);
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu);
            created.Add(s);
            return s;
        }

        Sprite MakeDotSprite(int size, bool soft)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) / r;
                    float a = soft ? Mathf.Clamp01(1f - d) : (d < 1f ? 1f : 0f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            return Register(tex, size);
        }

        Sprite MakePetalSprite()
        {
            string[] rows = { "..##..", ".####.", "######", ".####.", "..##.." };
            var tex = new Texture2D(6, 5, TextureFormat.RGBA32, false);
            for (int y = 0; y < 5; y++)
                for (int x = 0; x < 6; x++)
                    tex.SetPixel(x, y, rows[y][x] == '#' ? Color.white : Color.clear);
            return Register(tex, 6);
        }

        Sprite MakeBirdSprite(bool wingsUp)
        {
            string[] up = { "#.......#", ".#.....#.", "..#...#..", "...#.#...", "....#....", "........." };
            string[] down = { ".........", ".........", "....#....", "...#.#...", "..#...#..", ".#.....#." };
            var rows = wingsUp ? up : down;
            var tex = new Texture2D(9, 6, TextureFormat.RGBA32, false);
            for (int y = 0; y < 6; y++)
                for (int x = 0; x < 9; x++)
                    tex.SetPixel(x, 5 - y, rows[y][x] == '#' ? Color.white : Color.clear);
            return Register(tex, 22);
        }

        Sprite MakeMistSprite()
        {
            const int w = 128, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (w - 1f), v = y / (h - 1f);
                    float edge = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI);
                    float n = Mathf.PerlinNoise(x * 0.06f, y * 0.25f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(edge * (0.5f + n))));
                }
            var s = Register(tex, 16);
            tex.filterMode = FilterMode.Bilinear;
            return s;
        }

        void OnDestroy()
        {
            foreach (var o in created) if (o != null) Destroy(o);
        }
    }
}
