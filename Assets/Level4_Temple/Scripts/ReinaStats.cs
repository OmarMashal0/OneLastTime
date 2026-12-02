using System.Threading;
using UnityEngine;

public class ReinaStats : MonoBehaviour
{
    [SerializeField] float walkSpeed = 1.5f;
    Animator anim;

    public void StartWalking()
    {
        anim = GetComponent<Animator>();
        Rigidbody2D body = GetComponent<Rigidbody2D>();
        body.velocity = Vector2.right * walkSpeed * Time.deltaTime;
        Vector3 scale = transform.localScale;
        scale.x = -Mathf.Abs(scale.x);
        transform.localScale = scale;
        anim.SetFloat("Speed", walkSpeed);
    }
}
