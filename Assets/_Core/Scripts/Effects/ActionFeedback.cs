using UnityEngine;
using System.Collections;
using TMPro;
using OneLastTime.UI;

namespace OneLastTime.Effects
{
    // Small game-feel effects: sparks, slash crescents, rings, hit flashes, popups, dash echoes and short hit-stops.
    public sealed class ActionFeedback : MonoBehaviour
    {
        private static Sprite pixel;
        private static ActionFeedback notice;
        private bool readableNotice;
        private bool damageNumber;
        private float numberScale, numberLane, numberWorldScale;
        private static int numberSequence;
        private SpriteRenderer noticeBack;
        private static ActionFeedback hitStopOwner;
        private static float lastSwordHit = -1f;
        private float savedScale, savedFixed;
        private float appliedScale = 0.08f;
        public static float UnpausedTimeScale => hitStopOwner != null ? hitStopOwner.savedScale : Time.timeScale;
        public static float ResumeTimeScale(float normalScale) => hitStopOwner != null ? hitStopOwner.appliedScale : normalScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHitState() { hitStopOwner = null; lastSwordHit = -1f; numberSequence = 0; }

        public static void SwordHit(Vector3 point, bool heavy)
        {
            // A swing hitting several colliders gets one impact beat, not stacked pauses.
            if (OneLastTime.GameInput.Blocked || Time.timeScale <= 0f ||
                Time.realtimeSinceStartup - lastSwordHit < 0.07f) return;
            lastSwordHit = Time.realtimeSinceStartup;
            Burst(point, new Color(1f, 0.85f, 0.55f), heavy ? 14 : 8, 1.5f);
            var fx = new GameObject("SwordImpact").AddComponent<ActionFeedback>();
            fx.duration = heavy ? 0.2f : 0.15f;
            fx.tint = new Color(1f, 0.97f, 0.86f, 1f);
            fx.transform.position = point;
            fx.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-25f, 25f));
            fx.grow = new Vector3(heavy ? 1.7f : 1.3f, heavy ? 1.2f : 0.95f, 1f);
            fx.transform.localScale = fx.grow * 0.6f;
            fx.ghost = fx.gameObject.AddComponent<SpriteRenderer>();
            fx.ghost.sprite = Crescent();
            fx.ghost.color = fx.tint;
            fx.ghost.sortingLayerName = SortingLayer.layers[SortingLayer.layers.Length - 1].name;
            fx.ghost.sortingOrder = 42;
            Ring(point, new Color(1f, 0.9f, 0.7f, 0.8f), heavy ? 1f : 0.7f);
            var camera = Camera.main;
            var museum = camera != null ? camera.GetComponent<OneLastTime.Systems.CameraFollow>() : null;
            var forest = camera != null ? camera.GetComponent<Level3Bamboo.CameraFollow2D>() : null;
            if (museum != null) museum.StartCoroutine(museum.Shake(heavy ? 0.2f : 0.12f, heavy ? 0.16f : 0.08f));
            else if (forest != null) forest.Shake(heavy ? 0.2f : 0.12f, heavy ? 0.16f : 0.08f);
            // Cinematic slow-motion owns its own clock; don't interrupt it.
            HitStop(heavy ? 0.09f : 0.05f);
        }

        // freeze the world for a beat (skipped during cinematic slow motion, which owns the clock)
        public static void HitStop(float seconds)
        {
            if (hitStopOwner != null || !Mathf.Approximately(Time.timeScale, 1f)) return;
            var fx = new GameObject("HitStop").AddComponent<ActionFeedback>();
            fx.duration = 10f;
            fx.StartCoroutine(fx.HitStopRoutine(seconds));
        }

        // Perfect parries take priority over an ordinary impact beat, but never a cutscene or pause.
        public static void SlowMotion(float seconds, float scale)
        {
            if (OneLastTime.GameInput.Blocked || Time.timeScale <= 0f) return;
            if (hitStopOwner != null)
            {
                var previous = hitStopOwner;
                previous.StopAllCoroutines();
                previous.RestoreClock();
                Destroy(previous.gameObject);
            }
            if (!Mathf.Approximately(Time.timeScale, 1f)) return;
            var fx = new GameObject("PerfectParryBeat").AddComponent<ActionFeedback>();
            fx.duration = 10f;
            fx.appliedScale = Mathf.Clamp(scale, 0.05f, 1f);
            fx.StartCoroutine(fx.HitStopRoutine(seconds));
        }

        // paints a sprite pure white for a moment, the classic "it got hit" blink
        public static void HitFlash(SpriteRenderer target, float seconds = 0.09f)
        {
            if (target == null || target.sprite == null) return;
            if (flashMaterial == null)
            {
                var shader = Shader.Find("GUI/Text Shader");
                if (shader == null) return;
                flashMaterial = new Material(shader);
            }
            var fx = new GameObject("HitFlash").AddComponent<ActionFeedback>();
            fx.transform.SetParent(target.transform, false);
            fx.duration = seconds;
            fx.tint = Color.white;
            fx.ghost = fx.gameObject.AddComponent<SpriteRenderer>();
            fx.ghost.sprite = target.sprite;
            fx.ghost.flipX = target.flipX;
            fx.ghost.flipY = target.flipY;
            fx.ghost.sharedMaterial = flashMaterial;
            fx.ghost.sortingLayerID = target.sortingLayerID;
            fx.ghost.sortingOrder = target.sortingOrder + 1;
            fx.follow = target;
        }

        // a thin ring that expands and fades
        public static void Ring(Vector3 point, Color color, float size)
        {
            var fx = new GameObject("Ring").AddComponent<ActionFeedback>();
            fx.transform.position = point;
            fx.duration = 0.3f;
            fx.tint = color;
            fx.grow = Vector3.one * size;
            fx.transform.localScale = fx.grow * 0.3f;
            fx.ghost = fx.gameObject.AddComponent<SpriteRenderer>();
            fx.ghost.sprite = RingSprite();
            fx.ghost.color = color;
            fx.ghost.sortingLayerName = SortingLayer.layers[SortingLayer.layers.Length - 1].name;
            fx.ghost.sortingOrder = 41;
        }

        // one soft speck drifting upward (healing, pickups)
        public static void Mote(Vector3 point, Color color)
        {
            Burst(point, color, 1, 0f, true);
        }

        static Material flashMaterial;
        static Sprite crescent, ring;

        static Sprite Crescent()
        {
            if (crescent != null) return crescent;
            const int w = 48, h = 24;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // the space between two offset ellipses: thick in the middle, sharp at both tips
                    float u = (x - w * 0.5f) / (w * 0.5f), v = (y - 2f) / (h - 2f);
                    float outer = u * u + (v - 0f) * (v - 0f) * 0.9f;
                    float inner = u * u * 1.15f + (v + 0.28f) * (v + 0.28f) * 1.25f;
                    bool on = outer <= 1f && inner > 1f && v >= 0f;
                    float edge = Mathf.Clamp01((1f - outer) * 6f);
                    tex.SetPixel(x, y, on ? new Color(1f, 1f, 1f, Mathf.Lerp(0.5f, 1f, edge)) : Color.clear);
                }
            tex.Apply();
            return crescent = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.35f), 32f);
        }

        static Sprite RingSprite()
        {
            if (ring != null) return ring;
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    tex.SetPixel(x, y, d <= n * 0.5f && d >= n * 0.5f - 2f ? Color.white : Color.clear);
                }
            tex.Apply();
            return ring = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 32f);
        }

        private IEnumerator HitStopRoutine(float seconds)
        {
            hitStopOwner = this;
            savedScale = Time.timeScale;
            savedFixed = Time.fixedDeltaTime;
            Time.timeScale = appliedScale;
            Time.fixedDeltaTime = savedFixed * appliedScale;
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                yield return null;
                if (Time.timeScale > 0f && !OneLastTime.GameInput.Blocked) elapsed += Time.unscaledDeltaTime;
            }
            RestoreClock();
            Destroy(gameObject);
        }

        private void RestoreClock()
        {
            if (hitStopOwner != this) return;
            // Leave a newer pause/cutscene's scale untouched.
            if (Mathf.Approximately(Time.timeScale, appliedScale)) Time.timeScale = savedScale;
            if (Mathf.Approximately(Time.fixedDeltaTime, savedFixed * appliedScale)) Time.fixedDeltaTime = savedFixed;
            hitStopOwner = null;
        }

        private void OnDisable() => RestoreClock();
        private SpriteRenderer[] sparks;
        private Vector3[] velocities;
        private SpriteRenderer ghost;
        private TextMeshPro text;
        private Color tint;
        private float age, duration = 0.35f;
        private Vector3 origin, grow;
        private SpriteRenderer follow;
        private bool rising;

        public static void Burst(Vector3 point, Color color, int count = 6, float speed = 1f, bool rise = false)
        {
            if (pixel == null) pixel = Sprite.Create(Texture2D.whiteTexture,
                new Rect(0, 0, 1, 1), Vector2.one * 0.5f, 1);
            var fx = new GameObject("Sparks").AddComponent<ActionFeedback>();
            fx.transform.position = point;
            fx.tint = color;
            fx.sparks = new SpriteRenderer[count];
            fx.velocities = new Vector3[count];
            fx.rising = rise;
            if (rise) fx.duration = 0.9f;
            for (int i = 0; i < count; i++)
            {
                var spark = new GameObject("Spark").AddComponent<SpriteRenderer>();
                spark.transform.SetParent(fx.transform, false);
                spark.sprite = pixel;
                spark.color = color;
                spark.sortingLayerName = SortingLayer.layers[SortingLayer.layers.Length - 1].name;
                spark.sortingOrder = 40;
                spark.transform.localScale = Vector3.one * Random.Range(0.035f, 0.065f);
                fx.sparks[i] = spark;
                fx.velocities[i] = rise ? new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.6f, 1f))
                    : new Vector3(Random.Range(-1.7f, 1.7f), Random.Range(0.6f, 2f)) * speed;
            }
        }

        // A stable, high-contrast message for information the player needs time to read.
        public static void Notice(Vector3 point, string message)
        {
            if (notice != null)
            {
                notice.age = 0f;
                notice.origin = point;
                notice.transform.position = point;
                notice.text.text = message;
                return;
            }
            var fx = new GameObject("ReadableNotice").AddComponent<ActionFeedback>();
            notice = fx;
            fx.readableNotice = true;
            fx.duration = 1.8f;
            fx.origin = point;
            fx.transform.position = point;
            fx.tint = Color.white;
            fx.text = fx.gameObject.AddComponent<TextMeshPro>();
            fx.text.font = MenuKit.CombatFont;
            fx.text.text = message;
            fx.text.fontSize = 4.6f;
            fx.text.fontStyle = FontStyles.Normal;
            fx.text.color = Color.white;
            fx.text.outlineWidth = 0.14f;
            fx.text.outlineColor = new Color32(20, 17, 15, 255);
            fx.text.alignment = TextAlignmentOptions.Center;
            fx.text.rectTransform.sizeDelta = new Vector2(4.6f, 0.7f);
            var renderer = fx.text.GetComponent<MeshRenderer>();
            renderer.sortingLayerName = SortingLayer.layers[SortingLayer.layers.Length - 1].name;
            renderer.sortingOrder = 46;
            if (pixel == null) pixel = Sprite.Create(Texture2D.whiteTexture,
                new Rect(0, 0, 1, 1), Vector2.one * 0.5f, 1f);
            fx.noticeBack = new GameObject("Backing").AddComponent<SpriteRenderer>();
            fx.noticeBack.transform.SetParent(fx.transform, false);
            fx.noticeBack.sprite = pixel;
            fx.noticeBack.transform.localScale = new Vector3(4.2f, 0.72f, 1f);
            fx.noticeBack.color = new Color(0.07f, 0.055f, 0.045f, 0.9f);
            fx.noticeBack.sortingLayerName = SortingLayer.layers[SortingLayer.layers.Length - 1].name;
            fx.noticeBack.sortingOrder = 45;
        }

        public static void DamageNumber(Vector3 point, int damage, bool heavy = false, bool critical = false, bool received = false)
        {
            if (damage <= 0) return;
            var fx = new GameObject("DamageNumber").AddComponent<ActionFeedback>();
            fx.damageNumber = true;
            fx.duration = critical ? 1.15f : 0.9f;
            var camera = Camera.main;
            fx.numberWorldScale = camera != null && camera.orthographic ? camera.orthographicSize / 5f : 1f;
            fx.numberLane = numberSequence++ % 3 - 1;
            // Log scaling makes large hits prominent without letting boss damage cover the screen.
            float damageSize = Mathf.Clamp(1f + .45f * Mathf.Log(1f + damage / 10f, 2f), 1f, 3.25f);
            fx.numberScale = damageSize * (critical ? 1.15f : heavy ? 1.08f : 1f);
            fx.origin = point + new Vector3(fx.numberLane * 0.42f, 0.2f, 0) * fx.numberWorldScale;
            fx.transform.position = fx.origin;
            fx.tint = received ? new Color32(255, 111, 105, 255)
                : critical || heavy ? new Color32(255, 195, 86, 255) : new Color32(255, 245, 214, 255);
            fx.text = fx.gameObject.AddComponent<TextMeshPro>();
            fx.text.font = MenuKit.CombatFont;
            fx.text.text = critical ? "<size=45%>CRITICAL!</size>\n" + damage
                : (received ? "-" : "") + damage;
            fx.text.fontStyle = FontStyles.Normal;
            fx.text.fontSize = 2.6f * fx.numberWorldScale;
            fx.text.alignment = TextAlignmentOptions.Center;
            fx.text.enableWordWrapping = false;
            fx.text.rectTransform.sizeDelta = new Vector2(4, critical ? 2.3f : 1.5f) * fx.numberWorldScale;
            fx.text.outlineWidth = 0.22f;
            fx.text.outlineColor = new Color32(36, 21, 19, 255);
            fx.text.enableVertexGradient = true;
            fx.text.colorGradient = new VertexGradient(Color.white, Color.white, fx.tint, fx.tint);
            fx.text.color = fx.tint;
            var renderer = fx.text.GetComponent<MeshRenderer>();
            renderer.sortingLayerName = SortingLayer.layers[SortingLayer.layers.Length - 1].name;
            renderer.sortingOrder = 100;
            if (critical)
            {
                Ring(point, new Color(1f, 0.83f, 0.35f, 0.85f), 0.75f * fx.numberWorldScale);
                Burst(point, new Color(1f, 0.85f, 0.45f), 10, 1.2f * fx.numberWorldScale);
            }
            fx.AnimateDamageNumber();
        }

        private void AnimateDamageNumber()
        {
            float pop = age < 0.08f ? Mathf.Lerp(0.65f, 1.22f, age / 0.08f)
                : Mathf.Lerp(1.22f, 1f, Mathf.Clamp01((age - 0.08f) / 0.14f));
            transform.localScale = Vector3.one * (pop * numberScale);
            float progress = Mathf.Clamp01(age / duration);
            transform.position = origin + new Vector3(numberLane * 0.18f * progress,
                0.75f * (1f - (1f - progress) * (1f - progress)), 0) * numberWorldScale;
            transform.localRotation = Quaternion.Euler(0, 0, numberLane * 7f * (1f - Mathf.Clamp01(age / 0.18f)));
            Color color = tint;
            color.a = 1f - Mathf.InverseLerp(duration - 0.24f, duration, age);
            text.color = color;
        }

        public static void Popup(Vector3 point, string message, Color color, TMP_FontAsset font = null)
        {
            var fx = new GameObject("Feedback").AddComponent<ActionFeedback>();
            fx.duration = 0.65f;
            fx.origin = point;
            fx.transform.position = point;
            fx.tint = color;
            fx.text = fx.gameObject.AddComponent<TextMeshPro>();
            fx.text.font = MenuKit.CombatFont;
            fx.text.text = message;
            fx.text.color = color;
            fx.text.fontSize = 2.2f;
            fx.text.fontStyle = FontStyles.Normal;
            fx.text.enableWordWrapping = false;
            fx.text.outlineWidth = 0.18f;
            fx.text.outlineColor = new Color32(36, 21, 19, 255);
            fx.text.alignment = TextAlignmentOptions.Center;
            fx.text.rectTransform.sizeDelta = new Vector2(8f, 1f);
            fx.text.GetComponent<MeshRenderer>().sortingLayerName = SortingLayer.layers[SortingLayer.layers.Length - 1].name;
            fx.text.GetComponent<MeshRenderer>().sortingOrder = 45;
        }

        public static void Afterimage(SpriteRenderer source, Color? color = null)
        {
            if (source == null || source.sprite == null) return;
            var fx = new GameObject("DashEcho").AddComponent<ActionFeedback>();
            fx.duration = 0.17f;
            fx.tint = color ?? new Color(0.73f, 0.81f, 0.87f, 0.28f);
            fx.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            fx.transform.localScale = source.transform.lossyScale;
            fx.ghost = fx.gameObject.AddComponent<SpriteRenderer>();
            fx.ghost.sprite = source.sprite;
            fx.ghost.color = fx.tint;
            fx.ghost.flipX = source.flipX;
            fx.ghost.flipY = source.flipY;
            fx.ghost.sortingLayerID = source.sortingLayerID;
            fx.ghost.sortingOrder = source.sortingOrder - 1;
        }

        private void Update()
        {
            if (damageNumber)
            {
                age += GameMenu.GameplayDeltaTime;
                AnimateDamageNumber();
                if (age >= duration) Destroy(gameObject);
                return;
            }
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            Color color = tint;
            color.a *= readableNotice ? 1f - Mathf.InverseLerp(duration - 0.25f, duration, age) : 1f - t;
            if (ghost != null) ghost.color = color;
            if (grow != Vector3.zero) transform.localScale = grow * Mathf.Lerp(0.6f, 1f, 1f - (1f - t) * (1f - t));
            if (follow != null) { ghost.sprite = follow.sprite; ghost.flipX = follow.flipX; }
            if (text != null)
            {
                text.color = color;
                transform.position = readableNotice ? origin : origin + Vector3.up * (0.45f * (1f - (1f - t) * (1f - t)));
            }
            if (sparks != null)
                for (int i = 0; i < sparks.Length; i++)
                {
                    sparks[i].color = color;
                    sparks[i].transform.localPosition = velocities[i] * age + (rising ? Vector3.zero : Vector3.down * (2f * age * age));
                }
            if (noticeBack != null) noticeBack.color = new Color(0.07f, 0.055f, 0.045f, color.a * 0.9f);
            if (age >= duration) Destroy(gameObject);
        }
    }
}
