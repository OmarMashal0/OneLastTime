using UnityEngine;
using UnityEngine.Events;

// A hanging axe above one platform. It is harmless while parked, rocks as a warning,
// then makes a fixed number of passes across the platform and settles back to rest.
// Nothing here is random and the axe never follows the player.
public class AxeTrap : MonoBehaviour
{
    [Header("Timing (seconds)")]
    [SerializeField, Tooltip("Visible warning before the first pass. Anything under 0.8 is raised to 0.8.")]
    float warningTime = 1.2f;
    [SerializeField, Tooltip("One pass: swing out to the strike angle and back again.")]
    float swingDuration = 1.2f;
    [SerializeField, Tooltip("Slow settle back to the parked angle. Also used when the sequence is cancelled.")]
    float returnDuration = 1f;
    [SerializeField, Tooltip("How many passes the axe makes after one landing.")]
    int swingCount = 2;

    [Header("Angles (degrees around the pivot)")]
    [SerializeField, Tooltip("Parked angle: the blade hangs clear to one side of the platform.")]
    float restAngle = 65f;
    [SerializeField, Tooltip("Angle the chop ends at: 0 hangs straight down over the platform.")]
    float swingAngle = 0f;
    [SerializeField, Tooltip("How far the axe rocks from side to side while it warns.")]
    float warningRock = 4f;

    [Header("Behaviour")]
    [SerializeField, Tooltip("Keep swinging without waiting for the player to step off and land again.")]
    bool repeatWhileStanding;

    [Header("References (found automatically when empty)")]
    [SerializeField] Rigidbody2D pivot;
    [SerializeField] Collider2D blade;
    [SerializeField] Transform platform;

    [Header("Events")]
    public UnityEvent OnWarning = new UnityEvent();
    public UnityEvent OnSwingStarted = new UnityEvent();
    public UnityEvent OnPassCompleted = new UnityEvent();
    public UnityEvent OnHitPlayer = new UnityEvent();

    enum Phase { Rest, Warning, Out, Back, Returning }

    Phase phase;
    float angle, timer, rockTimer, returnFrom;
    int passesDone;
    bool armed = true;
    bool hitThisPass;
    bool playerOnPlatform;
    bool ready;
    Vector2 platformStart;
    Rigidbody2D player;

    void Awake()
    {
        if (!pivot)
            pivot = GetComponent<Rigidbody2D>();
        if (!blade)
            blade = GetComponent<Collider2D>();

        GameObject ryu = GameObject.FindGameObjectWithTag("Player");
        if (ryu)
            player = ryu.GetComponent<Rigidbody2D>();

        AxeLandingZone zone = FindObjectOfType<AxeLandingZone>();
        if (!platform && zone)
            platform = zone.transform.parent;

        ready = pivot != null && blade != null && player != null;
        if (!ready)
            Debug.LogWarning("AxeTrap needs a kinematic pivot, a blade trigger and the player (tag Player).", this);
        if (platform == null)
            Debug.LogWarning("AxeTrap found no platform, so it cannot notice the platform falling.", this);
    }

    void Start()
    {
        if (platform)
            platformStart = platform.position;
        if (!ready)
            return;
        blade.enabled = false;
        SetAngle(restAngle);
        pivot.MoveRotation(angle);
        phase = Phase.Rest;
    }

    void FixedUpdate()
    {
        if (!ready)
            return;

        // The player died or left the scene: put the axe away so it cannot hit a corpse.
        if (!player || !player.gameObject.activeInHierarchy)
        {
            ResetState();
            return;
        }

        // The platform dropped (debris sequence): stop at once and settle back.
        if (PlatformMoved())
            CancelToRest();

        StepPhase();
        pivot.MoveRotation(angle);
    }

    void StepPhase()
    {
        if (phase == Phase.Warning)
            StepWarning();
        else if (phase == Phase.Out)
            StepOut();
        else if (phase == Phase.Back)
            StepBack();
        else if (phase == Phase.Returning)
            StepReturning();
    }

