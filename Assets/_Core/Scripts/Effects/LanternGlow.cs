using UnityEngine;

namespace OneLastTime.Effects
{
    public class LanternGlow : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer innerGlow;
        [SerializeField] private SpriteRenderer outerGlow;
        [SerializeField] private float pulseSpeed = 2f;

        private SpriteRenderer[] glows;
        private Vector3[] positions = new Vector3[2];
        private Vector3[] scales = new Vector3[2];
        private Color[] colors = new Color[2];

        private void Awake()
        {
            glows = new[] { innerGlow, outerGlow };
            for (int i = 0; i < glows.Length; i++)
            {
                if (glows[i] == null) continue;
                positions[i] = glows[i].transform.localPosition;
                scales[i] = glows[i].transform.localScale;
                colors[i] = glows[i].color;
            }
        }

        private void Update()
        {
            for (int i = 0; i < glows.Length; i++)
            {
                if (glows[i] == null) continue;
                float time = Time.time * pulseSpeed + transform.position.x * 0.37f + i * 1.8f;
                float pulse = Mathf.Sin(time);
                glows[i].transform.localScale = scales[i] * (1f + pulse * 0.07f);
                glows[i].transform.localPosition = positions[i] +
                    new Vector3(Mathf.Sin(time * 0.7f), Mathf.Cos(time * 0.9f), 0f) * 0.06f;
                Color color = colors[i];
                color.a *= 0.9f + pulse * 0.1f;
                glows[i].color = color;
            }
        }

        private void OnDisable()
        {
            if (glows == null) return;
            for (int i = 0; i < glows.Length; i++)
            {
                if (glows[i] == null) continue;
                glows[i].transform.localPosition = positions[i];
                glows[i].transform.localScale = scales[i];
                glows[i].color = colors[i];
            }
        }
    }
}
