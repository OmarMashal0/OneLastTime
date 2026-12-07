using UnityEngine;

public class TempleHallLamp : MonoBehaviour
{
    public SpriteRenderer lightPool;
    public SpriteRenderer animatedGlow;
    public SpriteRenderer downwardLight;
    public SpriteRenderer floorLight;
    public float startingOffset;
    public float swayDegrees;
    public float flickerStrength = 0.15f;
    public float flickerSpeed = 1f;
    public bool canGoOut;
    public Vector2 secondsBetweenOutages = new Vector2(9f, 19f);
    public Vector2 secondsDark = new Vector2(0.8f, 2f);

    private SpriteRenderer fixture;
    private Color fixtureColor;
    private Color poolColor;
    private Color glowColor;
    private Color downwardColor;
    private Color floorColor;
    private Quaternion startingRotation;
    private System.Random timing;
    private float outageStarts;
    private float darkDuration;
    private bool flickerBeforeOutage;

    private void Start()
    {
        fixture = GetComponent<SpriteRenderer>();
        fixtureColor = fixture.color;
        poolColor = lightPool.color;
        if (animatedGlow != null)
            glowColor = animatedGlow.color;
        if (downwardLight != null)
            downwardColor = downwardLight.color;
        if (floorLight != null)
            floorColor = floorLight.color;
        startingRotation = transform.localRotation;
        timing = new System.Random(Mathf.RoundToInt(startingOffset * 1000f));
        ScheduleOutage(Time.timeSinceLevelLoad + startingOffset * 0.35f);
    }

    private void Update()
    {
        float time = Time.timeSinceLevelLoad;
        float lampTime = time + startingOffset;
        // Smooth noise keeps the fixtures from repeating the same wave in sync.
        float variation = Mathf.PerlinNoise(startingOffset * 1.7f, lampTime * flickerSpeed);
        float brightness = Mathf.Clamp01(0.83f + (variation - 0.5f) * flickerStrength * 2f);

        if (canGoOut)
            brightness *= OutageBrightness(time);

        fixture.color = Color.Lerp(fixtureColor * new Color(0.36f, 0.39f, 0.48f, 1f), fixtureColor, brightness);
        SetBrightness(lightPool, poolColor, brightness);
        if (animatedGlow != null)
            SetBrightness(animatedGlow, glowColor, brightness);
        if (downwardLight != null)
            SetBrightness(downwardLight, downwardColor, brightness);
        if (floorLight != null)
            SetBrightness(floorLight, floorColor, brightness);
        if (swayDegrees > 0f)
            transform.localRotation = startingRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(lampTime * 1.05f) * swayDegrees);
    }

    private float OutageBrightness(float time)
    {
        const float fadeOutSeconds = 0.48f;
        const float fadeInSeconds = 1.1f;
        float phase = time - outageStarts;
        float relightStarts = fadeOutSeconds + darkDuration;

        if (phase < 0f)
        {
            // One brief dip before some outages. Each lamp has its own schedule.
            if (flickerBeforeOutage && phase > -0.58f && phase < -0.41f)
                return 0.32f;
            return 1f;
        }
        if (phase < fadeOutSeconds)
            return 1f - Mathf.SmoothStep(0f, 1f, phase / fadeOutSeconds);
        if (phase < relightStarts)
            return 0f;
        if (phase < relightStarts + fadeInSeconds)
            return Mathf.SmoothStep(0f, 1f, (phase - relightStarts) / fadeInSeconds);

        ScheduleOutage(time);
        return 1f;
    }

    private void ScheduleOutage(float time)
    {
        outageStarts = time + ChooseDuration(secondsBetweenOutages);
        darkDuration = ChooseDuration(secondsDark);
        flickerBeforeOutage = timing.NextDouble() < 0.6;
    }

    private float ChooseDuration(Vector2 range)
    {
        return Mathf.Lerp(range.x, range.y, (float)timing.NextDouble());
    }

    private static void SetBrightness(SpriteRenderer renderer, Color color, float brightness)
    {
        color.a *= brightness;
        renderer.color = color;
    }
}
