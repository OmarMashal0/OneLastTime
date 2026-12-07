using UnityEngine;
using UnityEngine.Rendering;

public class CameraShake : MonoBehaviour
{
    [Header("Pixel shake")]
    [SerializeField] bool enableShake = true;
    [SerializeField] float pixelsPerUnit = 15;
    [SerializeField] float impactPixels = 2, landingPixels = 1;
    [SerializeField] float impactDuration = .2f, landingDuration = .15f;
    Camera target;
    Vector3 original;
    float end, duration, amplitude;
    float sustainedPixels;
    bool shifted;

    void OnEnable()
    {
        target = Camera.main;
        RenderPipelineManager.beginCameraRendering += BeforeRender;
        RenderPipelineManager.endCameraRendering += AfterRender;
    }
    public void Play(bool impact)
    {
        PlayTremor(impact ? impactPixels : landingPixels, impact ? impactDuration : landingDuration);
    }

    public void PlayTremor(float pixels, float seconds)
    {
        if (pixels <= 0f || seconds <= 0f)
            return;
        if (Time.time < end && pixels < amplitude * (end - Time.time) / duration)
            return;
        duration = seconds;
        amplitude = pixels;
        end = Time.time + duration;
    }

    public void Sustain(float pixels) => sustainedPixels = pixels;

    void BeforeRender(ScriptableRenderContext context, Camera cam)
    {
        if (!target)
            target = Camera.main;
        if (cam != target || !enableShake || (Time.time >= end && sustainedPixels <= 0f) || shifted)
            return;
        float t = Time.time < end ? (end - Time.time) / duration : 0f;
        float strength = Mathf.Max(sustainedPixels, amplitude * t);
        float phase = sustainedPixels > 0f ? Time.time : t;
        float dx = Mathf.Round(Mathf.Cos(phase * 23f) * strength);
        float dy = Mathf.Round(Mathf.Sin(phase * 19f) * strength);
        original = cam.transform.position;
        cam.transform.position += new Vector3(dx, dy) / pixelsPerUnit;
        shifted = true;
    }
    void AfterRender(ScriptableRenderContext context, Camera cam)
    {
        if (cam == target && shifted)
        {
            cam.transform.position = original;
            shifted = false;
        }
    }
    void OnDisable()
    {
        if (shifted && target)
            target.transform.position = original;
        shifted = false;
        RenderPipelineManager.beginCameraRendering -= BeforeRender;
        RenderPipelineManager.endCameraRendering -= AfterRender;
    }
}
