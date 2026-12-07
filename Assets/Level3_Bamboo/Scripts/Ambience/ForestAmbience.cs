using UnityEngine;

namespace Level3Bamboo
{
    // All the small looping decoration motion in Level 3, one component with a Kind:
    // fireflies blink and hover, butterflies flutter, birds hop, mist drifts, light rays pulse,
    // and river props bob in place or drift across with the current.
    public class ForestAmbience : MonoBehaviour
    {
        public enum Kind { Firefly, Butterfly, Bird, Mist, LightRay, RiverBob, RiverDrift }

        public Kind kind;
        public SpriteRenderer art;
        public float phase;
        public float speed = 1f;
        [Range(0f, 2f)] public float brightness = 0.8f;
        [Tooltip("Butterfly: loop width. Mist: drift distance. River: x/y range.")]
        public Vector2 range = new Vector2(0.48f, 0f);
        [Tooltip("Bird only.")] public Sprite wingsUp;
        [Tooltip("Bird only.")] public float flapEverySeconds = 5f;

        Vector3 home, scale;
        Color tint;
        Sprite perched;

        void Start()
        {
            if (art == null) art = GetComponent<SpriteRenderer>();
            home = art.transform.localPosition;
            scale = art.transform.localScale;
            tint = art.color;
            perched = art.sprite;
        }

        void Update()
        {
            float t = Time.timeSinceLevelLoad;
            var tr = art.transform;
            var c = tint;
            switch (kind)
            {
                case Kind.Firefly:
                    tr.localPosition = home + new Vector3(Mathf.Sin(t * 0.7f + phase) * 0.42f, Mathf.Sin(t * 1.1f + phase * 4f) * 0.23f);
                    c.a *= Mathf.Clamp01(Mathf.Sin(Mathf.Repeat(t * 0.24f + phase, 1f) * Mathf.PI) * brightness);
                    art.color = c;
                    break;
                case Kind.Butterfly:
                    t = t * speed + phase;
                    tr.localPosition = home + new Vector3(Mathf.Sin(t * 0.7f) * range.x, Mathf.Sin(t * 1.95f) * 0.24f);
                    tr.localScale = new Vector3(scale.x * (0.36f + 0.64f * Mathf.Abs(Mathf.Sin(t * 9f))), scale.y, scale.z);
                    break;
                case Kind.Bird:
                    float hop = Mathf.InverseLerp(0.84f, 1f, Mathf.Repeat(t / flapEverySeconds + phase, 1f));
                    art.sprite = hop > 0f && hop < 1f ? wingsUp : perched;
                    tr.localPosition = home + new Vector3(Mathf.Sin(hop * Mathf.PI * 2f) * 0.36f, Mathf.Sin(hop * Mathf.PI) * 0.4f);
                    break;
                case Kind.Mist:
                    float loop = Mathf.Repeat(t * 0.035f * speed + phase, 1f);
                    tr.localPosition = home + Vector3.right * ((loop - 0.5f) * range.x);
                    c.a *= Mathf.Clamp01(Mathf.Sin(loop * Mathf.PI) * brightness);
                    art.color = c;
                    break;
                case Kind.LightRay:
                    c.a *= Mathf.Clamp01((0.65f + Mathf.Sin(t * 0.7f + phase) * 0.27f) * brightness);
                    art.color = c;
                    break;
                case Kind.RiverBob:
                    t = Time.time * speed + phase;
                    tr.localPosition = home + new Vector3(Mathf.Sin(t) * range.x, Mathf.Sin(t * 1.7f) * range.y);
                    break;
                case Kind.RiverDrift:
                    float cycle = Mathf.Repeat(Time.time * speed + phase, 1f);
                    tr.localPosition = home + (Vector3)(range * cycle);
                    c.a = Mathf.Sin(cycle * Mathf.PI) * 0.7f;
                    art.color = c;
                    break;
            }
        }
    }
}
