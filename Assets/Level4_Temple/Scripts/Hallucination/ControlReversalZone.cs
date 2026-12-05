using UnityEngine;
using UnityEngine.Events;

// Asks the hallucination system for a control reversal while Ryu stands inside the trigger.
// The system owns the sequence, so an ask made during a cue or a reversal is ignored.
public class ControlReversalZone : MonoBehaviour
{
    [Header("Cue")]
    [SerializeField] Animator cueAnimator;
    [SerializeField] AnimationClip cueClip;
    [SerializeField] float askInterval = 1f;

    public UnityEvent OnCueStarted, OnReversed, OnRestored;

    BoxCollider2D zone;
    Level4PlayerMovement player;
    HallucinationSystem system;
    Vector2 previous;
    float nextAsk;

    void Start()
    {
        zone = GetComponent<BoxCollider2D>();
        player = FindObjectOfType<Level4PlayerMovement>();
        system = FindObjectOfType<HallucinationSystem>();
        if (!zone || !zone.isTrigger || !player || !system)
        {
            Debug.LogWarning("Reversal zone needs a trigger, player and hallucination system.", this);
            enabled = false;
            return;
        }
        previous = player.transform.position;
    }

    void Update()
    {
        if (!player || !player.isActiveAndEnabled || !system || Time.timeScale == 0f)
            return;

        Vector2 position = player.transform.position;
        bool inside = zone.OverlapPoint(position) || Crossed(position);
        previous = position;
        if (!inside || Time.time < nextAsk)
            return;

        nextAsk = Time.time + askInterval;
        EnterZone();
    }

    // A dash can cross the whole trigger between two frames, so the path is checked too.
    bool Crossed(Vector2 position)
    {
        Vector2 travel = position - previous;
        if (travel == Vector2.zero)
            return false;
        Vector3 origin = new Vector3(previous.x, previous.y, zone.bounds.center.z);
        return zone.bounds.IntersectRay(new Ray(origin, travel), out float distance) && distance <= travel.magnitude;
    }

    void EnterZone()
    {
        if (!system.StartControlReversal())
            return;

        if (cueAnimator && cueClip)
        {
            cueAnimator.enabled = true;
            cueAnimator.Play(cueClip.name, 0, 0f);
        }
        OnCueStarted?.Invoke();
        system.OnControlsReversed.AddListener(NotifyReversed);
        system.OnControlsRestored.AddListener(NotifyRestored);
    }

    void NotifyReversed()
    {
        system.OnControlsReversed.RemoveListener(NotifyReversed);
        OnReversed?.Invoke();
    }

    void NotifyRestored()
    {
        system.OnControlsRestored.RemoveListener(NotifyRestored);
        OnRestored?.Invoke();
    }

    public void ResetZone()
    {
        nextAsk = 0f;
        if (player)
            previous = player.transform.position;
        if (cueAnimator && cueClip)
            cueAnimator.enabled = false;
        if (!system)
            return;
        system.OnControlsReversed.RemoveListener(NotifyReversed);
        system.OnControlsRestored.RemoveListener(NotifyRestored);
    }

    void OnDisable()
    {
        ResetZone();
    }
}
