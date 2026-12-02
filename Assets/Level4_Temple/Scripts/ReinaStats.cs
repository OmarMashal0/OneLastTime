using System.Collections;
using UnityEngine;

public class ReinaStats : MonoBehaviour
{
    [SerializeField] float walkSpeed = 1.5f;
    [Tooltip("World X correction when turning from the original left-facing pose to face right.")]
    [SerializeField] float flipOffsetX;
    Rigidbody2D body;
    Animator anim;
    bool walking;

    void Start()
    {
        body = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
    }

    void FixedUpdate()
    {
        if (walking) body.velocity = new Vector2(walkSpeed, body.velocity.y);
    }

    public void StartWalking()
    {
        walking = true;
        FaceRight(true);
        anim.SetFloat("Speed", walkSpeed);
    }

    void FaceRight(bool right)
    {
        Vector3 scale = transform.localScale;
        if ((scale.x < 0) == right) return;

        RigidbodyInterpolation2D interpolation = body.interpolation;
        body.interpolation = RigidbodyInterpolation2D.None;
        Vector2 position = body.position + Vector2.right * (right ? flipOffsetX : -flipOffsetX);
        body.position = position;
        transform.position = new Vector3(position.x, position.y, transform.position.z);
        scale.x = -scale.x;
        transform.localScale = scale;
        if (interpolation != RigidbodyInterpolation2D.None)
            StartCoroutine(RestoreInterpolation(interpolation));
    }

    IEnumerator RestoreInterpolation(RigidbodyInterpolation2D interpolation)
    {
        // Let both physics samples advance past the flip before smoothing the walk again.
        WaitForFixedUpdate tick = new WaitForFixedUpdate();
        yield return tick;
        yield return tick;
        body.interpolation = interpolation;
    }
}
