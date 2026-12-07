using OneLastTime.Player;
using OneLastTime.Systems;
using UnityEngine;
using UnityEngine.Events;

// A hanging axe over one platform: it rocks as a warning, then swings once and stays parked.
public class AxeTrap : MonoBehaviour
{
    [SerializeField] float warningTime = 1f, swingDuration = .85f;
    [SerializeField] float restAngle = 120f, swingAngle = -70f;
    [SerializeField] Rigidbody2D pivot;
    [SerializeField] Collider2D blade;

    public UnityEvent OnWarning = new UnityEvent();
    public UnityEvent OnSwingStarted = new UnityEvent();
    public UnityEvent OnHitPlayer = new UnityEvent();

    float timer;
    bool triggered, hasHit;

    void Start()
    {
        ResetState();
    }

    void FixedUpdate()
    {
        UpdateSwing();
    }

    void UpdateSwing()
    {
        if (!triggered)
            return;

        timer += Time.fixedDeltaTime;
        float warn = Mathf.Max(.8f, warningTime); // Never give the player less than .8 s of warning.

        if (timer < warn)
            pivot.MoveRotation(restAngle + Mathf.Sin(timer * 8f) * 4f);
        else if (timer < warn + swingDuration)
        {
            if (!blade.enabled)
            {
                blade.enabled = true;
                AudioManager.Play(Sfx.AxeSwing);
                OnSwingStarted.Invoke();
            }
            float t = (timer - warn) / swingDuration;
            pivot.MoveRotation(restAngle + (swingAngle - restAngle) * Mathf.Sin(t * Mathf.PI));
        }
        else
        {
            blade.enabled = false;
            pivot.MoveRotation(restAngle);
        }
    }

    public void StartTrap()
    {
        if (triggered)
            return;
        triggered = true;
        hasHit = false;
        timer = 0f;
        AudioManager.Play(Sfx.AxeWindUp);
        OnWarning.Invoke();
    }

    public void ResetState()
    {
        triggered = false;
        hasHit = false;
        timer = 0f;
        blade.enabled = false;
        pivot.angularVelocity = 0f;
        pivot.rotation = restAngle;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit || !blade.enabled || other.isTrigger)
            return;
        PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
        if (!health || health.IsDead)
            return;
        hasHit = true;
        health.TakeFatalHit(other.ClosestPoint(blade.bounds.center));
        AudioManager.Play(Sfx.SwordHit);
        OnHitPlayer.Invoke();
    }
}
