using UnityEngine;
using UnityEngine.Events;

public class FallingDebris : MonoBehaviour
{
    [Header("Section references")]
    [SerializeField] private BoxCollider2D warningZone, solid, hitbox, platform;
    [SerializeField] private SpriteRenderer visual, platformVisual;
    [SerializeField] private ParticleSystem dustPrefab;
    [SerializeField] private Material unlitDust;
    [SerializeField] private CameraShake shake;

    [Header("Timing and physics")]
    [SerializeField] private float warningTime = .8f;
    [SerializeField] private float platformDelay = .4f;
    [SerializeField] private float gravityScale = 2f, maxFallSpeed = 22f, killSpeed = 2f;
    [SerializeField] private float pitBottomY = 1f;
    [SerializeField] private float pixelsPerUnit = 15f;
    [Header("Dust")]
    [SerializeField] private Vector2 warningPuffSize = new Vector2(.95f, 1.45f);
    [SerializeField, Range(1, 8)] private int warningPuffsPerTick = 5;
    [SerializeField] private Gradient warningDustColor = new Gradient
    {
        colorKeys = new[] {
            new GradientColorKey(new Color(1f, .79f, .85f), 0f),
            new GradientColorKey(new Color(.84f, .54f, .65f), .6f),
            new GradientColorKey(new Color(.48f, .35f, .49f), 1f)
        },
        alphaKeys = new[] {
            new GradientAlphaKey(.35f, 0f), new GradientAlphaKey(.85f, .25f),
            new GradientAlphaKey(.72f, .8f), new GradientAlphaKey(0f, 1f)
        }
    };
    const float WarningDustGravity = 2f;
    [SerializeField, Min(1)] private float landingDustScale = 2.5f;

    [Header("Feedback")]
    [SerializeField] private UnityEvent OnWarning = new UnityEvent(), OnImpact = new UnityEvent(), OnLanded = new UnityEvent(), OnHitPlayer = new UnityEvent();

    enum Phase { Ready, Warning, Falling, Impact, Dropping, Landed }
    private Phase phase;
    private float timer, dustTimer, downwardSpeed;
    private bool hitPlayer;
    private Rigidbody2D body, support;
    private ParticleSystem dust, curtain;
    private Camera view;
    private Collider2D[] playerParts;
    private Vector2 start, platformStart;
    private float angle, platformAngle, startingGravity, platformGravity;
    private Vector3 visualStart, platformVisualStart;
    void Awake()
    {
        if (!platform) return;
        body = solid.attachedRigidbody;
        support = platform.attachedRigidbody;
        start = body.position;
        platformStart = support.position;
        startingGravity = body.gravityScale;
        platformGravity = support.gravityScale;
        angle = body.rotation;
        platformAngle = support.rotation;
        visualStart = visual.transform.localPosition;
        platformVisualStart = platformVisual.transform.localPosition;
        var player = GameObject.FindGameObjectWithTag("Player");
        playerParts = player ? player.GetComponentsInChildren<Collider2D>(true) : new Collider2D[0];
        if (dustPrefab)
        {
            dust = Instantiate(dustPrefab);
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            var props = new MaterialPropertyBlock();
            props.SetTexture("_MainTex", renderer.sharedMaterial.mainTexture);
            renderer.sharedMaterial = unlitDust;
            renderer.SetPropertyBlock(props);
            renderer.sortingLayerName = "Foreground";
            renderer.sortingOrder = 100;
            dust.transform.rotation = Quaternion.identity;

            view = Camera.main;
            curtain = Instantiate(dust);
            curtain.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(props);
            curtain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var curtainMain = curtain.main;
            curtainMain.maxParticles = 32;
            var noise = curtain.noise;
            noise.enabled = false;
            var fade = curtain.colorOverLifetime;
            fade.enabled = true;
            fade.color = warningDustColor;
            var force = curtain.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = 0f;
            force.y = -WarningDustGravity;
            force.z = 0f;
            var emission = curtain.emission;
            emission.enabled = false;
        }
        ResetState();
    }
    void OnDestroy()
    {
        if (dust) Destroy(dust.gameObject);
        if (curtain) Destroy(curtain.gameObject);
    }

