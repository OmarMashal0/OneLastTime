using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The hallucination sequence from the mechanics flowchart:
//
//   every frame -> self-peace? -> turn off
//               -> scripted event? -> set sanity to 45
//               -> sanity below 65? auditory on | above 75? auditory off
//               -> sanity below 50? visual on  | above 60? visual off
//               -> effect intensity = (65 - sanity) / 20, clamped 0..1
//               -> feedback only when a state changed
//
// The post-processing lives on its own global Volume (built at runtime when none is
// assigned) so the shared scene profile is never edited and a flashback's Volume can
// blend on top without either system overwriting the other.
public class HallucinationSystem : MonoBehaviour
{
    [Header("Sanity")]
    [SerializeField, Range(0f, 100f)] float startingSanity = 100f;
    [SerializeField]
    bool selfPeaceOnReinaDefeat = false;
    [SerializeField, Range(0f, 100f)]
    float scriptedEventSanity = 45f;

    [Header("Thresholds (flowchart)")]
    [SerializeField, Range(0f, 100f)] float auditoryOnBelow = 65f;
    [SerializeField, Range(0f, 100f)] float auditoryOffAbove = 75f;
    [SerializeField, Range(0f, 100f)] float visualOnBelow = 50f;
    [SerializeField, Range(0f, 100f)] float visualOffAbove = 60f;

    [Header("Effect strength")]
    [SerializeField]
    float intensityStart = 65f;
    [SerializeField]
    float intensityRange = 20f;
    [SerializeField]
    float transitionDuration = 1.5f;

    [Header("Visuals (own global Volume)")]
    [SerializeField]
    Volume effectsVolume;
    [SerializeField] int volumePriority = 10;
    [SerializeField, Range(0f, 1f)] float vignetteIntensity = .45f;
    [SerializeField] Color vignetteColor = new Color(.12f, 0f, 0f, 1f);
    [SerializeField, Range(0f, 1f)] float chromaticAberration = .55f;
    [SerializeField, Range(-1f, 1f)] float lensDistortion = -.25f;
    [SerializeField] float bloomIntensity = 1.2f;

    [Header("Auditory hallucination")]
    [SerializeField] AudioSource auditorySource;
    [SerializeField] AudioClip auditoryClip;
    [SerializeField, Range(0f, 1f)] float auditoryVolume = .5f;
    [SerializeField, Min(0f)] float auditoryRepeatInterval;

    [Header("Feedback (state transitions only)")]
    [SerializeField] AudioSource feedbackSource;
    [SerializeField] AudioClip auditoryOnCue, auditoryOffCue, visualOnCue, visualOffCue;
    [SerializeField] ParticleSystem feedbackEffect;
    [SerializeField] UnityEvent OnAuditoryChanged, OnVisualChanged, OnSelfPeace;

    [Header("Ghost spawning")]
    [SerializeField] FakeEnemy ghostPrefab;
    [SerializeField] int maxAlive = 2;
    [SerializeField] float nearbyRange = 7f, minimumDistance = 3f;
    [SerializeField] float slowInterval = 10f, fastInterval = 5f;
    [SerializeField] bool avoidReversal = true;
    [SerializeField] float ghostSanityLoss = 5f, parryGain = 3f, checkpointGain = 15f;

    [Header("Ghost placement")]
    [SerializeField] bool spawnNearPlayer = true;
    [SerializeField] float spawnMinDistance = 4f;
    [SerializeField] float spawnMaxDistance = 8f;
    [SerializeField] float spawnRetryDelay = 2f;
    [SerializeField, Min(0f)] float ambientGhostDespawnDistance;

    [Header("Control reversal warning")]
    [SerializeField] GameObject warningPrefab;
    [SerializeField] Vector2 warningOffset = new Vector2(0f, .45f);
    [SerializeField]
    int warningSortingOrder = 100;

