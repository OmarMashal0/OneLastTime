using UnityEngine;

// A thin strip along the top of the platform. Only a real landing counts, so walking
// past the platform or jumping next to it never starts the axe.
public class AxeLandingZone : MonoBehaviour
{
    [SerializeField, Tooltip("Vertical speed at or below this counts as a landing (0 = standing still).")]
    float landingSpeed = .2f;

    AxeTrap trap;

    void Awake()
    {
        trap = FindObjectOfType<AxeTrap>();
        if (!trap)
            Debug.LogWarning("AxeLandingZone found no AxeTrap in the scene.", this);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!trap || !IsPlayer(other) || !ComingDown(other))
            return;
        trap.PlayerLanded();
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (!trap || !IsPlayer(other))
            return;
        trap.PlayerLeft();
    }

    bool IsPlayer(Collider2D other)
    {
        Rigidbody2D body = other.attachedRigidbody;
        return body != null && body.CompareTag("Player");
    }

    bool ComingDown(Collider2D other)
    {
        Rigidbody2D body = other.attachedRigidbody;
        return body != null && body.velocity.y <= landingSpeed;
    }
}
