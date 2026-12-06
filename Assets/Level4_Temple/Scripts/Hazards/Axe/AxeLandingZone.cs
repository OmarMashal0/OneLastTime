using UnityEngine;

// Thin strip on top of the platform: only a real landing starts the axe.
public class AxeLandingZone : MonoBehaviour
{
    AxeTrap trap;

    void Start()
    {
        trap = FindObjectOfType<AxeTrap>();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.tag == "Player" && other.attachedRigidbody.velocity.y <= .2f)
            trap.StartTrap();
    }
}
