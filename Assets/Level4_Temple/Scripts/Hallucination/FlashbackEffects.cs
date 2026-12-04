using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Fades a dedicated global Volume in for a flashback and back out when it ends.
// It only overrides white balance, colour adjustments and film grain, which the
// hallucination Volume does not touch, so the two looks compose instead of overwriting.
public class FlashbackEffects : MonoBehaviour
{
    [Header("Volume")]
    [SerializeField, Tooltip("Leave empty to build a runtime Volume from the settings below.")]
    Volume flashbackVolume;
    [SerializeField] int volumePriority = 20;

    [Header("Transition (seconds)")]
    [SerializeField] float transitionIn = .7f;
    [SerializeField] float transitionOut = .7f;

    [Header("Flashback look")]
    [SerializeField] float temperature = -45f;
    [SerializeField] float tint = 18f;
    [SerializeField] float postExposure = -.15f;
    [SerializeField] float contrast = 18f;
    [SerializeField] float saturation = -35f;
    [SerializeField] float grainIntensity = .35f;

    float weight, target;
    VolumeProfile runtimeProfile;

    public float Weight => weight;

    void Awake()
    {
        EnsureVolume();
    }

    void Update()
    {
        float duration = target > weight ? transitionIn : transitionOut;
        float step = duration <= 0f ? 1f : Time.deltaTime / duration;
        weight = Mathf.MoveTowards(weight, target, step);

        if (flashbackVolume)
            flashbackVolume.weight = weight;
    }

    [ContextMenu("Test: Play Flashback Look")]
    void TestPlay()
    {
        Play();
    }

    [ContextMenu("Test: Stop Flashback Look")]
    void TestStop()
    {
        Stop();
    }

    public void Play()
    {
        target = 1f;
    }

    public void SetStrength(float value) { target = Mathf.Clamp01(value); }

    public void Stop()
    {
        target = 0f;
    }

    public void SnapTo(float value)
    {
        weight = target = Mathf.Clamp01(value);
        if (flashbackVolume)
            flashbackVolume.weight = weight;
    }

    void EnsureVolume()
    {
        if (flashbackVolume)
            return;

        GameObject host = new GameObject("Flashback Volume");
        host.transform.SetParent(transform, false);
        flashbackVolume = host.AddComponent<Volume>();
        flashbackVolume.isGlobal = true;
        flashbackVolume.priority = volumePriority;
        flashbackVolume.weight = 0f;

        BuildProfile();
    }

    void BuildProfile()
    {
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Flashback Runtime Profile";

        WhiteBalance balance = profile.Add<WhiteBalance>(true);
        balance.temperature.value = temperature;
        balance.tint.value = tint;

        ColorAdjustments colour = profile.Add<ColorAdjustments>(true);
        colour.postExposure.value = postExposure;
        colour.contrast.value = contrast;
        colour.saturation.value = saturation;

        FilmGrain grain = profile.Add<FilmGrain>(true);
        grain.intensity.value = grainIntensity;

        flashbackVolume.sharedProfile = profile;
        runtimeProfile = profile;
    }

    void OnDisable() { SnapTo(0f); }

    void OnDestroy()
    {
        if (runtimeProfile)
            Destroy(runtimeProfile);
    }
}
