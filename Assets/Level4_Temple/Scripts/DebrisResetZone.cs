using UnityEngine;

public class DebrisResetZone : MonoBehaviour
{
    [Header("Section hazards")]
    [SerializeField] FallingDebris[] hazards;
    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") && !(other.attachedRigidbody && other.attachedRigidbody.CompareTag("Player"))) return;
        foreach (var hazard in hazards) if (hazard) hazard.ResetState();
    }
}