    public UnityEvent OnAuditoryStarted, OnAuditoryStopped, OnVisualStarted, OnVisualStopped;
    public UnityEvent OnFakeEnemySpawned, OnFakeEnemyHit, OnFakeEnemyDied, OnGhostHit;
    readonly List<FakeEnemy> ghosts = new List<FakeEnemy>();
    [SerializeField] Transform[] spawnMarkers;
    [SerializeField] float ghostHitFloor = 45f;
    [SerializeField] EnemyCombat[] templeGuards;
    [SerializeField] float guardSanityLoss = 5f;
    public UnityEvent OnControlReversalCue = new UnityEvent(), OnControlsReversed = new UnityEvent(), OnControlsRestored = new UnityEvent();

    [Header("Control reversal")]
    [SerializeField] bool repeatControlReversal;
    [SerializeField, Range(0f, 100f)] float reversalOnBelow = 50f;
    [SerializeField] AudioClip reversalWarningCue;
    [SerializeField] float reversalDelay = 2.5f;
    [SerializeField] float reversalDuration = 8f;
    [SerializeField] float reversalCooldown = 10f;

    [Header("Ghost timing")]
    [SerializeField] float firstSpawnDelay, spawnPauseAfterReversal;
    float spawnResumeAt;
    bool reversalCue;
    float reverseUntil;
    float nextReversalAt;
    int spawnFailures;
    Camera viewCamera;
    Rigidbody2D playerBody;
    bool warnedMarkers;
    bool reversalOwnsScreenEffect;
    ControlReversalZone[] zones;
    public bool IsControlsReversed => player && player.controlsInverted;
    public int AliveGhosts
    {
        get
        {
            int alive = 0;
            foreach (FakeEnemy ghost in ghosts)
                if (ghost && ghost.CurrentHealth > 0)
                    alive++;
            return alive;
        }
    }
    Transform[] swarmMarkers;
    int swarmCap, nextSide, groundMask, swarmSpawnCount;
    float rampDuration, swarmStart, swarmMin, swarmMax, nextWindUp;
    GameObject warningSign;
    float warningHideAt;
    Level4PlayerMovement player;
    Collider2D[] playerShapes;
    float nextSpawn, checkpointSanity, originalWeight;
    bool savedCheckpoint, playerWasActive;
    float originalPriority;
    bool originalGlobal;

    [SerializeField, Range(0f, 100f)] float sanity;
    float visualWeight;
    float auditoryWeight;
    float nextAuditoryAt;
    bool auditoryOn, visualOn, poweredDown;
    VolumeProfile runtimeProfile;

    public float Sanity => sanity;
    public bool AuditoryActive => auditoryOn;
    public bool VisualActive => visualOn;
    public bool PoweredDown => poweredDown;

    // (65 - sanity) / 20, clamped 0..1. Kept as a property so the ghost can preview it.
    public float Intensity => Mathf.Clamp01((intensityStart - sanity) / intensityRange);

    Reina reina;

    void Start()
    {
        sanity = Mathf.Clamp(startingSanity, 0f, 100f);
        if (effectsVolume)
        {
            originalWeight = effectsVolume.weight;
            originalPriority = effectsVolume.priority;
            originalGlobal = effectsVolume.isGlobal;
        }
        zones = FindObjectsOfType<ControlReversalZone>();
        if (templeGuards != null)
            foreach (EnemyCombat guard in templeGuards)
                if (guard)
                    guard.OnDied.AddListener(GuardDefeated);
        EnsureVolume();
        groundMask = LayerMask.GetMask("ground");
        viewCamera = Camera.main;
        player = FindObjectOfType<Level4PlayerMovement>();
        if (player)
        {
            playerWasActive = player.isActiveAndEnabled;
            playerShapes = player.GetComponentsInChildren<Collider2D>();
            playerBody = player.GetComponent<Rigidbody2D>();
            if (player.whatIsGround.value != 0)
                groundMask = player.whatIsGround.value;
        }
        EnsureAuditorySource();

        if (selfPeaceOnReinaDefeat)
        {
            reina = FindObjectOfType<Reina>();
            if (reina)
                reina.OnDefeated.AddListener(OnReinaDefeated);
        }
    }

