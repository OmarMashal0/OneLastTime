using UnityEngine;

public sealed class FallZone : MonoBehaviour
{
    private void OnTriggerStay2D(Collider2D other)
    {
        Rigidbody2D body = other.attachedRigidbody;
        if (body == null || body.position.y >= transform.position.y) return;
        if (body.TryGetComponent(out VillagePlayerController player) && player.isActiveAndEnabled)
            player.GetComponent<OneLastTime.Player.PlayerHealth>().TakeFatalHit(body.position);
    }
}
