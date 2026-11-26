using UnityEngine;

[RequireComponent(typeof(Camera), typeof(CameraFollow))]
public class TempleIntroZoom : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Transform overviewCenter;
    [SerializeField] private TempleIntroTrigger torii;
    [SerializeField] private TempleIntroTrigger firstPillar;

    private Camera view;
    private CameraFollow follow;
    private Vector3 gameplayOffset;
    private float progress;
    private bool outside;

    void Awake()
    {
        view = GetComponent<Camera>();
        follow = GetComponent<CameraFollow>();
        gameplayOffset = follow.offset;
    }

    void OnEnable()
    {
        if (!player || !torii || !firstPillar) return;
        CheckPosition(player);
        progress = outside ? 1f : 0f;
        ApplyZoom();
    }

    public void CheckPosition(Rigidbody2D body)
    {
        if (!body || body != player || !torii || !firstPillar) return;
        float x = body.position.x;
        outside = x >= torii.transform.position.x && x < firstPillar.transform.position.x;
    }

    void Update()
    {
        if (!player || !torii || !firstPillar) return;
        // A dash or checkpoint teleport can cross an entire trigger between physics steps.
        CheckPosition(player);
        float duration = outside ? torii.duration : firstPillar.duration;
        progress = Mathf.MoveTowards(progress, outside ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, duration));
        ApplyZoom();
    }

    void ApplyZoom()
    {
        float blend = Mathf.SmoothStep(0f, 1f, progress);
        float size = Mathf.Lerp(firstPillar.targetSize, torii.targetSize, blend);
        if (follow.bounds != null)
        {
            Vector3 limit = follow.bounds.bounds.extents;
            size = Mathf.Min(size, Mathf.Min(limit.y, limit.x / view.aspect));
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
        if (follow) follow.offset = gameplayOffset;
        if (view && firstPillar) view.orthographicSize = firstPillar.targetSize;
    }
}