    void OnDestroy()
    {
        ClearReversal();
        if (templeGuards != null)
            foreach (EnemyCombat guard in templeGuards)
                if (guard)
                    guard.OnDied.RemoveListener(GuardDefeated);
        if (reina)
            reina.OnDefeated.RemoveListener(OnReinaDefeated);
        if (runtimeProfile)
            Destroy(runtimeProfile);
    }

    void OnReinaDefeated()
    {
        SetSelfPeace(true);
    }

    void Update()
    {
        if (player)
        {
            if (playerWasActive && !player.isActiveAndEnabled)
                ResetState();
            playerWasActive = player.isActiveAndEnabled;
        }
        RemoveFinishedGhosts();
        StepWarning();
        sanity = poweredDown ? 100f : Mathf.Clamp(sanity, 0f, 100f);
        // SELF-PEACE POWER UP? -> TURN OFF SYSTEM
        if (poweredDown)
        {
            StepWeights(0f, 0f);
            return;
        }

        StepThresholds();
        if (Time.timeScale > 0f)
        {
            if (repeatControlReversal)
                StartControlReversal();
            if (visualOn)
                StepSpawns();
        }

        // SET EFFECT INTENSITY, then fade the visuals and the bed toward it.
        float intensity = Intensity;
        float screenStrength = 0f;
        if (visualOn && (!reversalOwnsScreenEffect || reversalCue || IsControlsReversed))
            screenStrength = intensity;
        StepWeights(screenStrength, auditoryOn ? intensity : 0f);
    }

    // Auditory is checked first, exactly like the flowchart. The off thresholds sit above
    // the on thresholds so sanity hovering on a value cannot flicker the state.
    void StepThresholds()
    {
        if (!auditoryOn && sanity < auditoryOnBelow)
            SetAuditory(true);
        else if (auditoryOn && sanity > auditoryOffAbove)
            SetAuditory(false);

        if (!visualOn && sanity < visualOnBelow)
            SetVisual(true);
        else if (visualOn && sanity > visualOffAbove)
            SetVisual(false);
    }

    void StepWeights(float visualTarget, float auditoryTarget)
    {
        float step = transitionDuration <= 0f ? 1f : Time.deltaTime / transitionDuration;

        visualWeight = Mathf.MoveTowards(visualWeight, visualTarget, step);
        auditoryWeight = Mathf.MoveTowards(auditoryWeight, auditoryTarget, step);

        if (effectsVolume)
            effectsVolume.weight = visualWeight;
        if (auditorySource)
        {
            auditorySource.volume = auditoryVolume * auditoryWeight;
            if (auditoryRepeatInterval > 0f && auditoryOn && !auditorySource.isPlaying &&
                Time.time >= nextAuditoryAt && Time.timeScale > 0f)
            {
                auditorySource.Play();
                nextAuditoryAt = Time.time + auditoryRepeatInterval;
            }
        }
    }

    void SetAuditory(bool on)
    {
        auditoryOn = on;
        if (on)
            nextAuditoryAt = Time.time + 0.4f;
        PlayFeedback(on ? auditoryOnCue : auditoryOffCue);
        if (on)
            OnAuditoryStarted?.Invoke();
        else
            OnAuditoryStopped?.Invoke();
        OnAuditoryChanged?.Invoke();
    }

    void SetVisual(bool on)
    {
        visualOn = on;
        if (!on)
            reversalOwnsScreenEffect = false;
        PlayFeedback(on ? visualOnCue : visualOffCue);
        if (on)
        {
            nextSpawn = Time.time + (swarmMarkers == null ? firstSpawnDelay : 0f);
            OnVisualStarted?.Invoke();
        }
        else
        {
            ClearGhosts(false);
            OnVisualStopped?.Invoke();
        }
        OnVisualChanged?.Invoke();
    }

    void PlayFeedback(AudioClip clip)
    {
        if (feedbackEffect)
            feedbackEffect.Play();
        if (feedbackSource && clip)
            feedbackSource.PlayOneShot(clip);
    }

    [ContextMenu("Test: Scripted Event (sanity 45)")]
    void TestScriptedEvent()
    {
        TriggerScriptedEvent();
    }

