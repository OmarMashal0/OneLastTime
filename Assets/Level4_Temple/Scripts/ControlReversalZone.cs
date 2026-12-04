using UnityEngine;
using UnityEngine.Events;

public class ControlReversalZone : MonoBehaviour
{
    [SerializeField] Animator cueAnimator;
    [SerializeField] AnimationClip cueClip;
    [SerializeField] float cueDuration = 1.5f;
    public UnityEvent OnCueStarted, OnReversed, OnRestored;

    BoxCollider2D zone;
    PlayerMovement player;
    HallucinationSystem system;
    Vector2 previous;
    bool inside;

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
        if (!player || !system || !system.isActiveAndEnabled || system.PoweredDown || !player.isActiveAndEnabled)
        {
            ResetZone();
            return;
        }
        if (Time.timeScale == 0f)
            return;
        Vector2 position = player.transform.position;
        bool occupied = zone.OverlapPoint(position);
        if (!inside && (occupied || Crossed(position)))
            EnterZone();
        if (inside && !occupied)
            ResetZone();
        previous = position;
    }

    bool Crossed(Vector2 position)
    {
        Vector2 travel = position - previous;
        if (travel == Vector2.zero) return false;
        Vector3 origin = new Vector3(previous.x, previous.y, zone.bounds.center.z);
        return zone.bounds.IntersectRay(new Ray(origin, travel), out float distance) && distance <= travel.magnitude;
    }

    void EnterZone()
    {
        inside = true;
        system.BeginZoneCue(cueClip ? cueClip.length : cueDuration);
        if (system.IsControlsReversed) return;
        if (cueAnimator && cueClip)
        {
            cueAnimator.enabled = true;
            cueAnimator.Play(cueClip.name, 0, 0f);
        }
        OnCueStarted?.Invoke();
        system.OnControlsReversed.AddListener(NotifyReversed);
    }

    void NotifyReversed()
    {
        OnReversed?.Invoke();
    }

    public void ResetZone()
    {
        if (player) previous = player.transform.position;
        if (!inside) return;
        inside = false;
        if (cueAnimator && cueClip) cueAnimator.enabled = false;
        if (!system) return;
        system.OnControlsReversed.RemoveListener(NotifyReversed);
        if (system.IsControlsReversed) OnRestored?.Invoke();
        system.StopControlReversal();
    }

    void OnDisable()
    {
        ResetZone();
    }
}