    public void ResetState()
    {
        if (!body) return;
        body.gravityScale = startingGravity;
        support.gravityScale = platformGravity;
        Restore(body, start, angle);
        Restore(support, platformStart, platformAngle);
        visual.transform.localPosition = visualStart;
        platformVisual.transform.localPosition = platformVisualStart;
        warningZone.enabled = true;
        hitbox.enabled = false;
        foreach (var part in playerParts)
            if (part && part.isActiveAndEnabled) Physics2D.IgnoreCollision(solid, part);
        if (dust) dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (curtain) curtain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        phase = Phase.Ready;
        hitPlayer = false;
        downwardSpeed = 0;
    }
    static void Restore(Rigidbody2D rb, Vector2 p, float a)
    {
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0;
        rb.position = p;
        rb.rotation = a;
    }
    bool PlayerPart(Collider2D other)
    {
        return other.CompareTag("Player") || (other.attachedRigidbody && other.attachedRigidbody.CompareTag("Player"));
    }
    void OnTriggerEnter2D(Collider2D other) { HandlePlayer(other); }
    void OnTriggerStay2D(Collider2D other) { HandlePlayer(other); }
    // The offset warning box and the close-fitting damage trigger share this body.
    void HandlePlayer(Collider2D other)
    {
        if (!platform || !PlayerPart(other)) return;
        if (phase == Phase.Ready && warningZone.IsTouching(other))
        {
            warningZone.enabled = false;
            phase = Phase.Warning;
            dustTimer = 0;
            timer = Mathf.Max(.6f, warningTime);
            WarningDust(warningPuffsPerTick);
            OnWarning.Invoke();
        }
        else if (phase == Phase.Falling && !hitPlayer && downwardSpeed >= killSpeed && hitbox.IsTouching(other))
        {
            hitPlayer = true;
            Debug.Log("Falling debris hit the player. Wire OnHitPlayer to the death handler.", this);
            OnHitPlayer.Invoke();
        }
    }
    void FixedUpdate()
    {
        if (!platform) return;

        switch (phase)
        {
            case Phase.Warning:
                if (wobble(visual, visualStart, solid))
                {
                    hitbox.enabled = true;
                    Release(body);
                    phase = Phase.Falling;
                }
                break;
            case Phase.Falling:
                Limit(body);
                downwardSpeed = -body.velocity.y;
                break;
            case Phase.Impact:
                if (wobble(platformVisual, platformVisualStart, platform))
                {
                    Release(support);
                    phase = Phase.Dropping;
                }
                break;
            case Phase.Dropping:
                Limit(body);
                Limit(support);
                if (platform.bounds.min.y <= pitBottomY) land();
                break;
        }
    }

    bool wobble(SpriteRenderer sprite, Vector3 rest, Collider2D surface)
    {
        timer -= Time.fixedDeltaTime;
        if (timer <= 0)
        {
            sprite.transform.localPosition = rest;
            return true;
        }

        float offset = Mathf.Round(Mathf.Sin(timer * 48f)) / pixelsPerUnit;
        sprite.transform.localPosition = rest;
        sprite.transform.position += Vector3.right * offset;

        dustTimer -= Time.fixedDeltaTime;
        if (dustTimer <= 0)
        {
            if (phase == Phase.Warning) WarningDust(warningPuffsPerTick);
            else Puff(surface.bounds.center, 1);
            dustTimer = .1f;
        }
        return false;
    }

    void land()
    {
        Vector2 offset = Vector2.up * (pitBottomY - platform.bounds.min.y);
        Restore(support, support.position + offset, platformAngle);
        Restore(body, body.position + offset, angle);
        phase = Phase.Landed;
        Puff(new Vector2(support.position.x, pitBottomY), Mathf.RoundToInt(5 * solid.bounds.size.x), landingDustScale);
        if (shake) shake.Play(false);
        OnLanded.Invoke();
    }

    void Release(Rigidbody2D rb)
    {
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = gravityScale;
    }
    void Limit(Rigidbody2D rb)
    {
        float cap = Mathf.Max(.1f,maxFallSpeed - Mathf.Abs(Physics2D.gravity.y)*gravityScale*Time.fixedDeltaTime);
        if (rb.velocity.y < -cap) rb.velocity = Vector2.down * cap;
    }
    void OnCollisionEnter2D(Collision2D collision)
    {
        if (phase != Phase.Falling || collision.collider != platform) return;
        phase = Phase.Impact;
        hitbox.enabled = false;
        dustTimer = 0;
        timer = platformDelay;
        Puff(collision.GetContact(0).point, 10, landingDustScale);
        if (shake) shake.Play(true);
        OnImpact.Invoke();
    }
    void WarningDust(int count)
    {
        if (!curtain || !view) return;
        Bounds target = platform.bounds;
        Bounds hazard = visual.bounds;
        float radius = .325f; // Preserve the original fall path as the visual size changes.
        float top = view.ViewportToWorldPoint(new Vector3(.5f, 1f, platform.transform.position.z - view.transform.position.z)).y;
        float y = Mathf.Min(top - radius, hazard.min.y);
        float distance = y - (target.max.y + radius);
        if (distance <= 0) return;

        // The leading grains reach the landing before release, even at the shortest warning.
        float lifetime = Mathf.Min(.45f, Mathf.Sqrt(distance / WarningDustGravity));
        float speed = distance / lifetime - .5f * WarningDustGravity * lifetime;
        float halfWidth = Mathf.Max(0, Mathf.Min(target.extents.x, hazard.extents.x) - radius);
        for (int i = 0; i < count; i++)
        {
            var grain = new ParticleSystem.EmitParams();
            grain.position = new Vector3(target.center.x + Random.Range(-halfWidth, halfWidth), y, platform.transform.position.z);
            grain.velocity = Vector3.down * speed;
            grain.startLifetime = lifetime;
            grain.startColor = Color.white;
            grain.startSize = Random.Range(warningPuffSize.x, warningPuffSize.y);
            curtain.Emit(grain, 1);
        }
    }

    void Puff(Vector2 at, int count, float sizeScale = 1f)
    {
        if (!dust) return;
        for (int i=0; i<count; i++)
        {
            var e = new ParticleSystem.EmitParams();
            e.position = at + Vector2.right * Random.Range(-.35f,.35f);
            e.velocity = new Vector2(Random.Range(-.4f,.4f), Random.Range(-1.1f,-.2f));

            e.startSize = Random.Range(.12f,.38f) * sizeScale;
            e.startLifetime = Random.Range(.35f,.75f);
            e.startColor = new Color(1,1,1,.55f);
            dust.Emit(e,1);
        }
    }
}