    [ContextMenu("Test: Sanity 30")]
    void TestLowSanity()
    {
        SetSanity(30f);
    }

    [ContextMenu("Test: Sanity 85")]
    void TestHighSanity()
    {
        SetSanity(85f);
    }

    [ContextMenu("Test: Toggle Self Peace")]
    void TestSelfPeace()
    {
        SetSelfPeace(!poweredDown);
    }

    // Scripted story event: SET SANITY TO 45. Thresholds react on the next frame.
    public void TriggerScriptedEvent()
    {
        reversalOwnsScreenEffect = false;
        SetSanity(scriptedEventSanity);
    }

    public void SetSanity(float value)
    {
        if (!poweredDown)
            sanity = Mathf.Clamp(value, 0f, 100f);
    }

    public void AddSanity(float delta)
    {
        SetSanity(sanity + delta);
    }

    // Called when the self-healing power-up is earned (after Reina). Turning it on fades
    // everything out and leaves the system idle until it is switched back off.
    public void SetSelfPeace(bool on)
    {
        if (poweredDown == on)
            return;

        poweredDown = on;
        if (!on)
            return;

        ClearReversal();
        sanity = 100f;
        if (auditoryOn)
            SetAuditory(false);
        if (visualOn)
            SetVisual(false);
        OnSelfPeace?.Invoke();
    }

    public void LockAtFull() { SetSelfPeace(true); }
    public void PerfectParry() { AddSanity(parryGain); }

    public void CheckpointReached()
    {
        AddSanity(checkpointGain);
        checkpointSanity = sanity;
        savedCheckpoint = true;
    }

    public void ReduceSanityFromGhostHit()
    {
        if (sanity > ghostHitFloor)
            SetSanity(Mathf.Max(ghostHitFloor, sanity - ghostSanityLoss));
    }

    void GhostHitPlayer(int damage)
    {
        ReduceSanityFromGhostHit();
        OnGhostHit?.Invoke();
    }

    public bool BeginReversalWarning()
    {
        if (poweredDown || !warningPrefab)
            return false;

        if (!warningSign)
        {
            warningSign = Instantiate(warningPrefab);
            warningSign.name = warningPrefab.name + " (Control Reversal)";
            foreach (SpriteRenderer shape in warningSign.GetComponentsInChildren<SpriteRenderer>())
                shape.sortingOrder = warningSortingOrder;
        }
        else
        {
            // Already up: replay it from the first frame instead of stacking a second sign.
            foreach (Animator animator in warningSign.GetComponentsInChildren<Animator>())
                animator.Play(0, 0, 0f);
        }
        warningHideAt = Time.time + reversalDelay;
        StepWarning();
        return true;
    }

    public void EndReversalWarning()
    {
        if (!warningSign)
        {
            warningSign = null;
            return;
        }
        Destroy(warningSign);
        warningSign = null;
    }

    void StepWarning()
    {
        if (!warningSign)
            return;
        if (poweredDown || Time.time >= warningHideAt)
        {
            EndReversalWarning();
            return;
        }
        if (!player)
        {
            EndReversalWarning();
            return;
        }

        // Sit just above Ryu's highest collider so the sign reads over his head.
        Vector2 feet = player.transform.position;
        float top = feet.y;
        foreach (Collider2D shape in playerShapes)
            if (shape && shape.enabled && !shape.isTrigger)
                top = Mathf.Max(top, shape.bounds.max.y);
        if (top <= feet.y + .01f)
            top = feet.y + 2.4f;
        warningSign.transform.position = new Vector3(feet.x, top, 0f) + (Vector3)warningOffset;
    }

