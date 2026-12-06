using UnityEngine;

public class HallwayLighting : MonoBehaviour
{
    [System.Serializable]
    public class Lantern
    {
        public Animator swing;
        public SpriteRenderer litPanels;
        public SpriteRenderer glow;
        public SpriteRenderer beam;
        public bool canGoOut;
        public float timingOffset;
    }

    public Transform[] sceneryGroups;
    public Lantern[] lanterns;
    public AudioSource revealAudio;
    public AudioClip creak;
    public AudioClip atmosphere;
    public Color nightTint = new Color(0.67f, 0.75f, 0.88f);
    public float darkenSeconds = 1.2f;
    public float lampDelay = 0.48f;
    public float fadeInSeconds = 0.85f;
    public float beamOpacity = 0.5f;
    public float glowOpacity = 0.48f;

    private SpriteRenderer[][] scenery;
    private Color[][] startingColors;
    private float elapsed;
    private bool playedReveal;
    private bool audioPaused;

    private void Start()
    {
        scenery = new SpriteRenderer[sceneryGroups.Length][];
        startingColors = new Color[sceneryGroups.Length][];
        for (int i = 0; i < sceneryGroups.Length; i++)
        {
            scenery[i] = sceneryGroups[i].GetComponentsInChildren<SpriteRenderer>();
            startingColors[i] = new Color[scenery[i].Length];
            for (int j = 0; j < scenery[i].Length; j++)
                startingColors[i][j] = scenery[i][j].color;
        }

        foreach (Lantern lantern in lanterns)
            lantern.swing.Play(0, 0, Mathf.Repeat(lantern.timingOffset * 0.31f, 1f));

        UpdateLights();
    }

    private void Update()
    {
        bool paused = Time.timeScale <= 0f;
        if (paused != audioPaused)
        {
            if (paused)
                revealAudio.Pause();
            else
                revealAudio.UnPause();
            audioPaused = paused;
        }
        if (paused)
            return;

        elapsed += Time.deltaTime;
        if (elapsed <= darkenSeconds + Time.deltaTime)
        {
            Color tint = Color.Lerp(Color.white, nightTint, Smooth(elapsed / darkenSeconds));
            for (int i = 0; i < scenery.Length; i++)
                for (int j = 0; j < scenery[i].Length; j++)
                    scenery[i][j].color = startingColors[i][j] * tint;
        }

        if (!playedReveal && elapsed >= darkenSeconds)
        {
            playedReveal = true;
            revealAudio.PlayOneShot(creak, 0.16f);
            revealAudio.PlayOneShot(atmosphere, 0.11f);
        }

        UpdateLights();
    }

    private void UpdateLights()
    {
        for (int i = 0; i < lanterns.Length; i++)
        {
            Lantern lamp = lanterns[i];
            float localTime = elapsed - darkenSeconds - i * lampDelay;
            float reveal = Smooth(localTime / fadeInSeconds);
            // A short dip on ignition is followed by a much slower, uneven fade.
            float ignition = 1f - 0.56f * Pulse(localTime, 0.47f, 0.23f);
            float time = Mathf.Max(0f, localTime - 1.3f) + lamp.timingOffset;
            float brightness = 0.78f + 0.14f * Mathf.Sin(time * 0.93f)
                + 0.07f * Mathf.Sin(time * 1.77f + lamp.timingOffset);

            if (lamp.canGoOut && localTime > 1.3f)
            {
                float phase = Mathf.Repeat(time, 13f + lamp.timingOffset * 0.28f);
                float outage = Smooth((phase - 7f) / 0.8f) * (1f - Smooth((phase - 9.3f) / 1.1f));
                brightness *= (1f - outage) * (1f - 0.55f * Pulse(phase, 10.1f, 0.3f));
            }

            brightness = Mathf.Clamp01(brightness * reveal * ignition);
            SetAlpha(lamp.litPanels, brightness);
            SetAlpha(lamp.glow, brightness * glowOpacity);
            SetAlpha(lamp.beam, brightness * beamOpacity);
        }
    }

    private static float Pulse(float time, float center, float width)
    {
        return 1f - Smooth(Mathf.Abs(time - center) / width);
    }

    private static float Smooth(float value)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(value));
    }

    private static void SetAlpha(SpriteRenderer renderer, float alpha)
    {
        Color color = renderer.color;
        color.a = alpha;
        renderer.color = color;
    }
}
