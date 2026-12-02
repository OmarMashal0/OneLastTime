using UnityEngine;

public class ReinaStats : MonoBehaviour
{
    [SerializeField] float walkSpeed = 1.5f;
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
        Vector3 scale = transform.localScale;
        scale.x = -Mathf.Abs(scale.x);
        transform.localScale = scale;
        anim.SetFloat("Speed", walkSpeed);
    }
}
