using Level3Bamboo;
using UnityEngine;

[RequireComponent(typeof(Camera))]
public class TempleIntroZoom : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Transform overviewCenter;
    [SerializeField] private TempleIntroTrigger torii;
    [SerializeField] private TempleIntroTrigger firstPillar;

    [SerializeField] private CanvasGroup titleGroup;

    private CameraFollow2D follow;
    private float progress;
    private enum Phase { Waiting, Overview, Returning, Finished }
    private Phase phase;

    void Awake()
    {
        follow = GetComponent<CameraFollow2D>();
    }

    void OnEnable()
    {
        if (phase == Phase.Finished || !follow || !player || !torii || !firstPillar)
            return;
        CheckPosition(player);
        ApplyZoom();
    }

    public void CheckPosition(Rigidbody2D body)
    {
        if (!body || body != player || !torii || !firstPillar)
            return;
        float x = body.position.x;
        bool inside = x >= torii.transform.position.x && x < firstPillar.transform.position.x;
        if (phase == Phase.Waiting && inside)
            phase = Phase.Overview;
        else if (phase == Phase.Overview && !inside)
            phase = Phase.Returning;
    }

    void Update()
    {
        if (phase == Phase.Finished || !follow || !player || !torii || !firstPillar)
            return;
        // A dash or checkpoint teleport can cross an entire trigger between physics steps.
        CheckPosition(player);
        if (phase == Phase.Waiting)
            return;
        bool overview = phase == Phase.Overview;
        float duration = overview ? torii.duration : firstPillar.duration;
        progress = Mathf.MoveTowards(progress, overview ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, duration));
        ApplyZoom();
        if (phase == Phase.Returning && progress == 0f)
        {
            phase = Phase.Finished;
            enabled = false;
        }
    }

    void ApplyZoom()
    {
        float blend = Mathf.SmoothStep(0f, 1f, progress);
        follow.OverviewZoom = Mathf.Lerp(firstPillar.targetSize, torii.targetSize, blend);
        follow.OverviewCenter = overviewCenter;
        follow.OverviewBlend = blend;
        if (titleGroup)
            titleGroup.alpha = blend;
    }

    void OnDisable()
    {
        if (titleGroup)
            titleGroup.alpha = 0f;

        if (!follow)
            return;

        follow.OverviewZoom = null;
        follow.OverviewCenter = null;
        follow.OverviewBlend = 0f;
    }
}
