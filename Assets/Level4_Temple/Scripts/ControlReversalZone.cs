using UnityEngine;
using UnityEngine.Events;

public class ControlReversalZone : MonoBehaviour
{
    [SerializeField] Animator cueAnimator;
    [SerializeField] AnimationClip cueClip;
    public UnityEvent OnCueStarted, OnReversed, OnRestored;

    BoxCollider2D zone;
    PlayerMovement player;
    HallucinationSystem system;
    Vector2 previous;
    bool fired;

    void Start()
    {
        zone = GetComponent<BoxCollider2D>();
        player = FindObjectOfType<PlayerMovement>();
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
        if (fired || !player || !player.isActiveAndEnabled || !system || Time.timeScale == 0f)
            return;
        Vector2 position = player.transform.position;
        if (zone.OverlapPoint(position) || Crossed(position))
            EnterZone();
        previous = position;
    }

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
        fired = true;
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
        if (player)
            previous = player.transform.position;
        if (!fired)
            return;
        fired = false;
        if (cueAnimator && cueClip)
            cueAnimator.enabled = false;
        if (!system)
            return;
        system.OnControlsReversed.RemoveListener(NotifyReversed);
        system.OnControlsRestored.RemoveListener(NotifyRestored);
    }

    void OnDisable()
    {
        bool wasFired = fired;
        ResetZone();
        fired = wasFired;
    }
}
