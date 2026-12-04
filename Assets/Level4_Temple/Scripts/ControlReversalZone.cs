using UnityEngine;
using UnityEngine.Events;

// Reverses Ryu's left and right while he stands inside this trigger.
// A cue plays first; leaving the zone, or switching it off, always gives the controls back.
public class ControlReversalZone : MonoBehaviour
{
    [Header("Cue")]
    [SerializeField] Animator cueAnimator;
    [SerializeField] AnimationClip cueClip;
    [SerializeField] float cueDuration = 1.5f;
    [SerializeField] float maxReverseTime;

    [Header("Events")]
    public UnityEvent OnCueStarted;
    public UnityEvent OnReversed;
    public UnityEvent OnRestored;

    // Shared by every zone, so walking from one zone into the next never flips the controls back for a frame.
    static int zonesInside;
    static bool reversalUnlocked;

    BoxCollider2D zone;
    PlayerMovement player;
    bool inside, cuePlaying, reversed;
    float cueTimer, reverseTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSharedState()
    {
        zonesInside = 0;
        reversalUnlocked = false;
    }

    void Start()
    {
        zone = GetComponent<BoxCollider2D>();
        player = FindObjectOfType<PlayerMovement>();
        if (!zone || !zone.isTrigger || !player)
        {
            Debug.LogWarning("ControlReversalZone needs a trigger BoxCollider2D and Ryu's PlayerMovement.", this);
            enabled = false;
        }
    }

    void Update()
    {
        StepZone();
    }

    void StepZone()
    {
        if (!player)
            return;

        // Ryu died or was switched off while reversed.
        if (reversed && !player.isActiveAndEnabled)
        {
            ResetZone();
            return;
        }

        // A respawn can move him far away without a trigger exit arriving.
        if (inside && FarOutside())
        {
            LeaveZone();
            return;
        }

        // Timers use scaled time, so they pause with the game and resume with it.
        if (cuePlaying)
        {
            cueTimer += Time.deltaTime;
            if (cueTimer >= CueLength())
                BeginReversed();
        }

        if (!reversed || maxReverseTime <= 0f)
            return;

        reverseTimer += Time.deltaTime;
        if (reverseTimer >= maxReverseTime)
            RestoreControls();
    }

    bool FarOutside()
    {
        Bounds box = zone.bounds;
        Vector3 point = player.transform.position;
        float margin = 1f;
        return point.x < box.min.x - margin || point.x > box.max.x + margin
            || point.y < box.min.y - margin || point.y > box.max.y + margin;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.tag != "Player")
            return;
        EnterZone();
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.tag != "Player")
            return;
        LeaveZone();
    }

    void EnterZone()
    {
        if (inside)
            return;

        inside = true;
        zonesInside++;

        if (reversed)
            return;
        if (reversalUnlocked)
        {
            BeginReversed();
            return;
        }
        if (!cuePlaying)
            StartCue();
    }

    void LeaveZone()
    {
        if (!inside)
            return;

        inside = false;
        zonesInside = Mathf.Max(0, zonesInside - 1);

        // Left before the cue ended: cancel it, so the controls never reverse.
        if (!reversed)
            cuePlaying = false;

        if (zonesInside == 0)
            RestoreControls();
    }

    void StartCue()
    {
        cuePlaying = true;
        cueTimer = 0f;
        if (cueAnimator && cueClip)
            cueAnimator.Play(cueClip.name, 0, 0f);
        OnCueStarted?.Invoke();
    }

    float CueLength()
    {
        return cueClip ? cueClip.length : cueDuration;
    }

    void BeginReversed()
    {
        if (reversed)
            return;

        reversed = true;
        reversalUnlocked = true;
        cuePlaying = false;
        cueTimer = 0f;
        reverseTimer = 0f;
        player.controlsInverted = true;
        OnReversed?.Invoke();
    }

    void RestoreControls()
    {
        bool wasReversed = reversed;

        cuePlaying = false;
        reversed = false;
        reversalUnlocked = false;
        cueTimer = 0f;
        reverseTimer = 0f;

        if (player)
            player.controlsInverted = false;

        if (wasReversed)
            OnRestored?.Invoke();
    }

    [ContextMenu("Reset Zone")]
    public void ResetZone()
    {
        if (inside)
        {
            inside = false;
            zonesInside = Mathf.Max(0, zonesInside - 1);
        }
        RestoreControls();
    }

    // Call this from the respawn code once it exists: it clears every zone and the controls at once.
    public static void ResetAllZones()
    {
        zonesInside = 0;
        ControlReversalZone[] zones = FindObjectsOfType<ControlReversalZone>();
        for (int i = 0; i < zones.Length; i++)
            zones[i].ResetZone();
    }

    void OnDisable()
    {
        LeaveZone();
    }

    void OnDestroy()
    {
        LeaveZone();
    }
}
