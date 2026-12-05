using UnityEngine;

public class Cam_Follow : MonoBehaviour
{
    public float followSpeed = 2f;
    public float yOffSet = 1f;
    public Transform target;

    [SerializeField, Min(1f)] private float dialogueZoom = 1.3f;
    [SerializeField] private float dialogueDrop = 0.85f;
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

        if (panElapsed < PanDuration)
        {
            panElapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, panElapsed / PanDuration);
            transform.position = Vector3.Lerp(panStart, targetPosition, blend);
            return;
        }

        if (focus != null)
        {
            transform.position = targetPosition;
            return;
        }

        transform.position = Vector3.Slerp(transform.position, targetPosition, followSpeed * Time.deltaTime);
    }
}
