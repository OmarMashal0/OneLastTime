using OneLastTime.Systems;
using UnityEngine;
using UnityEngine.Events;

public class FlashbackTriggered : MonoBehaviour
{
    [SerializeField] GameObject FlashbackEnv;
    [SerializeField] GameObject currentBackground;
    [SerializeField] float flashbackDuration = 15f;
    [SerializeField] GameObject skipButton;
    [SerializeField] FlashbackEffects flashbackEffects;
    [SerializeField] float warningDuration = .75f;
    [SerializeField] AudioClip transitionCue;
    [SerializeField] AudioClip flashbackMusic, postFlashbackMusic;
    [SerializeField] float entryThoughtDelay = 1.5f;
    public UnityEvent OnFlashbackStarted, OnFlashbackEnded;

    [SerializeField] string endThought = "These enemies... can't really kill me, can they?";
    [SerializeField] AudioClip endVoice;
    [SerializeField] AudioClip[] entryVoices;
    [SerializeField]
    float endThoughtDelay = 1.1f;
    [SerializeField] string[] entryThoughts =
    {
        "What am I doing here?",
        "Am I hallucinating? The war ended decades ago..."
    };
    RyuDialoguePanel dialogue;
    PlayerMovement player;
    bool movementWasEnabled, combatWasLocked;
    int thoughtIndex;
    float advanceAfter;
    AudioSource dialogueVoice;
    [Header("Scene C ghost swarm")]
    [SerializeField] Transform[] spawnMarkers;
    [SerializeField] int flashbackMaxAlive = 3;
    [SerializeField] float flashbackSpawnIntervalMin = 3f;
    [SerializeField] float flashbackSpawnIntervalMax = 4f;

    bool sawVision;
    bool thoughtPending;
    bool showingEndThought;
    float thoughtAt;

    enum Phase { Armed, Warning, Arriving, Thinking, Playing, Fading, Done }
    Phase phase;
    BoxCollider2D zone;
    HallucinationSystem system;
    Vector2 previous;
    float until;
    double enterAtDspTime;
    bool oldFlashback, oldBackground, ready;

    void Start()
    {
        dialogue = FindObjectOfType<RyuDialoguePanel>();
        zone = GetComponent<BoxCollider2D>();
        system = FindObjectOfType<HallucinationSystem>();
        player = system ? system.Ryu : null;
        if (!zone || !zone.isTrigger || !player || !system || !FlashbackEnv || !currentBackground)
        {
            Debug.LogWarning("Flashback needs its trigger, two backgrounds, player and hallucination system.", this);
            enabled = false;
            return;
        }
        dialogueVoice = gameObject.AddComponent<AudioSource>();
        dialogueVoice.playOnAwake = false;
        if (!flashbackEffects)
            flashbackEffects = gameObject.AddComponent<FlashbackEffects>();
        oldFlashback = FlashbackEnv.activeSelf;
        oldBackground = currentBackground.activeSelf;
        previous = player.transform.position;
        ready = true;
        if (flashbackMusic && AudioManager.Instance)
            AudioManager.Instance.StopMusic();
    }

