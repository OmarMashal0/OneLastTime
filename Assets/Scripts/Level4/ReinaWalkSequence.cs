using UnityEngine;
using UnityEngine.Events;

[DefaultExecutionOrder(200)]
public class ReinaWalkSequence : MonoBehaviour
{
    enum Phase { Armed, Zooming, Waiting, Walking, AtLimit, Fading, Done }
    enum WalkParameterType { Float, Bool }

    [Header("Timing")]
    [SerializeField, Min(0)] float delayAfterZoomOut = 2f;
    [SerializeField, Min(0)] float walkSpeed = 1.5f;
    [SerializeField, Min(0)] float fadeOutDuration = 0.4f;
    [Header("Camera sequence")]
    [SerializeField] TempleIntroZoom zoom;
    [SerializeField] TempleIntroTrigger torii, firstPillar;
    [SerializeField] Rigidbody2D player;
    [Header("Reina")]
    [SerializeField] Transform reinaParent, reina, portableGround, walkLimit;
    [SerializeField] Animator animator;
    [SerializeField] Rigidbody2D body;
    [SerializeField] string walkParameter = "Speed";
    [SerializeField] WalkParameterType parameterType;
    [SerializeField] bool facesLeft = true;
    [Header("Events")]
    public UnityEvent OnWalkStarted, OnSequenceEnded;
    [SerializeField] bool debugLogs;

    Camera view;
    CameraFollow follow;
    SpriteRenderer sprite;
    BoxCollider2D ground;
    Vector3 start, scale;
    Color tint;
    bool simulated, groundEnabled, ready;
    float elapsed;
    Phase phase;

    void Awake()
    {
        if (zoom) { view = zoom.GetComponent<Camera>(); follow = zoom.GetComponent<CameraFollow>(); }
        if (reina) sprite = reina.GetComponent<SpriteRenderer>();
        if (portableGround) ground = portableGround.GetComponent<BoxCollider2D>();
        if (!view || !follow || !torii || !firstPillar || !player || !reinaParent || !sprite ||
            !ground || !body || !animator || !System.Array.Exists(animator.parameters, p =>
                p.name == walkParameter && p.type == (parameterType == WalkParameterType.Float ?
                    AnimatorControllerParameterType.Float : AnimatorControllerParameterType.Bool)))
        {
            Debug.LogWarning("ReinaWalkSequence needs its scene references and a matching walk parameter.", this);
            enabled = false;
            return;
        }
        start = reinaParent.position;
        scale = reina.localScale;
        tint = sprite.color;
        simulated = body.simulated;
        groundEnabled = ground.enabled;
        ready = true;
        ResetSequence();
    }

    public void ResetSequence()
    {
        if (!ready) return;
        reinaParent.gameObject.SetActive(true);
        // Carry both siblings as scenery. Their saved geometry and physics settings stay intact.
        body.velocity = Vector2.zero;
        body.angularVelocity = 0;
        body.simulated = false;
        ground.enabled = false;
        reinaParent.position = start;
        reina.localScale = scale;
        sprite.color = tint;
        animator.Rebind();
        SetWalking(false);
        animator.Update(0);
        elapsed = 0;
        phase = Phase.Armed;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (phase != Phase.Armed && other.attachedRigidbody == player) ResetSequence();
    }

    void SetWalking(bool walking)
    {
        if (parameterType == WalkParameterType.Float) animator.SetFloat(walkParameter, walking ? walkSpeed : 0);
        else animator.SetBool(walkParameter, walking);
    }

    void LateUpdate()
    {
        if (phase == Phase.Done || Time.deltaTime == 0) return;
        if (phase == Phase.Fading)
        {
            elapsed += Time.deltaTime;
            Color color = tint;
            color.a *= 1 - Mathf.SmoothStep(0, 1, elapsed / fadeOutDuration);
            sprite.color = color;
            if (elapsed >= fadeOutDuration) Finish();
            return;
        }
        bool inside = player.position.x >= torii.transform.position.x && player.position.x < firstPillar.transform.position.x;
        if (phase == Phase.Armed)
        {
            if (!inside || !zoom.isActiveAndEnabled) return;
            phase = Phase.Zooming;
        }
        // TempleIntroZoom caps both lens targets to the follow camera's bounds.
        Vector3 extents = follow.bounds ? follow.bounds.bounds.extents : Vector3.positiveInfinity;
        float cap = Mathf.Min(extents.y, extents.x / view.aspect);
        if (!inside && view.orthographicSize <= Mathf.Min(firstPillar.targetSize, cap) + 0.001f)
        {
            SetWalking(false);
            elapsed = 0;
            if (fadeOutDuration > 0 && GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(view), sprite.bounds))
                phase = Phase.Fading;
            else Finish();
            return;
        }
        if (phase != Phase.Zooming && phase != Phase.Waiting) return;
        if (!inside || view.orthographicSize < Mathf.Min(torii.targetSize, cap) - 0.001f)
        {
            phase = Phase.Zooming;
            elapsed = 0;
            return;
        }
        if (phase == Phase.Waiting) elapsed += Time.deltaTime;
        phase = Phase.Waiting;
        if (elapsed < delayAfterZoomOut) return;
        if (facesLeft) reina.localScale = new Vector3(-scale.x, scale.y, scale.z);
        SetWalking(true);
        phase = Phase.Walking;
        if (debugLogs) Debug.Log("Reina started walking.", this);
        OnWalkStarted?.Invoke();
    }

    void FixedUpdate()
    {
        if (phase != Phase.Walking) return;
        float remaining = walkLimit ? Mathf.Max(0, walkLimit.position.x - reina.position.x) : float.PositiveInfinity;
        float step = walkSpeed * Time.fixedDeltaTime;
        reinaParent.position += Vector3.right * Mathf.Min(step, remaining);
        if (step < remaining) return;
        SetWalking(false);
        phase = Phase.AtLimit;
    }

    void Finish()
    {
        phase = Phase.Done;
        reinaParent.gameObject.SetActive(false);
        reinaParent.position = start;
        reina.localScale = scale;
        sprite.color = tint;
        ground.enabled = groundEnabled;
        body.simulated = simulated;
        if (debugLogs) Debug.Log("Reina sequence ended.", this);
        OnSequenceEnded?.Invoke();
    }
}
