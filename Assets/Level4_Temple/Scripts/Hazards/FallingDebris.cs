using System.Collections;
using OneLastTime.Player;
using OneLastTime.Systems;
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
    [SerializeField] private float gravityScale = 2f, maxFallSpeed = 22f;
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
    [SerializeField] private float landingDustScale = 2.5f;
    [SerializeField] private AudioClip warningStone, warningSand;
    [SerializeField] private float stoneVolume = 0.65f, sandVolume = 0.85f, sandPitch = 1f;
    [SerializeField] private bool warningOnlyDust;
    [SerializeField] private AudioClip crossingVoice;
    [SerializeField] private Transform crossingLamp;
    [SerializeField] private Transform crossingViewTarget;
    private PlayerHealth crossingPlayer;
    private PlayerMovement crossingMovement;
    private Rigidbody2D crossingBody;
    private RigidbodyConstraints2D previousConstraints;
    private bool previousCanMove, previousCombatLock;
    private bool crossingShown;
    private Coroutine crossingCue;
    private Level3Bamboo.CameraFollow2D crossingCamera;
    private Transform crossingFocus, previousFocus;
    private float previousBlend;
    private RyuDialoguePanel crossingPanel;

    [Header("Feedback")]
    [SerializeField] private UnityEvent OnWarning = new UnityEvent(), OnImpact = new UnityEvent(), OnLanded = new UnityEvent(), OnHitPlayer = new UnityEvent();

    enum Phase { Ready, Warning, Falling, Impact, Dropping, Landed }
    private Phase phase;
    private float timer, dustTimer;
    private bool hitPlayer;
    private Rigidbody2D body, support;
    private ParticleSystem dust, curtain;
    private AudioSource sandSource;
    private AudioSource crossingVoiceSource;
    private Camera view;
    private Collider2D[] playerParts;
    private Vector2 start, platformStart;
    private float angle, platformAngle, startingGravity, platformGravity;
    private Vector3 visualStart, platformVisualStart;

    void Start()
    {
        if (platform == null)
            return;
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
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        playerParts = new Collider2D[0];
        if (player != null)
        {
            playerParts = player.GetComponentsInChildren<Collider2D>(true);
            crossingPlayer = player.GetComponent<PlayerHealth>();
        }
        if (dustPrefab != null)
            SetUpDust();
        if (warningSand)
        {
            sandSource = gameObject.AddComponent<AudioSource>();
            sandSource.playOnAwake = false;
            sandSource.clip = warningSand;
            sandSource.pitch = sandPitch;
        }
        if (crossingVoice)
        {
            crossingVoiceSource = gameObject.AddComponent<AudioSource>();
            crossingVoiceSource.playOnAwake = false;
        }
        ResetState();
    }

    void SetUpDust()
    {
        var particles = GameObject.Find("Particles");
        dust = Instantiate(dustPrefab, particles ? particles.transform : null);
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = dust.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystemRenderer renderer = dust.GetComponent<ParticleSystemRenderer>();
        MaterialPropertyBlock props = new MaterialPropertyBlock();
        props.SetTexture("_MainTex", renderer.sharedMaterial.mainTexture);
        renderer.sharedMaterial = unlitDust;
        renderer.SetPropertyBlock(props);
        renderer.sortingLayerName = "Foreground";
        renderer.sortingOrder = 100;
        dust.transform.rotation = Quaternion.identity;

        SetUpWarningDust(props);
    }

    void SetUpWarningDust(MaterialPropertyBlock props)
    {
        view = Camera.main;
        curtain = Instantiate(dust, dust.transform.parent);
        curtain.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(props);
        curtain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule curtainMain = curtain.main;
        curtainMain.maxParticles = 32;
        ParticleSystem.NoiseModule noise = curtain.noise;
        noise.enabled = false;
        ParticleSystem.ColorOverLifetimeModule fade = curtain.colorOverLifetime;
        fade.enabled = true;
        fade.color = warningDustColor;
        ParticleSystem.ForceOverLifetimeModule force = curtain.forceOverLifetime;
        force.enabled = true;
        force.space = ParticleSystemSimulationSpace.World;
        force.x = 0f;
        force.y = -WarningDustGravity;
        force.z = 0f;
        ParticleSystem.EmissionModule emission = curtain.emission;
        emission.enabled = false;
    }

    void OnDestroy()
    {
        if (dust != null)
            Destroy(dust.gameObject);
        if (curtain != null)
            Destroy(curtain.gameObject);
    }

    public void ResetState()
    {
        ClearCrossingCue();
        if (sandSource)
            sandSource.Stop();
        crossingShown = false;
        if (body == null)
            return;
        body.gravityScale = startingGravity;
        support.gravityScale = platformGravity;
        Restore(body, start, angle);
        Restore(support, platformStart, platformAngle);
        visual.transform.localPosition = visualStart;
        platformVisual.transform.localPosition = platformVisualStart;
        warningZone.enabled = true;
        hitbox.enabled = false;
        foreach (Collider2D part in playerParts)
        {
            if (part != null && part.isActiveAndEnabled)
                Physics2D.IgnoreCollision(solid, part);
        }
        if (dust != null)
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (curtain != null)
            curtain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        phase = Phase.Ready;
        hitPlayer = false;
    }

    static void Restore(Rigidbody2D rb, Vector2 position, float rotation)
    {
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0;
        rb.position = position;
        rb.rotation = rotation;
    }

    bool PlayerPart(Collider2D other)
    {
        if (other.tag == "Player")
            return true;
        Rigidbody2D otherBody = other.attachedRigidbody;
        return otherBody != null && otherBody.tag == "Player";
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        HandlePlayer(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        HandlePlayer(other);
    }

    // The offset warning box and the close-fitting damage trigger share this body.
    void HandlePlayer(Collider2D other)
    {
        if (platform == null || !PlayerPart(other))
            return;
        if (phase == Phase.Ready)
        {
            if (!warningZone.IsTouching(other))
                return;
            warningZone.enabled = false;
            phase = Phase.Warning;
            dustTimer = 0;
            timer = Mathf.Max(.6f, warningTime);
            WarningDust(warningPuffsPerTick);
            if (warningStone)
                AudioManager.Play(warningStone, stoneVolume);
            else
                AudioManager.Play(Sfx.DebrisWarning);
            if (sandSource)
            {
                sandSource.volume = sandVolume * OneLastTime.UI.GameMenu.SfxVolume;
                sandSource.Play();
            }
            else
                AudioManager.Play(Sfx.DebrisFall, 0.6f);
            OnWarning.Invoke();
        }
        else if (phase == Phase.Falling)
        {
            if (hitPlayer || other.isTrigger || !hitbox.IsTouching(other))
                return;
            PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
            if (!health || health.IsDead)
                return;
            hitPlayer = true;
            health.TakeFatalHit(other.ClosestPoint(hitbox.bounds.center));
            OnHitPlayer.Invoke();
        }
    }

    void FixedUpdate()
    {
        if (!crossingShown && crossingLamp && crossingPlayer &&
            !crossingPlayer.IsDead && Mathf.Abs(crossingPlayer.transform.position.x - crossingLamp.position.x) < 1f)
        {
            crossingShown = true;
            crossingCue = StartCoroutine(ShowCrossing());
        }
        UpdateDebrisPhase();
    }

    void UpdateDebrisPhase()
    {
        if (platform == null)
            return;

        switch (phase)
        {
            case Phase.Warning:
                WarnBeforeFall();
                break;
            case Phase.Falling:
                Limit(body);
                break;
            case Phase.Impact:
                WarnBeforePlatformDrop();
                break;
            case Phase.Dropping:
                Limit(body);
                Limit(support);
                if (platform.bounds.min.y <= pitBottomY)
                    land();
                break;
        }
    }

    void WarnBeforeFall()
    {
        if (!wobble(visual, visualStart, solid))
            return;
        hitbox.enabled = true;
        if (curtain)
            curtain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (sandSource)
            sandSource.Stop();
        Release(body);
        if (!warningSand)
            AudioManager.Play(Sfx.DebrisFall);
        phase = Phase.Falling;
    }

    void WarnBeforePlatformDrop()
    {
        if (!wobble(platformVisual, platformVisualStart, platform))
            return;
        Release(support);
        if (!warningSand)
            AudioManager.Play(Sfx.DebrisFall, 0.65f);
        phase = Phase.Dropping;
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
            if (phase == Phase.Warning)
                WarningDust(warningPuffsPerTick);
            else if (!warningOnlyDust)
                Puff(surface.bounds.center, 1);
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
        if (!warningOnlyDust)
            Puff(new Vector2(support.position.x, pitBottomY), Mathf.RoundToInt(5 * solid.bounds.size.x), landingDustScale);
        if (shake != null)
            shake.Play(false);
        AudioManager.Play(Sfx.TempleCollapse);
        OnLanded.Invoke();
    }

    IEnumerator ShowCrossing()
    {
        crossingMovement = crossingPlayer.GetComponent<PlayerMovement>();
        crossingBody = crossingPlayer.GetComponent<Rigidbody2D>();
        if (crossingMovement)
        {
            previousCanMove = crossingMovement.canMove;
            previousCombatLock = crossingMovement.CombatActionLocked;
            crossingMovement.canMove = false;
            crossingMovement.CombatActionLocked = true;
        }
        if (crossingBody)
        {
            previousConstraints = crossingBody.constraints;
            crossingBody.velocity = Vector2.zero;
            crossingBody.constraints |= RigidbodyConstraints2D.FreezePosition;
        }
        var panel = FindObjectOfType<RyuDialoguePanel>();
        if (panel)
        {
            crossingPanel = panel;
            crossingPanel.Show("The floor has collapsed... I'll have to jump.\n<size=65%>Space to skip</size>",
                voice: crossingVoice, voiceSource: crossingVoiceSource);
        }
        float dialogueEnds = Time.time + (crossingVoice ? crossingVoice.length : 1.2f);
        yield return null;
        while (Time.time < dialogueEnds && !Input.GetKeyDown(KeyCode.Space))
            yield return null;
        if (crossingVoiceSource)
            crossingVoiceSource.Stop();
        if (crossingPanel)
            crossingPanel.Hide();
        crossingPanel = null;
        if (crossingViewTarget && view && view.TryGetComponent(out crossingCamera))
        {
            previousFocus = crossingCamera.OverviewCenter;
            previousBlend = crossingCamera.OverviewBlend;
            crossingFocus = crossingViewTarget;
            crossingCamera.OverviewCenter = crossingFocus;
            crossingCamera.OverviewBlend = 1f;
        }
        yield return new WaitForSeconds(1.8f);
        RestoreCrossingCamera();
        yield return new WaitForSeconds(0.6f);
        crossingCue = null;
        ClearCrossingCue();
    }

    void OnDisable() => ClearCrossingCue();

    void ClearCrossingCue()
    {
        if (crossingVoiceSource)
            crossingVoiceSource.Stop();
        if (crossingCue != null)
            StopCoroutine(crossingCue);
        crossingCue = null;
        if (crossingPanel)
            crossingPanel.Hide();
        crossingPanel = null;
        RestoreCrossingCamera();
        if (crossingBody)
            crossingBody.constraints = previousConstraints;
        if (crossingMovement)
        {
            if (crossingPlayer && !crossingPlayer.IsDead)
                crossingMovement.canMove = previousCanMove;
            crossingMovement.CombatActionLocked = previousCombatLock;
        }
        crossingBody = null;
        crossingMovement = null;
    }

    void RestoreCrossingCamera()
    {
        if (crossingCamera && crossingCamera.OverviewCenter == crossingFocus)
        {
            crossingCamera.OverviewCenter = previousFocus;
            crossingCamera.OverviewBlend = previousBlend;
        }
        crossingFocus = null;
        crossingCamera = null;
    }

    void Release(Rigidbody2D rb)
    {
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = gravityScale;
    }

    void Limit(Rigidbody2D rb)
    {
        // Gravity adds speed during the next physics step. Leave room for it here.
        float gravityStep = Mathf.Abs(Physics2D.gravity.y) * gravityScale * Time.fixedDeltaTime;
        float cap = Mathf.Max(.1f, maxFallSpeed - gravityStep);
        if (rb.velocity.y < -cap)
            rb.velocity = Vector2.down * cap;
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (phase != Phase.Falling || collision.collider != platform)
            return;
        phase = Phase.Impact;
        hitbox.enabled = false;
        dustTimer = 0;
        timer = platformDelay;
        if (!warningOnlyDust)
            Puff(collision.GetContact(0).point, 10, landingDustScale);
        if (shake != null)
            shake.Play(true);
        AudioManager.Play(Sfx.DebrisImpact);
        OnImpact.Invoke();
    }

    void WarningDust(int count)
    {
        if (curtain == null || view == null)
            return;
        Bounds target = platform.bounds;
        Bounds hazard = visual.bounds;
        float radius = .325f; // Preserve the original fall path as the visual size changes.
        float top = view.ViewportToWorldPoint(new Vector3(.5f, 1f, platform.transform.position.z - view.transform.position.z)).y;
        float y = top - radius;
        if (hazard.min.y < y)
            y = hazard.min.y;
        float distance = y - (target.max.y + radius);
        if (distance <= 0)
            return;

        // The leading grains reach the landing before release, even at the shortest warning.
        float lifetime = Mathf.Sqrt(distance / WarningDustGravity);
        if (lifetime > .45f)
            lifetime = .45f;
        float speed = distance / lifetime - .5f * WarningDustGravity * lifetime;
        float half = target.extents.x < hazard.extents.x ? target.extents.x : hazard.extents.x;
        float halfWidth = Mathf.Max(0, half - radius);
        for (int i = 0; i < count; i++)
        {
            ParticleSystem.EmitParams grain = new ParticleSystem.EmitParams();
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
        if (dust == null)
            return;
        for (int i = 0; i < count; i++)
        {
            ParticleSystem.EmitParams puff = new ParticleSystem.EmitParams();
            puff.position = at + Vector2.right * Random.Range(-.35f, .35f);
            puff.velocity = new Vector2(Random.Range(-.4f, .4f), Random.Range(-1.1f, -.2f));

            puff.startSize = Random.Range(.12f, .38f) * sizeScale;
            puff.startLifetime = Random.Range(.35f, .75f);
            puff.startColor = new Color(1, 1, 1, .55f);
            dust.Emit(puff, 1);
        }
    }
}
