using System.Collections;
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
    [SerializeField, Tooltip("The self-peace power-up is earned by beating Reina, so the system turns off when she falls.")]
    bool selfPeaceOnReinaDefeat = true;
    [SerializeField, Range(0f, 100f), Tooltip("Sanity applied by a scripted story event.")]
    float scriptedEventSanity = 45f;

    [Header("Thresholds (flowchart)")]
    [SerializeField, Range(0f, 100f)] float auditoryOnBelow = 65f;
    [SerializeField, Range(0f, 100f)] float auditoryOffAbove = 75f;
    [SerializeField, Range(0f, 100f)] float visualOnBelow = 50f;
    [SerializeField, Range(0f, 100f)] float visualOffAbove = 60f;

    [Header("Effect strength")]
    [SerializeField, Tooltip("Sanity where the effect strength reaches zero.")]
    float intensityStart = 65f;
    [SerializeField, Min(.01f), Tooltip("How many sanity points below the start value reach full strength.")]
    float intensityRange = 20f;
    [SerializeField, Min(.01f), Tooltip("Seconds for the visuals and audio to reach a new strength.")]
    float transitionDuration = 1.5f;

    [Header("Visuals (own global Volume)")]
    [SerializeField, Tooltip("Leave empty to build a runtime Volume from the settings below.")]
    Volume effectsVolume;
    [SerializeField] int volumePriority = 10;
    [SerializeField, Range(0f, 1f)] float vignetteIntensity = .45f;
    [SerializeField] Color vignetteColor = new Color(.12f, 0f, 0f, 1f);
    [SerializeField, Range(0f, 1f)] float chromaticAberration = .55f;
    [SerializeField, Range(-1f, 1f)] float lensDistortion = -.25f;
    [SerializeField, Min(0f)] float bloomIntensity = 1.2f;

    [Header("Auditory hallucination")]
    [SerializeField] AudioSource auditorySource;
    [SerializeField] AudioClip auditoryClip;
    [SerializeField, Range(0f, 1f)] float auditoryVolume = .5f;

    [Header("Feedback (state transitions only)")]
    [SerializeField] AudioSource feedbackSource;
    [SerializeField] AudioClip auditoryOnCue, auditoryOffCue, visualOnCue, visualOffCue;
    [SerializeField] ParticleSystem feedbackEffect;
    [SerializeField] UnityEvent OnAuditoryChanged, OnVisualChanged, OnSelfPeace;

    float sanity;
    float visualWeight;
    float auditoryWeight;
    float surgeWeight;
    bool auditoryOn, visualOn, poweredDown;
    bool ownsVolume;
    VolumeProfile runtimeProfile;
    Coroutine surge;

    public float Sanity => sanity;
    public bool AuditoryActive => auditoryOn;
    public bool VisualActive => visualOn;
    public bool PoweredDown => poweredDown;

    // (65 - sanity) / 20, clamped 0..1. Kept as a property so the ghost can preview it.
    public float Intensity => Mathf.Clamp01((intensityStart - sanity) / intensityRange);

    Reina reina;

    void Awake()
    {
        sanity = Mathf.Clamp(startingSanity, 0f, 100f);
        EnsureVolume();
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
        if (reina)
            reina.OnDefeated.RemoveListener(OnReinaDefeated);
        if (ownsVolume && runtimeProfile)
            Destroy(runtimeProfile);
    }

    void OnReinaDefeated()
    {
        SetSelfPeace(true);
    }

    void Update()
    {
        // SELF-PEACE POWER UP? -> TURN OFF SYSTEM
        if (poweredDown)
        {
            StepWeights(0f, 0f);
            return;
        }

        StepThresholds();

        // SET EFFECT INTENSITY, then fade the visuals and the bed toward it.
        float intensity = Intensity;
        StepWeights(visualOn ? intensity : 0f, auditoryOn ? intensity : 0f);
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
        float step = transitionDuration <= 0f ? 1f : Time.unscaledDeltaTime / transitionDuration;

        visualWeight = Mathf.MoveTowards(visualWeight, Mathf.Max(visualTarget, surgeWeight), step);
        auditoryWeight = Mathf.MoveTowards(auditoryWeight, auditoryTarget, step);

        if (effectsVolume)
            effectsVolume.weight = visualWeight;
        if (auditorySource)
            auditorySource.volume = auditoryVolume * auditoryWeight;
    }

    void SetAuditory(bool on)
    {
        auditoryOn = on;
        PlayFeedback(on ? auditoryOnCue : auditoryOffCue);
        OnAuditoryChanged?.Invoke();
    }

    void SetVisual(bool on)
    {
        visualOn = on;
        PlayFeedback(on ? visualOnCue : visualOffCue);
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
        SetSanity(scriptedEventSanity);
    }

    public void SetSanity(float value)
    {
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

        StopSurge();
        surgeWeight = 0f;
        if (auditoryOn)
            SetAuditory(false);
        if (visualOn)
            SetVisual(false);
        OnSelfPeace?.Invoke();
    }

    // A one-off push used by the ghost's control reversal gesture. The strength is layered
    // over the sanity-driven look instead of replacing it, so a state change mid-gesture
    // cannot fight the surge.
    public void Surge(float intensity, float delay, float fadeIn, float hold, float fadeOut)
    {
        if (poweredDown)
            return;

        StopSurge();
        surge = StartCoroutine(SurgeRoutine(Mathf.Clamp01(intensity), delay, fadeIn, hold, fadeOut));
    }

    // The attack ended early, or the ghost vanished: ease the surge back out now.
    public void EndSurge(float fadeOut)
    {
        if (surge == null)
            return;

        surge = null;
        StopAllCoroutines();
        surge = StartCoroutine(FadeSurge(surgeWeight, 0f, fadeOut));
    }

    public void CancelSurge()
    {
        StopSurge();
        surgeWeight = 0f;
    }

    void StopSurge()
    {
        if (surge != null)
        {
            StopAllCoroutines();
            surge = null;
        }
    }

    IEnumerator SurgeRoutine(float intensity, float delay, float fadeIn, float hold, float fadeOut)
    {
        surgeWeight = 0f;
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        yield return FadeSurge(0f, intensity, fadeIn);

        if (hold > 0f)
            yield return new WaitForSeconds(hold);

        yield return FadeSurge(surgeWeight, 0f, fadeOut);
        surge = null;
    }

    IEnumerator FadeSurge(float from, float to, float seconds)
    {
        if (seconds <= 0f)
        {
            surgeWeight = to;
            yield break;
        }

        for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
        {
            surgeWeight = Mathf.Lerp(from, to, elapsed / seconds);
            yield return null;
        }
        surgeWeight = to;
    }

    void EnsureAuditorySource()
    {
        if (auditorySource || !auditoryClip)
            return;

        auditorySource = gameObject.AddComponent<AudioSource>();
        auditorySource.clip = auditoryClip;
        auditorySource.loop = true;
        auditorySource.playOnAwake = false;
        auditorySource.spatialBlend = 0f;
        auditorySource.volume = 0f;
        auditorySource.Play();
    }

    void EnsureVolume()
    {
        if (!effectsVolume)
        {
            GameObject host = new GameObject("Hallucination Volume");
            host.transform.SetParent(transform, false);
            effectsVolume = host.AddComponent<Volume>();
            ownsVolume = true;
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
