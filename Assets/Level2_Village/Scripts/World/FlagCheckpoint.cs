using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class FlagCheckpoint : MonoBehaviour
{
    [SerializeField] private Transform respawnPoint;
    private LevelManager levelManager;

    private void Start()
    {
        levelManager = FindObjectOfType<LevelManager>();
        ConfigureLights();
    }

    [Header("Checkpoint sparks")]
    [Tooltip("Optional. Leave empty and the script builds a glowing material for you.")]
    [SerializeField] private Material sparkMaterial;

    [Tooltip("How many sparks fly out each time the checkpoint is touched.")]
    [SerializeField] private int sparkCount = 24;

    [Tooltip("How long the burst lasts, in seconds. Sparks come out one at a time across this window.")]
    [SerializeField] private float burstTime = 0.3f;

    [Tooltip("Sparks start anywhere this far left or right of the pole's base.")]
    [SerializeField] private float spreadWidth = 0.55f;

    [Tooltip("Smallest and largest spark size, in world units.")]
    [SerializeField] private float minSize = 0.1f;
    [SerializeField] private float maxSize = 0.3f;

    [Tooltip("Shortest and longest spark life, in seconds.")]
    [SerializeField] private float minLife = 0.6f;
    [SerializeField] private float maxLife = 1.2f;

    [Tooltip("Slowest and fastest upward launch speed.")]
    [SerializeField] private float minRise = 1.2f;
    [SerializeField] private float maxRise = 2.4f;

    [Tooltip("Pulls sparks downward over time. Higher means they fall back sooner.")]
    [SerializeField] private float gravityPull = 0.6f;

    [Tooltip("Air resistance. Higher means sparks slow down faster.")]
    [SerializeField] private float airDrag = 1f;

    [SerializeField] private ParticleSystem lights;
    private Material ownedMaterial;
    private Texture2D ownedTexture;

    private void OnTriggerEnter2D(Collider2D other)
    {
        Rigidbody2D player = other.attachedRigidbody;
        if (player == null || !player.CompareTag("Player")) return;

        float footOffset = player.position.y - other.bounds.min.y;
        Bounds flag = GetComponent<BoxCollider2D>().bounds;
        levelManager.ActivateCheckpoint(respawnPoint, footOffset);

        EmitLights(new Vector2(flag.center.x, flag.min.y));
    }

    private void EmitLights(Vector2 origin)
    {
        lights.transform.position = origin;
        lights.Play();

        StartCoroutine(EmitBurst(origin));
    }

    private IEnumerator EmitBurst(Vector2 origin)
    {
        float gap = burstTime / Mathf.Max(1, sparkCount);

        for (int i = 0; i < sparkCount; i++)
        {
            SpawnSpark(origin);
            yield return new WaitForSeconds(gap);
        }
    }

    private void SpawnSpark(Vector2 origin)
    {
        float sizeRoll = Random.value * Random.value;

        var spark = new ParticleSystem.EmitParams
        {
            position = origin + Vector2.right * Random.Range(-spreadWidth, spreadWidth),

            velocity = new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(minRise, maxRise)),

            startSize = Mathf.Lerp(minSize, maxSize, sizeRoll),
            startLifetime = Random.Range(minLife, maxLife)
        };

        lights.Emit(spark, 1);
    }

    private void ConfigureLights()
    {
        lights.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = lights.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startRotation = 0f;
        main.gravityModifier = 0f;
        main.startColor = Color.white;
        main.maxParticles = 500;

        var emission = lights.emission;
        emission.enabled = false;

        var shape = lights.shape;
        shape.enabled = false;

        var colorLife = lights.colorOverLifetime;
        colorLife.enabled = true;
        colorLife.color = MakeSparkGradient();

        var sizeLife = lights.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.5f, 0.6f),
            new Keyframe(1f, 0f)));

        var force = lights.forceOverLifetime;
        force.enabled = true;
        force.space = ParticleSystemSimulationSpace.World;
        force.y = new ParticleSystem.MinMaxCurve(-gravityPull);

        var airResist = lights.limitVelocityOverLifetime;
        airResist.enabled = true;
        airResist.limit = 100f;
        airResist.drag = airDrag;

        var noise = lights.noise;
        noise.enabled = true;
        noise.strength = 0.12f;
        noise.frequency = 1.5f;

        var flag = GetComponentInParent<SpriteRenderer>();
        var rend = lights.GetComponent<ParticleSystemRenderer>();

        rend.sharedMaterial = sparkMaterial != null ? sparkMaterial : BuildSparkMaterial();

        if (flag != null)
        {
            rend.sortingLayerID = flag.sortingLayerID;
            rend.sortingOrder = flag.sortingOrder + 2;
        }
    }

    private static Gradient MakeSparkGradient()
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 1f, 0.9f), 0f),
                new GradientColorKey(new Color(1f, 0.8f, 0.2f), 0.3f),
                new GradientColorKey(new Color(1f, 0.35f, 0.05f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.1f),
                new GradientAlphaKey(1f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });
        return gradient;
    }

    private Material BuildSparkMaterial()
    {
        bool usingUrp = GraphicsSettings.currentRenderPipeline != null;

        Shader shader = usingUrp
            ? Shader.Find("Universal Render Pipeline/Particles/Unlit")
            : Shader.Find("Legacy Shaders/Particles/Additive");

        if (shader == null)
        {
            Debug.LogWarning("FlagCheckpoint: particle shader not found. " +
                             "Assign a Spark Material in the Inspector.", this);
            return null;
        }

        ownedMaterial = new Material(shader) { name = "Checkpoint spark (generated)" };
        ownedTexture = MakeGlowTexture();
        ownedMaterial.mainTexture = ownedTexture;

        if (usingUrp)
        {
            ownedMaterial.SetTexture("_BaseMap", ownedTexture);
            ownedMaterial.SetFloat("_Surface", 1f);
            ownedMaterial.SetFloat("_Blend", 2f);
            ownedMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            ownedMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
            ownedMaterial.SetFloat("_ZWrite", 0f);
            ownedMaterial.SetFloat("_Cull", (float)CullMode.Off);
            ownedMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ownedMaterial.renderQueue = (int)RenderQueue.Transparent;
        }

        return ownedMaterial;
    }

    private static Texture2D MakeGlowTexture(int size = 64)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];
        float mid = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - mid) / mid;
                float dy = (y - mid) / mid;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = Mathf.Clamp01(1f - dist);
                alpha *= alpha;

                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    private void OnDestroy()
    {
        if (ownedMaterial != null) Destroy(ownedMaterial);
        if (ownedTexture != null) Destroy(ownedTexture);
    }
}