    void StepWarning()
    {
        timer -= Time.fixedDeltaTime;
        rockTimer += Time.fixedDeltaTime;
        SetAngle(restAngle + Mathf.Sin(rockTimer * 8f) * warningRock);
        if (timer > 0f)
            return;

        SetAngle(restAngle);
        phase = Phase.Out;
        timer = 0f;
        passesDone = 0;
        BeginPass();
        OnSwingStarted.Invoke();
    }

    void StepOut()
    {
        timer += Time.fixedDeltaTime;
        float t = Mathf.Clamp01(timer / HalfPass());
        SetAngle(Mathf.Lerp(restAngle, swingAngle, Mathf.SmoothStep(0f, 1f, t)));
        if (t < 1f)
            return;

        // The return trip is harmless.
        phase = Phase.Back;
        timer = 0f;
        blade.enabled = false;
    }

    void StepBack()
    {
        timer += Time.fixedDeltaTime;
        float t = Mathf.Clamp01(timer / HalfPass());
        SetAngle(Mathf.Lerp(swingAngle, restAngle, Mathf.SmoothStep(0f, 1f, t)));
        if (t < 1f)
            return;

        passesDone++;
        OnPassCompleted.Invoke();
        hitThisPass = false;
        timer = 0f;

        if (passesDone >= Mathf.Max(1, swingCount))
        {
            armed = false;
            StartReturn();
            return;
        }

        phase = Phase.Out;
        BeginPass();
    }

    void StepReturning()
    {
        timer += Time.fixedDeltaTime;
        float t = Mathf.Clamp01(timer / Mathf.Max(.05f, returnDuration));
        SetAngle(Mathf.Lerp(returnFrom, restAngle, Mathf.SmoothStep(0f, 1f, t)));
        if (t < 1f)
            return;

        SetAngle(restAngle);
        phase = Phase.Rest;
        armed = true;
        if (repeatWhileStanding && playerOnPlatform)
            BeginWarning();
    }

    void BeginWarning()
    {
        armed = false;
        phase = Phase.Warning;
        timer = Mathf.Max(.8f, warningTime);
        rockTimer = 0f;
        blade.enabled = false;
        OnWarning.Invoke();
    }

    void BeginPass()
    {
        hitThisPass = false;
        blade.enabled = true;
    }

    void StartReturn()
    {
        returnFrom = angle;
        phase = Phase.Returning;
        timer = 0f;
        blade.enabled = false;
    }

    // Cancel whatever is happening and ease back to the parked angle.
    void CancelToRest()
    {
        if (phase == Phase.Rest || phase == Phase.Returning)
            return;
        passesDone = 0;
        hitThisPass = false;
        StartReturn();
    }

    bool PlatformMoved()
    {
        if (platform == null)
            return false;
        return Vector2.Distance(platform.position, platformStart) > .5f;
    }

    float HalfPass()
    {
        return Mathf.Max(.05f, swingDuration * .5f);
    }

    void SetAngle(float degrees)
    {
        angle = degrees;
    }

    // Called by the landing strip on top of the platform.
    public void PlayerLanded()
    {
        playerOnPlatform = true;
        if (!ready || phase != Phase.Rest || !armed)
            return;
        BeginWarning();
    }

    // Called when the player steps off: the sequence stops and re-arms.
    public void PlayerLeft()
    {
        playerOnPlatform = false;
        armed = true;
        CancelToRest();
    }

    // Call this after a respawn (or wire it to the respawn event).
    public void ResetState()
    {
        if (!ready)
            return;
        phase = Phase.Rest;
        armed = true;
        hitThisPass = false;
        passesDone = 0;
        playerOnPlatform = false;
        blade.enabled = false;
        SetAngle(restAngle);
        pivot.MoveRotation(angle);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        TryHit(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        TryHit(other);
    }

    // One hit per pass, and only while the axe is sweeping out.
    void TryHit(Collider2D other)
    {
        if (phase != Phase.Out || hitThisPass || player == null)
            return;
        if (other.attachedRigidbody != player && other.tag != "Player")
            return;

        hitThisPass = true;
        Debug.Log("Suspended axe hit the player. Wire OnHitPlayer to the death handler.", this);
        OnHitPlayer.Invoke();
    }
}
