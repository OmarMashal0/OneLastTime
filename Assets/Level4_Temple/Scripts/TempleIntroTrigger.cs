using UnityEngine;


public class TempleIntroTrigger : MonoBehaviour
{
    [SerializeField] private TempleIntroZoom intro;
    [SerializeField] private ReinaStats reina;
    private bool walkTriggered;

    [Min(0.01f)] public float targetSize = 7f;
    [Min(0.01f)] public float duration = 0.8f;

    void OnTriggerEnter2D(Collider2D other)
    {
        Rigidbody2D body = other.attachedRigidbody;
        if (intro) intro.CheckPosition(body);
        if (reina && !walkTriggered && body && (body.CompareTag("Player") || other.CompareTag("Player")))
        {
            walkTriggered = true;
            reina.Invoke(nameof(ReinaStats.StartWalking), 1.5f);
        }
    }
}