    void Update()
    {
        if (Time.timeScale == 0 || !player)
            return;
        Vector2 position = player.transform.position;
        bool inside = zone.OverlapPoint(position);
        if (phase == Phase.Armed && player.isActiveAndEnabled && !system.PoweredDown && (inside || CrossedZone(position)))
            StartWarning();
        else if (phase == Phase.Warning || phase == Phase.Arriving || phase == Phase.Thinking || phase == Phase.Playing)
            StepSequence();
        else if (phase == Phase.Fading && flashbackEffects.Weight <= 0f)
        {
            Finish();
            if (AudioManager.Instance)
                AudioManager.Instance.PlayMusicOnce(postFlashbackMusic);
            // Ryu catches his breath before the thought lands, instead of talking over the swap back.
            thoughtPending = sawVision;
            thoughtAt = Time.time + Mathf.Max(0f, endThoughtDelay);
        }
        else if (thoughtPending && Time.time >= thoughtAt)
        {
            thoughtPending = false;
            if (player.isActiveAndEnabled && dialogue && !dialogue.Showing)
            {
                dialogue.Show(endThought + "\n<size=65%>Space to skip</size>", voice: endVoice, voiceSource: dialogueVoice);
                showingEndThought = true;
                thoughtAt = Time.time + (endVoice ? Mathf.Max(3f, endVoice.length) : 3f);
            }
            else
                return;
        }
        else if (phase == Phase.Done && showingEndThought && (Time.time >= thoughtAt || RyuDialoguePanel.AdvancePressed))
        {
            showingEndThought = false;
            dialogueVoice.Stop();
            dialogue.Hide();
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
        if (skipButton)
            skipButton.SetActive(true);
        system.SetFlashbackDialogue(true);
        enterAtDspTime = AudioManager.ScheduleCue(transitionCue) + warningDuration;
        flashbackEffects.SetStrength(.35f);
    }

    void StepSequence()
    {
        if (!player.isActiveAndEnabled || system.PoweredDown)
        {
            FadeOut();
            return;
        }
        if (phase == Phase.Playing)
        {
            if (Time.time >= until)
                FadeOut();
            return;
        }
        if (phase == Phase.Thinking)
        {
            if (Time.time < advanceAfter && !RyuDialoguePanel.AdvancePressed)
                return;
            if (++thoughtIndex < entryThoughts.Length)
                ShowEntryThought();
            else
                StartSwarm();
            return;
        }
        if (phase == Phase.Arriving)
        {
            if (Time.time >= until)
                StartEntryDialogue();
            return;
        }
        if (AudioSettings.dspTime < enterAtDspTime)
            return;
        sawVision = true;
        if (AudioManager.Instance)
            AudioManager.Instance.PlayMusicImmediately(flashbackMusic);
        FlashbackEnv.SetActive(true);
        currentBackground.SetActive(false);
        flashbackEffects.SetStrength(1f);
        if (dialogue && entryThoughts.Length > 0)
        {
            phase = Phase.Arriving;
            until = Time.time + entryThoughtDelay;
            return;
        }
        StartSwarm();
    }

    void StartEntryDialogue()
    {
        phase = Phase.Thinking;
        thoughtIndex = 0;
        movementWasEnabled = player.canMove;
        combatWasLocked = player.CombatActionLocked;
        player.canMove = false;
        player.CombatActionLocked = true;
        var body = player.GetComponent<Rigidbody2D>();
        if (body)
            body.velocity = new Vector2(0f, body.velocity.y);
        ShowEntryThought();
    }

    void ShowEntryThought()
    {
        AudioClip voice = entryVoices != null && thoughtIndex < entryVoices.Length ? entryVoices[thoughtIndex] : null;
        dialogueVoice.Stop();
        dialogue.Show(entryThoughts[thoughtIndex] + "\n<size=65%>Space to skip</size>", voice: voice, voiceSource: dialogueVoice);
        advanceAfter = Time.time + (voice ? voice.length : 3f);
    }

    void ReleaseDialogue()
    {
        if (phase == Phase.Warning || phase == Phase.Arriving || phase == Phase.Thinking)
            system.SetFlashbackDialogue(false);
        if (phase != Phase.Thinking)
            return;
        dialogueVoice.Stop();
        if (dialogue)
            dialogue.Hide();
        if (player)
        {
            player.canMove = movementWasEnabled;
            player.CombatActionLocked = combatWasLocked;
        }
    }

    void StartSwarm()
    {
        ReleaseDialogue();
        if (spawnMarkers != null && spawnMarkers.Length > 0)
            system.BeginSwarm(spawnMarkers, flashbackMaxAlive, flashbackSpawnIntervalMin, flashbackSpawnIntervalMax);
        system.TriggerScriptedEvent();
        flashbackEffects.SetStrength(system.Intensity);
        phase = Phase.Playing;
        until = Time.time + flashbackDuration;
        OnFlashbackStarted?.Invoke();
    }

    void FadeOut()
    {
        if (skipButton)
            skipButton.SetActive(false);
        ReleaseDialogue();
        if (phase == Phase.Playing)
            system.EndFlashback();
        phase = Phase.Fading;
        flashbackEffects.Stop();
    }

    public void SkipFlashback()
    {
        if (phase != Phase.Warning && phase != Phase.Arriving && phase != Phase.Thinking && phase != Phase.Playing)
            return;

        AudioManager.CancelScheduledCue(transitionCue);
        FadeOut();
    }

    void Finish()
    {
        phase = Phase.Done;

        // Either background may already be destroyed when the scene unloads.
        if (FlashbackEnv)
            FlashbackEnv.SetActive(oldFlashback);
        if (currentBackground)
            currentBackground.SetActive(oldBackground);
        OnFlashbackEnded?.Invoke();
    }

    public void ResetState()
    {
        if (!ready)
            return;
        var audio = AudioManager.Instance;
        if (audio && audio.CurrentMusic &&
            (audio.CurrentMusic == flashbackMusic || audio.CurrentMusic == postFlashbackMusic))
            audio.StopMusic();
        if (skipButton)
            skipButton.SetActive(false);
        ReleaseDialogue();
        if (phase == Phase.Playing && system)
            system.EndFlashback();
        if (phase == Phase.Warning || phase == Phase.Arriving || phase == Phase.Thinking || phase == Phase.Playing || phase == Phase.Fading)
            Finish();
        if (flashbackEffects)
            flashbackEffects.SnapTo(0f);
        if (showingEndThought && dialogue)
        {
            dialogueVoice.Stop();
            dialogue.Hide();
        }
        showingEndThought = false;
        sawVision = false;
        thoughtPending = false;
        phase = Phase.Armed;
        previous = player ? (Vector2)player.transform.position : Vector2.zero;
    }

    void OnDisable() { ResetState(); }
}
