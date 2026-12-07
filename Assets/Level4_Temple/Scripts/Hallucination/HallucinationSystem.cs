using System.Collections.Generic;
using OneLastTime.Player;
using OneLastTime.Systems;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class HallucinationSystem : MonoBehaviour
{
    enum Reversal { Ready, Warning, Reversed }

    [Header("Sanity")]
    [SerializeField] float startingSanity = 60f, scriptedEventSanity = 45f;
    [SerializeField] float auditoryOnBelow = 65f, auditoryOffAbove = 75f;
    [SerializeField] float visualOnBelow = 50f, visualOffAbove = 60f;
    [SerializeField] float intensityStart = 65f, intensityRange = 20f, transitionDuration = .7f;
    [SerializeField] float ghostHitFloor = 45f, ghostSanityLoss = 5f;
    [SerializeField] float parryGain = 3f, checkpointGain = 15f, guardSanityLoss = 5f;
    [SerializeField] EnemyCombat[] templeGuards;
    [SerializeField] bool selfPeaceOnReinaDefeat;

    [Header("Effects")]
    [SerializeField] Volume effectsVolume;
    [SerializeField] int volumePriority = 10;
    [SerializeField] float vignetteIntensity = .241f, chromaticAberration = .48f;
    [SerializeField] float lensDistortion = -.382f, bloomIntensity = 1.18f;
    [SerializeField] Color vignetteColor = new Color(.12f, 0f, 0f, 1f);
    [SerializeField] AudioClip auditoryClip, auditoryOnCue, auditoryOffCue, visualOnCue, visualOffCue;
    [SerializeField] float auditoryVolume = .5f, auditoryRepeatInterval = 13f;
    [SerializeField] ParticleSystem feedbackEffect;

    [Header("Control reversal")]
    [SerializeField] bool repeatControlReversal;
    [SerializeField] float reversalOnBelow = 50f, reversalDelay = 2.5f;
    [SerializeField] float reversalDuration = 10f, reversalCooldown = 14f;
    [SerializeField] AudioClip reversalWarningCue, reversedCue, backToNormalCue;
    [SerializeField] GameObject warningPrefab;
    [SerializeField] Vector2 warningOffset = new Vector2(0f, .65f);
    [SerializeField] int warningSortingOrder = 100;

    [Header("Ghosts")]
    [SerializeField] FakeEnemy ghostPrefab;
    [SerializeField] int maxAlive = 2;
    [SerializeField] float slowInterval = 10f, fastInterval = 5f, firstSpawnDelay;
    [SerializeField] float spawnPauseAfterReversal = 1.5f, spawnRetryDelay = 2f;
    [SerializeField] float spawnMinDistance = 4f, spawnMaxDistance = 8f;
    [SerializeField] float ambientGhostDespawnDistance = 20f;
    [SerializeField] bool avoidReversal = true;

    [SerializeField] UnityEvent OnAuditoryChanged, OnVisualChanged, OnSelfPeace;
    public UnityEvent OnAuditoryStarted, OnAuditoryStopped, OnVisualStarted, OnVisualStopped;
    public UnityEvent OnFakeEnemySpawned, OnFakeEnemyHit, OnFakeEnemyDied, OnGhostHit;
    public UnityEvent OnControlReversalCue = new UnityEvent();
    public UnityEvent OnControlsReversed = new UnityEvent(), OnControlsRestored = new UnityEvent();

    readonly List<FakeEnemy> ghosts = new List<FakeEnemy>();
    PlayerMovement player;
    PlayerHealth health;
    Collider2D body;
    Camera viewCamera;
    Reina reina;
    bool flashbackCompleted;
    float AmbientSpawnInterval => flashbackCompleted ? slowInterval : Mathf.Lerp(slowInterval, fastInterval, Intensity);
    VolumeProfile runtimeProfile;
    GameObject warning;
    Reversal reversal;
    // Peak offsets measured from the assigned WAV files.
    const float ReversedPeak = .697642f, RestoredPeak = .768367f;
    float reversalAt, nextVoice, nextSpawn, nextWindUp;
    bool reversalSoundPlayed;
    float checkpointSanity;
    bool savedCheckpoint, playerUnavailable, started;
    int groundMask;
    Transform[] swarmMarkers;
    int swarmCap;
    float swarmShortest, swarmLongest;

    public PlayerMovement Ryu => player;
    [field: SerializeField] public float Sanity { get; private set; }
    public bool AuditoryActive { get; private set; }
    public bool VisualActive { get; private set; }
    public bool PoweredDown { get; private set; }
    public bool IsControlsReversed => reversal == Reversal.Reversed;
    public float Intensity => intensityRange > 0f ? Mathf.Clamp01((intensityStart - Sanity) / intensityRange) : 0f;

    void Awake()
    {
        player = FindObjectOfType<PlayerMovement>();
        if (Ryu)
        {
            body = Ryu.GetComponent<Collider2D>();
            health = Ryu.GetComponent<PlayerHealth>();
            groundMask = player.whatIsGround.value;
        }
        if (groundMask == 0)
            groundMask = LayerMask.GetMask("ground", "Ground");
    }

    void Start()
    {
        started = true;
        Sanity = Mathf.Clamp(startingSanity, 0f, 100f);
        viewCamera = Camera.main;
        SetUpEffects();
        if (templeGuards != null)
            foreach (EnemyCombat guard in templeGuards)
                if (guard)
                    guard.OnDied.AddListener(GuardDefeated);
        reina = FindObjectOfType<Reina>();
        if (selfPeaceOnReinaDefeat && reina)
            reina.OnDefeated.AddListener(LockAtFull);
    }

    void Update()
    {
        if (!Ryu || !Ryu.isActiveAndEnabled || (health && health.IsDead))
        {
            if (!playerUnavailable)
            {
                ResetState();
                if (effectsVolume)
                    effectsVolume.weight = 0f;
            }
            playerUnavailable = true;
            return;
        }

        playerUnavailable = false;
        if (!PoweredDown)
        {
            SetAuditory(AuditoryActive ? Sanity <= auditoryOffAbove : Sanity < auditoryOnBelow);
            SetVisual(VisualActive ? Sanity <= visualOffAbove : Sanity < visualOnBelow);
            StepReversal();
            if (reina && (reina.IsIntroPlaying || reina.IsPhaseTransition || reina.IsPhaseTwo))
            {
                if (ghosts.Count > 0)
                    ClearGhosts();
                nextSpawn = Time.time + AmbientSpawnInterval;
            }
            else if ((VisualActive || swarmMarkers != null) && !FlashbackDialogueActive)
                StepGhosts();
        }
        StepEffects();
    }

    void SetAuditory(bool active)
    {
        if (AuditoryActive == active)
            return;
        AuditoryActive = active;
        nextVoice = Time.time + .4f;
        PlayFeedback(active ? auditoryOnCue : auditoryOffCue);
        (active ? OnAuditoryStarted : OnAuditoryStopped)?.Invoke();
        OnAuditoryChanged?.Invoke();
    }

    void SetVisual(bool active)
    {
        if (VisualActive == active)
            return;
        VisualActive = active;
        nextSpawn = Time.time + (swarmMarkers != null ? 0f : flashbackCompleted ? slowInterval : firstSpawnDelay);
        if (!active)
            ClearGhosts();
        PlayFeedback(active ? visualOnCue : visualOffCue);
        (active ? OnVisualStarted : OnVisualStopped)?.Invoke();
        OnVisualChanged?.Invoke();
    }

    void StepEffects()
    {
        float step = transitionDuration > 0f ? Time.deltaTime / transitionDuration : 1f;
        if (effectsVolume)
            effectsVolume.weight = Mathf.MoveTowards(effectsVolume.weight, IsControlsReversed ? Intensity : 0f, step);
        if (!FlashbackDialogueActive && AuditoryActive && auditoryClip && Time.time >= nextVoice)
        {
            AudioManager.Play(auditoryClip, auditoryVolume * Intensity);
            nextVoice = Time.time + auditoryRepeatInterval;
        }
    }

    public bool StartControlReversal()
    {
        if (!isActiveAndEnabled || PoweredDown || !Ryu || !Ryu.isActiveAndEnabled ||
            (health && health.IsDead) || Sanity >= reversalOnBelow ||
            reversal != Reversal.Ready || Time.time < reversalAt)
            return false;

        reversal = Reversal.Warning;
        reversalAt = Time.time + (reversedCue ? Mathf.Max(reversalDelay, ReversedPeak) : reversalDelay);
        reversalSoundPlayed = false;
        if (warningPrefab)
        {
            warning = Instantiate(warningPrefab, transform);
            foreach (var sprite in warning.GetComponentsInChildren<SpriteRenderer>())
                sprite.sortingOrder = warningSortingOrder;
        }
        PlayFeedback(reversalWarningCue);
        OnControlReversalCue.Invoke();
        return true;
    }

    void StepReversal()
    {
        if (reversal == Reversal.Warning && Sanity >= reversalOnBelow)
            StopReversal(false);

        if (reversal == Reversal.Warning && warning)
        {
            Vector3 top = Ryu.transform.position;
            top.y = body ? body.bounds.max.y : top.y;
            warning.transform.position = top + (Vector3)warningOffset;
        }

        AudioClip cue = reversal == Reversal.Warning ? reversedCue : backToNormalCue;
        float peak = reversal == Reversal.Warning ? ReversedPeak : RestoredPeak;
        if (reversal != Reversal.Ready && !reversalSoundPlayed && cue && Time.time >= reversalAt - peak)
        {
            AudioManager.Play(cue);
            reversalSoundPlayed = true;
            reversalAt = Time.time + peak;
        }

        if (Time.time < reversalAt)
            return;
        if (reversal == Reversal.Warning)
        {
            EndReversalWarning();
            SetControls(true);
            reversal = Reversal.Reversed;
            reversalAt = Time.time + reversalDuration;
            reversalSoundPlayed = false;
            OnControlsReversed.Invoke();
        }
        else if (reversal == Reversal.Reversed)
        {
            StopReversal(true);
            nextSpawn = Mathf.Max(nextSpawn, Time.time + spawnPauseAfterReversal);
        }
        else if (repeatControlReversal)
            StartControlReversal();
    }

    void SetControls(bool reversed)
    {
        if (player)
            player.controlsInverted = reversed;
    }

    void StopReversal(bool completed)
    {
        bool wasReversed = IsControlsReversed;
        EndReversalWarning();
        SetControls(false);
        reversal = Reversal.Ready;
        reversalAt = completed ? Time.time + reversalCooldown : 0f;
        if (!wasReversed)
            return;
        OnControlsRestored.Invoke();
    }

    public void EndReversalWarning()
    {
        if (warning)
            Destroy(warning);
        warning = null;
    }

    public bool FlashbackDialogueActive { get; private set; }

    public void SetFlashbackDialogue(bool active)
    {
        FlashbackDialogueActive = active;
        if (active)
            ClearGhosts();
    }

    void StepGhosts()
    {
        bool swarm = swarmMarkers != null;
        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            FakeEnemy ghost = ghosts[i];
            if (ghost && ghost.gameObject.activeSelf && (swarm || ambientGhostDespawnDistance <= 0f ||
                Vector2.Distance(ghost.transform.position, Ryu.transform.position) <= ambientGhostDespawnDistance))
                continue;
            if (ghost)
                Destroy(ghost.gameObject);
            ghosts.RemoveAt(i);
        }

        if (!ghostPrefab || Time.time < nextSpawn || ghosts.Count >= (swarm ? swarmCap : maxAlive) ||
            (!swarm && avoidReversal && reversal != Reversal.Ready))
            return;

        bool spawned = swarm ? SpawnAtMarker() : SpawnNearRyu();
        nextSpawn = Time.time + (spawned
            ? swarm ? Random.Range(swarmShortest, swarmLongest) : AmbientSpawnInterval
            : spawnRetryDelay);
    }

    bool SpawnNearRyu()
    {
        Vector2 feet = body ? new Vector2(body.bounds.center.x, body.bounds.min.y) : (Vector2)Ryu.transform.position;
        for (int i = 0; i < 12; i++)
        {
            float distance = Random.Range(spawnMinDistance, spawnMaxDistance);
            float x = feet.x + (i % 2 == 0 ? distance : -distance);
            if (viewCamera)
            {
                float viewportX = viewCamera.WorldToViewportPoint(new Vector3(x, feet.y, 0f)).x;
                if (viewportX < .06f || viewportX > .94f)
                    continue;
            }
            if (SpawnOnGround(new Vector2(x, feet.y), true))
                return true;
        }
        return false;
    }

    bool SpawnAtMarker()
    {
        int start = Random.Range(0, swarmMarkers.Length);
        for (int i = 0; i < swarmMarkers.Length; i++)
        {
            Transform point = swarmMarkers[(start + i) % swarmMarkers.Length];
            if (point && Mathf.Abs(point.position.x - Ryu.transform.position.x) >= spawnMinDistance &&
                SpawnOnGround(point.position, false))
                return true;
        }
        return false;
    }

    bool SpawnOnGround(Vector2 point, bool checkHeight)
    {
        RaycastHit2D floor = Physics2D.Raycast(point + Vector2.up * 2f, Vector2.down, 7f, groundMask);
        if (!floor.collider || floor.collider.isTrigger || floor.normal.y < .7f ||
            (floor.rigidbody && floor.rigidbody.bodyType == RigidbodyType2D.Dynamic) ||
            (checkHeight && Mathf.Abs(floor.point.y - point.y) > 1.5f))
            return false;

        Vector2 position = floor.point + Vector2.up * .04f;
        if (Physics2D.OverlapBox(position + Vector2.up * 1.81f, new Vector2(1.85f, 3.5f), 0f, groundMask))
            return false;
        foreach (FakeEnemy ghost in ghosts)
            if (ghost && Vector2.Distance(ghost.transform.position, position) < 2f)
                return false;

        FakeEnemy enemy = Instantiate(ghostPrefab, position, Quaternion.identity, transform);
        enemy.RelentlessChase = swarmMarkers != null;
        ghosts.Add(enemy);
        enemy.FaceTowards(Ryu.transform.position.x);
        enemy.OnGhostHit.AddListener(GhostHitPlayer);
        enemy.OnFakeEnemyHit.AddListener(() => OnFakeEnemyHit?.Invoke());
        enemy.OnFakeEnemyDied.AddListener(() => OnFakeEnemyDied?.Invoke());
        OnFakeEnemySpawned?.Invoke();
        return true;
    }

    public void BeginSwarm(Transform[] markers, int cap, float shortest, float longest)
    {
        swarmMarkers = markers != null && markers.Length > 0 ? markers : null;
        swarmCap = cap;
        swarmShortest = shortest;
        swarmLongest = longest;
        nextSpawn = nextWindUp = Time.time;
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

    public void EndFlashback()
    {
        swarmMarkers = null;
        ClearGhosts();
        TriggerScriptedEvent();
        flashbackCompleted = true;
        nextSpawn = Time.time + AmbientSpawnInterval;
    }

    void ClearGhosts()
    {
        foreach (FakeEnemy ghost in ghosts)
            if (ghost)
                ghost.Dissolve();
        ghosts.Clear();
    }

    public void TriggerScriptedEvent() => SetSanity(scriptedEventSanity);
    public void AddSanity(float amount) => SetSanity(Sanity + amount);
    public void PerfectParry() => AddSanity(parryGain);
    void GuardDefeated() => AddSanity(-guardSanityLoss);

    public void SetSanity(float value)
    {
        if (!PoweredDown)
            Sanity = Mathf.Clamp(value, 0f, 100f);
    }

    public void CheckpointReached()
    {
        AddSanity(checkpointGain);
        checkpointSanity = Sanity;
        savedCheckpoint = true;
    }

    public void ReduceSanityFromGhostHit()
    {
        if (Sanity > ghostHitFloor)
            SetSanity(Mathf.Max(ghostHitFloor, Sanity - ghostSanityLoss));
    }

    void GhostHitPlayer(int damage)
    {
        ReduceSanityFromGhostHit();
        OnGhostHit?.Invoke();
    }

    public void LockAtFull() => SetSelfPeace(true);

    public void SetSelfPeace(bool active)
    {
        if (PoweredDown == active)
            return;
        PoweredDown = active;
        if (!active)
            return;

        Sanity = 100f;
        StopReversal(false);
        SetAuditory(false);
        SetVisual(false);
        if (effectsVolume)
            effectsVolume.weight = 0f;
        ClearGhosts();
        OnSelfPeace?.Invoke();
    }

    public void ResetState()
    {
        if (!started)
            return;

        swarmMarkers = null;
        StopReversal(false);
        SetAuditory(false);
        SetVisual(false);
        ClearGhosts();
        FindObjectOfType<FlashbackTriggered>()?.ResetState();
        flashbackCompleted = false;
        Sanity = PoweredDown ? 100f : savedCheckpoint ? checkpointSanity : startingSanity;
    }

    void PlayFeedback(AudioClip clip)
    {
        if (feedbackEffect)
            feedbackEffect.Play();
        AudioManager.Play(clip);
    }

    void SetUpEffects()
    {
        if (!effectsVolume)
            effectsVolume = gameObject.AddComponent<Volume>();
        effectsVolume.isGlobal = true;
        effectsVolume.priority = volumePriority;
        effectsVolume.weight = 0f;
        if (effectsVolume.sharedProfile)
            return;

        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        var vignette = runtimeProfile.Add<Vignette>(true);
        vignette.intensity.value = vignetteIntensity;
        vignette.smoothness.value = .6f;
        vignette.color.value = vignetteColor;
        runtimeProfile.Add<ChromaticAberration>(true).intensity.value = chromaticAberration;
        runtimeProfile.Add<LensDistortion>(true).intensity.value = lensDistortion;
        runtimeProfile.Add<Bloom>(true).intensity.value = bloomIntensity;
        effectsVolume.sharedProfile = runtimeProfile;
    }

    void OnDisable()
    {
        StopReversal(false);
        ClearGhosts();
        if (effectsVolume)
            effectsVolume.weight = 0f;
        AuditoryActive = VisualActive = false;
    }

    void OnDestroy()
    {
        if (templeGuards != null)
            foreach (EnemyCombat guard in templeGuards)
                if (guard)
                    guard.OnDied.RemoveListener(GuardDefeated);
        if (reina)
            reina.OnDefeated.RemoveListener(LockAtFull);
        if (runtimeProfile)
            Destroy(runtimeProfile);
    }
}