    void RemoveFinishedGhosts()
    {
        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            FakeEnemy ghost = ghosts[i];
            bool distantAmbientGhost = swarmMarkers == null && ambientGhostDespawnDistance > 0f && player && ghost &&
                Vector2.Distance(ghost.transform.position, player.transform.position) > ambientGhostDespawnDistance;
            if (ghost && ghost.gameObject.activeSelf && !distantAmbientGhost)
                continue;
            if (ghost)
                Destroy(ghost.gameObject);
            ghosts.RemoveAt(i);
        }
    }

    void StepSpawns()
    {
        if (!ghostPrefab || !player || !player.isActiveAndEnabled || Time.time < nextSpawn || Time.time < spawnResumeAt)
            return;
        int cap = Intensity < 0.5f ? 1 : Mathf.Clamp(maxAlive, 1, 3);
        if (swarmMarkers != null)
        {
            int ramp = 1 + Mathf.FloorToInt((Time.time - swarmStart) * (swarmCap - 1) / rampDuration);
            cap = ramp < swarmCap ? ramp : swarmCap;
        }
        if (ghosts.Count >= cap || (avoidReversal && (reversalCue || IsControlsReversed)))
            return;
        if (swarmMarkers != null)
        {
            nextSpawn = Time.time + 0.25f;
            TrySwarmSpawn();
            return;
        }
        if (!spawnNearPlayer)
        {
            // Old marker behaviour, kept exactly as it was.
            nextSpawn = Time.time + 0.25f;
            TrySpawn();
            return;
        }
        TrySpawnNearPlayer();
    }

    // PART 2: place the ghost on the player's own platform, inside the camera view.
    void TrySpawnNearPlayer()
    {
        Vector2 feet = player.transform.position;
        foreach (var shape in playerShapes)
            if (shape && shape.enabled && !shape.isTrigger)
                feet.y = Mathf.Min(feet.y, shape.bounds.min.y);

        int facing = player.transform.localScale.x < 0f ? -1 : 1;
        if (playerBody && Mathf.Abs(playerBody.velocity.x) > .1f)
            facing = playerBody.velocity.x < 0f ? -1 : 1;
        if (TrySpawnOnSide(feet, facing) || TrySpawnOnSide(feet, -facing))
        {
            spawnFailures = 0;
            nextSpawn = Time.time + Mathf.Lerp(slowInterval, fastInterval, Intensity);
            return;
        }
        spawnFailures++;
        if (spawnFailures == 10)
            Debug.LogWarning("No clear spot beside the player for a ghost; retrying every " + spawnRetryDelay + " s.", this);
        nextSpawn = Time.time + Mathf.Max(.1f, spawnRetryDelay);
    }

    bool TrySpawnOnSide(Vector2 feet, int side)
    {
        if (!SideRange(feet, side, out float lo, out float hi))
            return false;
        for (int i = 0; i < 6; i++)
        {
            float x = Random.Range(lo, hi);
            if (!GroundAt(feet, x, out float ground))
                continue;
            if (!SameSurface(feet, x))
                continue;
            if (!SpotClear(new Vector2(x, ground + .04f)))
                continue;
            SpawnGhost(new Vector2(x, ground + .04f)).FaceTowards(player.transform.position.x);
            return true;
        }
        return false;
    }

    // The horizontal band for one side, pulled inside the camera view with a one unit margin.
    bool SideRange(Vector2 feet, int side, out float lo, out float hi)
    {
        lo = feet.x + side * spawnMinDistance;
        hi = feet.x + side * spawnMaxDistance;
        if (lo > hi)
        {
            float swap = lo;
            lo = hi;
            hi = swap;
        }
        ViewEdges(out float left, out float right);
        if (right - left > 1f)
        {
            if (lo < left + 1f)
                lo = left + 1f;
            if (hi > right - 1f)
                hi = right - 1f;
        }
        return hi - lo > .1f;
    }

    void ViewEdges(out float left, out float right)
    {
        if (!viewCamera)
            viewCamera = Camera.main;
        if (!viewCamera)
        {
            left = -999f;
            right = 999f;
            return;
        }
        left = viewCamera.ViewportToWorldPoint(new Vector3(0f, .5f, 0f)).x;
        right = viewCamera.ViewportToWorldPoint(new Vector3(1f, .5f, 0f)).x;
        if (left > right)
        {
            float swap = left;
            left = right;
            right = swap;
        }
    }

    // Drops a ray from three units over the player's feet; the hit must be flat and level with him.
    bool GroundAt(Vector2 feet, float x, out float ground)
    {
        ground = feet.y;
        RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, feet.y + 3f), Vector2.down, 8f, groundMask);
        if (!hit.collider || hit.collider.isTrigger || hit.normal.y < .7f)
            return false;
        if (Mathf.Abs(hit.point.y - feet.y) > 1.5f)
            return false;
        if (hit.rigidbody && !hit.rigidbody.isKinematic)
            return false;
        ground = hit.point.y;
        return true;
    }

    // Four samples between the two points: a pit, a gap or a step breaks the chain.
    bool SameSurface(Vector2 feet, float x)
    {
        for (int i = 1; i <= 4; i++)
            if (!GroundAt(feet, Mathf.Lerp(feet.x, x, i / 5f), out float ground))
                return false;
        return true;
    }

    void TrySpawn()
    {
        bool hasMarker = false;
        if (spawnMarkers != null && spawnMarkers.Length > 0)
        {
            int start = Random.Range(0, spawnMarkers.Length);
            for (int i = 0; i < spawnMarkers.Length; i++)
            {
                Transform point = spawnMarkers[(start + i) % spawnMarkers.Length];
                if (!point)
                    continue;
                hasMarker = true;
                if (Vector2.Distance(player.transform.position, point.position) > nearbyRange)
                    continue;
                if (Mathf.Abs(point.position.x - player.transform.position.x) < minimumDistance || !SpawnAt(point.position))
                    continue;
                nextSpawn = Time.time + Mathf.Lerp(slowInterval, fastInterval, Intensity);
                return;
            }
        }
        if (!hasMarker && !warnedMarkers)
        {
            warnedMarkers = true;
            Debug.LogWarning("Assign at least one ambient ghost spawn marker on the HallucinationSystem for this scene.", this);
        }
    }

    void GuardDefeated()
    {
        AddSanity(-guardSanityLoss);
    }

    public bool StartControlReversal()
    {
        if (!isActiveAndEnabled || poweredDown || sanity >= reversalOnBelow || reversalCue ||
            IsControlsReversed || !player || !player.isActiveAndEnabled)
            return false;
        if (Time.time < nextReversalAt)
            return false;
        reversalCue = true;
        reversalOwnsScreenEffect = true;
        warningHideAt = Time.time + reversalDelay;
        BeginReversalWarning();
        if (reversalWarningCue)
            PlayFeedback(reversalWarningCue);
        OnControlReversalCue?.Invoke();
        return true;
    }

    void LateUpdate()
    {
        if (Time.timeScale == 0 || !player || !player.isActiveAndEnabled)
            return;
        if (reversalCue && Time.time >= warningHideAt)
        {
            reversalCue = false;
            player.controlsInverted = true;
            reverseUntil = Time.time + reversalDuration;
            OnControlsReversed?.Invoke();
        }
        else if (IsControlsReversed && Time.time >= reverseUntil)
        {
            spawnResumeAt = Time.time + spawnPauseAfterReversal;
            nextReversalAt = Time.time + Mathf.Max(0f, reversalCooldown);
            RestoreControls();
        }
    }

    void RestoreControls()
    {
        EndReversalWarning();
        reversalOwnsScreenEffect = false;
        if (!IsControlsReversed)
            return;
        player.controlsInverted = false;
        OnControlsRestored?.Invoke();
    }

    void ClearReversal()
    {
        if (zones != null)
            foreach (ControlReversalZone zone in zones)
                if (zone)
                    zone.ResetZone();
        reversalCue = false;
        reverseUntil = spawnResumeAt = nextReversalAt = 0f;
        RestoreControls();
    }

    public void BeginSwarm(Transform[] markers, int cap, float duration, float shortest, float longest)
    {
        swarmMarkers = markers;
        swarmCap = Mathf.Clamp(cap, 1, 4);
        swarmStart = nextSpawn = nextWindUp = Time.time;
        rampDuration = Mathf.Max(.1f, duration / 3f);
        swarmMin = Mathf.Max(1.5f, shortest);
        swarmMax = Mathf.Max(swarmMin, longest);
        nextSide = Random.value < .5f ? -1 : 1;
        swarmSpawnCount = 0;
    }

    public bool CanStartWindUp()
    {
        if (swarmMarkers == null)
            return true;
        if (Time.time < nextWindUp)
            return false;
        nextWindUp = Time.time + .5f;
        return true;
    }

    void TrySwarmSpawn()
    {
        foreach (FakeEnemy ghost in ghosts)
            if (ghost && Vector2.Distance(ghost.transform.position, player.transform.position) < 2f)
                return;

        if (!SpawnOnSide(nextSide) && !SpawnOnSide(-nextSide))
            return;
        swarmSpawnCount++;
        if (swarmSpawnCount < swarmCap)
            nextSpawn = swarmStart + rampDuration * swarmSpawnCount / (swarmCap - 1);
        else
            nextSpawn = Time.time + Random.Range(swarmMin, swarmMax);
    }

    bool SpawnOnSide(int side)
    {
        int start = Random.Range(0, swarmMarkers.Length);
        for (int i = 0; i < swarmMarkers.Length; i++)
        {
            Transform marker = swarmMarkers[(start + i) % swarmMarkers.Length];
            if (!marker || (marker.position.x - player.transform.position.x) * side < minimumDistance)
                continue;
            if (SpawnAt(marker.position))
            {
                nextSide = -side;
                return true;
            }
        }
        return false;
    }

    bool SpawnAt(Vector2 position)
    {
        RaycastHit2D floor = Physics2D.Raycast(position + Vector2.up, Vector2.down, 9f, groundMask);
        if (!floor.collider || floor.collider.isTrigger || floor.normal.y < .7f)
            return false;
        position.y = floor.point.y + .04f;
        if (!SpotClear(position))
            return false;
        SpawnGhost(position);
        return true;
    }

    FakeEnemy SpawnGhost(Vector2 position)
    {
        FakeEnemy ghost = Instantiate(ghostPrefab, position, Quaternion.identity, transform);
        ghosts.Add(ghost);
        ghost.OnGhostHit.AddListener(GhostHitPlayer);
        ghost.OnFakeEnemyHit.AddListener(ReportGhostHit);
        ghost.OnFakeEnemyDied.AddListener(ReportGhostDeath);
        OnFakeEnemySpawned?.Invoke();
        return ghost;
    }

    bool SpotClear(Vector2 position)
    {
        // The prefab's body is 1.8 wide and 3.5 tall, with its pivot at the feet.
        Vector2 center = position + Vector2.up * 1.81f;
        if (Physics2D.OverlapBox(center, new Vector2(1.85f, 3.5f), 0f, groundMask))
            return false;
        Bounds body = new Bounds(center, new Vector3(1.85f, 3.5f, 1f));
        foreach (Collider2D shape in playerShapes)
            if (shape && shape.enabled && !shape.isTrigger && body.Intersects(shape.bounds))
                return false;
        foreach (FakeEnemy ghost in ghosts)
            if (ghost && Vector2.Distance(ghost.transform.position, position) < 2f)
                return false;
        return true;
    }

    void ReportGhostHit() { OnFakeEnemyHit?.Invoke(); }
    void ReportGhostDeath()
    {
        if (swarmMarkers != null)
            nextSpawn = Mathf.Max(nextSpawn, Time.time + 1.5f);
        OnFakeEnemyDied?.Invoke();
    }

    void ClearGhosts(bool immediately)
    {
        foreach (FakeEnemy ghost in ghosts)
        {
            if (!ghost)
                continue;
            if (!immediately)
                ghost.Dissolve();
            else
            {
                ghost.gameObject.SetActive(false);
                Destroy(ghost.gameObject);
            }
        }
        if (immediately)
            ghosts.Clear();
    }

    public void ResetState()
    {
        swarmMarkers = null;
        FlashbackTriggered flashback = FindObjectOfType<FlashbackTriggered>();
        if (flashback)
            flashback.ResetState();
        ClearReversal();
        EndReversalWarning();
        ClearGhosts(true);
        spawnFailures = 0;
        poweredDown = false;
        sanity = savedCheckpoint ? checkpointSanity : startingSanity;
        if (visualOn)
            SetVisual(false);
        if (auditoryOn)
            SetAuditory(false);
        visualWeight = auditoryWeight = 0f;
        if (effectsVolume)
            effectsVolume.weight = 0f;
        if (auditorySource)
            auditorySource.volume = 0f;
    }

    public void EndFlashback()
    {
        swarmMarkers = null;
        ClearGhosts(false);
        TriggerScriptedEvent();
        nextSpawn = Time.time + fastInterval;
        StepThresholds();
    }

    void OnEnable()
    {
        if (!effectsVolume)
            return;
        effectsVolume.isGlobal = true;
        effectsVolume.priority = volumePriority;
        if (runtimeProfile)
            effectsVolume.sharedProfile = runtimeProfile;
        effectsVolume.weight = 0f;
    }

    void OnDisable()
    {
        ResetState();
        if (!effectsVolume)
            return;
        if (runtimeProfile)
            effectsVolume.sharedProfile = null;
        effectsVolume.weight = originalWeight;
        effectsVolume.priority = originalPriority;
        effectsVolume.isGlobal = originalGlobal;
    }

    void EnsureAuditorySource()
    {
        if (auditorySource || !auditoryClip)
            return;

        auditorySource = gameObject.AddComponent<AudioSource>();
        auditorySource.clip = auditoryClip;
        auditorySource.loop = auditoryRepeatInterval <= 0f;
        auditorySource.playOnAwake = false;
        auditorySource.spatialBlend = 0f;
        auditorySource.volume = 0f;
        if (auditorySource.loop)
            auditorySource.Play();
    }

    void EnsureVolume()
    {
        if (!effectsVolume)
        {
            GameObject host = new GameObject("Hallucination Volume");
            host.transform.SetParent(transform, false);
            effectsVolume = host.AddComponent<Volume>();
        }

        // A global volume only has to outrank the scene's base volume; the fade is the weight.
        // This is what makes the hallucination look win over the room's Lens Distortion/Bloom.
        effectsVolume.isGlobal = true;
        effectsVolume.priority = volumePriority;

        // A profile authored in the Volume's Inspector is used as-is: the system only fades
        // its weight, so it never edits a shared asset at runtime.
        if (effectsVolume.sharedProfile)
            return;

        // No profile yet: build one from the settings below and hand it to that volume, so
        // the values shown in this Inspector are the look that actually gets applied.
        BuildProfile();
    }

    void BuildProfile()
    {
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Hallucination Runtime Profile";

        Vignette vignette = profile.Add<Vignette>(true);
        vignette.intensity.value = vignetteIntensity;
        vignette.smoothness.value = .6f;
        vignette.color.value = vignetteColor;

        ChromaticAberration aberration = profile.Add<ChromaticAberration>(true);
        aberration.intensity.value = chromaticAberration;

        LensDistortion lens = profile.Add<LensDistortion>(true);
        lens.intensity.value = lensDistortion;

        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.value = bloomIntensity;
        bloom.threshold.value = .9f;
        bloom.scatter.value = .6f;

        effectsVolume.sharedProfile = profile;
        runtimeProfile = profile;
    }
}

#if UNITY_EDITOR
[UnityEditor.CustomEditor(typeof(HallucinationSystem))]
class HallucinationSystemInspector : UnityEditor.Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (!Application.isPlaying)
            return;
        HallucinationSystem system = (HallucinationSystem)target;
        using (new UnityEditor.EditorGUI.DisabledScope(true))
        {
            UnityEditor.EditorGUILayout.Toggle("Auditory active", system.AuditoryActive);
            UnityEditor.EditorGUILayout.Toggle("Visual active", system.VisualActive);
            UnityEditor.EditorGUILayout.IntField("Living ghosts", system.AliveGhosts);
        }
    }

    public override bool RequiresConstantRepaint() => Application.isPlaying;
}
#endif
