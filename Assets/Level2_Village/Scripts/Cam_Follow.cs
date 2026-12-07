using UnityEngine;

public class Cam_Follow : MonoBehaviour
{
    public float followSpeed = 2f;
    public float yOffSet = 1f;
    public Transform target;

    [SerializeField, Min(1f)] private float dialogueZoom = 1.3f;
    [SerializeField] private float dialogueDrop = 0.85f;
    [SerializeField] private Collider2D villageGround;
    private bool hasFollowed;
    private Camera lens;
    private float normalSize;
    private float normalFov;
    private float framing;
    private bool speaking;

    private void Awake()
    {
        lens = GetComponent<Camera>();
        normalSize = lens.orthographicSize;
        normalFov = lens.fieldOfView;
    }

    public void FrameDialogue(bool active) => speaking = active;

    private const float PanDuration = 0.85f;
    private Transform focus;
    private Vector3 panStart;
    private float panElapsed = PanDuration;

    public void SetFocus(Transform destination)
    {
        focus = destination;
        panStart = transform.position;
        panElapsed = 0f;
    }

    // Runs after the character has moved for this frame.
    void LateUpdate()
    {
        Vector3 targetPosition = focus != null
            ? new Vector3(focus.position.x, focus.position.y, -10f)
            : new Vector3(target.position.x, target.position.y + yOffSet, -10f);

        if (speaking || framing > 0f)
        {
            framing = Mathf.MoveTowards(framing, speaking ? 1f : 0f, Time.unscaledDeltaTime * 2.8f);
            float ease = Mathf.SmoothStep(0f, 1f, framing);
            float zoom = Mathf.Lerp(1f, dialogueZoom, ease);
            if (lens.orthographic) lens.orthographicSize = normalSize / zoom;
            else lens.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(normalFov * 0.5f * Mathf.Deg2Rad) / zoom);
            targetPosition.y -= dialogueDrop * ease;
        }

        if (!hasFollowed && focus == null)
        {
            if (target.TryGetComponent(out Rigidbody2D body))
                targetPosition = new Vector3(body.position.x, body.position.y + yOffSet, -10f);
            transform.position = KeepAboveUnderground(targetPosition);
        }
        hasFollowed = true;
        targetPosition = KeepAboveUnderground(targetPosition);

        if (panElapsed < PanDuration)
        {
            panElapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, panElapsed / PanDuration);
            transform.position = KeepAboveUnderground(Vector3.Lerp(panStart, targetPosition, blend));
            return;
        }

        if (focus != null)
        {
            transform.position = targetPosition;
            return;
        }

        transform.position = KeepAboveUnderground(
            Vector3.Lerp(transform.position, targetPosition, followSpeed * Time.deltaTime));
    }

    private Vector3 KeepAboveUnderground(Vector3 position)
    {
        if (villageGround == null) return position;

        float depth = Mathf.Abs(villageGround.transform.position.z - position.z);
        float halfHeight = lens.orthographic ? lens.orthographicSize :
            depth * Mathf.Tan(lens.fieldOfView * 0.5f * Mathf.Deg2Rad);
        position.y = Mathf.Max(position.y, villageGround.bounds.max.y - 1.1f + halfHeight);
        return position;
    }
}
