using UnityEngine;
using UnityEngine.Events;

public class FlashbackTriggered : MonoBehaviour
{
    [SerializeField] GameObject FlashbackEnv;
    [SerializeField] GameObject currentBackground;
    [SerializeField] float flashbackDuration = 6f;
    [SerializeField] FlashbackEffects flashbackEffects;
    [SerializeField] float warningDuration = .5f;
    public UnityEvent OnFlashbackStarted, OnFlashbackEnded;

    [SerializeField] string endThought = "These enemies... can't really hurt me, can they?";
    [SerializeField, Tooltip("Seconds after the flashback clears before Ryu's thought appears.")]
    float endThoughtDelay = 1.1f;
    [SerializeField] TempleSubtitles subtitles;
    [Header("Scene C ghost swarm")]
    [SerializeField, Tooltip("Ground positions available to ghosts during this flashback.")] Transform[] spawnMarkers;
    [SerializeField, Tooltip("Most ghosts alive together during this flashback.")] int flashbackMaxAlive = 3;
    [SerializeField, Tooltip("Shortest time between replacement ghosts.")] float flashbackSpawnIntervalMin = 3f;
    [SerializeField, Tooltip("Longest time between replacement ghosts.")] float flashbackSpawnIntervalMax = 4f;

    bool sawVision;
    bool thoughtPending;
    float thoughtAt;

    enum Phase { Armed, Warning, Playing, Fading, Done }
    Phase phase;
    BoxCollider2D zone;
    PlayerMovement player;
    HallucinationSystem system;
    Vector2 previous;
    float until, originalSanity;
    bool oldFlashback, oldBackground, ready;

    void Start()
    {
        zone = GetComponent<BoxCollider2D>();
        player = FindObjectOfType<PlayerMovement>();
        system = FindObjectOfType<HallucinationSystem>();
        if (!zone || !zone.isTrigger || !player || !system || !FlashbackEnv || !currentBackground)
        {
            Debug.LogWarning("Flashback needs its trigger, two backgrounds, player and hallucination system.", this);
            enabled = false;
            return;
        }
        if (!flashbackEffects)
            flashbackEffects = gameObject.AddComponent<FlashbackEffects>();
        oldFlashback = FlashbackEnv.activeSelf;
        oldBackground = currentBackground.activeSelf;
        previous = player.transform.position;
        ready = true;
    }

    void Update()
    {
        if (Time.timeScale == 0 || !player)
            return;
        Vector2 position = player.transform.position;
        bool inside = zone.OverlapPoint(position);
        if (phase == Phase.Armed && player.isActiveAndEnabled && !system.PoweredDown && (inside || CrossedZone(position)))
            StartWarning();
        else if (phase == Phase.Warning || phase == Phase.Playing)
            StepSequence(inside);
        else if (phase == Phase.Fading && flashbackEffects.Weight <= 0f)
        {
            Finish();
            // Ryu catches his breath before the thought lands, instead of talking over the swap back.
            thoughtPending = sawVision;
            thoughtAt = Time.time + Mathf.Max(0f, endThoughtDelay);
        }
        else if (thoughtPending && Time.time >= thoughtAt)
        {
            thoughtPending = false;
            if (player && player.isActiveAndEnabled && subtitles && !subtitles.Showing)
                subtitles.Show(this, endThought, 3f);
        }
        previous = position;
    }

    bool CrossedZone(Vector2 position)
    {
        Vector2 travel = position - previous;
        if (travel == Vector2.zero)
            return false;
        Vector3 origin = new Vector3(previous.x, previous.y, zone.bounds.center.z);
        float distance;
        return zone.bounds.IntersectRay(new Ray(origin, travel), out distance) && distance <= travel.magnitude;
    }

    void StartWarning()
    {
        phase = Phase.Warning;
        originalSanity = system.Sanity;
        until = Time.time + warningDuration;
        flashbackEffects.SetStrength(.35f);
        OnFlashbackStarted?.Invoke();
    }

    void StepSequence(bool inside)
    {
        if (!inside || !player.isActiveAndEnabled || system.PoweredDown)
        {
            FadeOut();
            return;
        }
        if (Time.time < until)
            return;
        if (phase == Phase.Playing)
        {
            FadeOut();
            return;
        }
        sawVision = true;
        FlashbackEnv.SetActive(true);
        currentBackground.SetActive(false);
        if (spawnMarkers != null && spawnMarkers.Length > 0)
            system.BeginSwarm(spawnMarkers, flashbackMaxAlive, flashbackDuration, flashbackSpawnIntervalMin, flashbackSpawnIntervalMax);
        system.TriggerScriptedEvent();
        flashbackEffects.SetStrength(system.Intensity);
        phase = Phase.Playing;
        until = Time.time + flashbackDuration;
    }

    void FadeOut()
    {
        if (phase == Phase.Playing)
            system.EndFlashback(originalSanity);
        phase = Phase.Fading;
        flashbackEffects.Stop();
    }

    void Finish()
    {
        FlashbackEnv.SetActive(oldFlashback);
        currentBackground.SetActive(oldBackground);
        phase = Phase.Done;
        OnFlashbackEnded?.Invoke();
    }

    public void ResetState()
    {
        if (!ready)
            return;
        if (phase == Phase.Playing)
            system.EndFlashback(originalSanity);
        if (phase == Phase.Warning || phase == Phase.Playing || phase == Phase.Fading)
            Finish();
        flashbackEffects.SnapTo(0f);
        if (subtitles)
            subtitles.Hide(this);
        sawVision = false;
        thoughtPending = false;
        phase = Phase.Armed;
        previous = player ? player.transform.position : Vector2.zero;
    }

    void OnDisable() { ResetState(); }
}
