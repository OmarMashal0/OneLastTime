using UnityEngine;

[RequireComponent(typeof(Camera), typeof(Level4CameraFollow))]
public class TempleIntroZoom : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Transform overviewCenter;
    [SerializeField] private TempleIntroTrigger torii;
    [SerializeField] private TempleIntroTrigger firstPillar;

    private Camera view;
    private Level4CameraFollow follow;
    private Vector3 gameplayOffset;
    private float progress;
    private enum Phase { Waiting, Overview, Returning, Finished }
    private Phase phase;

    void Awake()
    {
        view = GetComponent<Camera>();
        follow = GetComponent<Level4CameraFollow>();
        gameplayOffset = follow.offset;
    }

    void OnEnable()
    {
        if (phase == Phase.Finished || !player || !torii || !firstPillar)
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
        if (phase == Phase.Finished || !player || !torii || !firstPillar)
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
        float size = Mathf.Lerp(firstPillar.targetSize, torii.targetSize, blend);
        if (follow.bounds != null)
        {
            Vector3 limit = follow.bounds.bounds.extents;
            float fit = limit.y < limit.x / view.aspect ? limit.y : limit.x / view.aspect;
            if (fit < size)
                size = fit;
        }
        view.orthographicSize = size;
        if (overviewCenter && follow.target)
        {
            Vector3 offset = overviewCenter.position - follow.target.position;
            offset.z = gameplayOffset.z;
            follow.offset = Vector3.Lerp(gameplayOffset, offset, blend);
        }
    }

    void OnDisable()
    {
        if (follow)
            follow.offset = gameplayOffset;
        if (view && firstPillar)
            view.orthographicSize = firstPillar.targetSize;
    }
}
