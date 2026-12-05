using UnityEngine;

public class DebrisResetZone : MonoBehaviour
{
    [Header("Section hazards")]
    [SerializeField] FallingDebris[] hazards;

    void OnTriggerEnter2D(Collider2D other)
    {
        Rigidbody2D body = other.attachedRigidbody;
        bool playerBody = body != null && body.tag == "Player";
        if (other.tag != "Player" && !playerBody)
            return;

        foreach (FallingDebris hazard in hazards)
        {
            if (hazard != null)
                hazard.ResetState();
        }
    }
}
