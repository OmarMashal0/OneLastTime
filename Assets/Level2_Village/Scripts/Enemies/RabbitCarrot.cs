using UnityEngine;

public sealed class RabbitCarrot : MonoBehaviour
{
    public void Launch(Vector2 aim)
    {
        GetComponent<Rigidbody2D>().velocity = aim.normalized * 8f;
        Destroy(gameObject, 6f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.isTrigger && (other.gameObject.layer == LayerMask.NameToLayer("Ground") ||
            other.gameObject.layer == LayerMask.NameToLayer("ground")))
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        if (!other.CompareTag("Player")) return;
        var player = other.GetComponentInParent<VillagePlayerController>();
        if (player == null) return;
        player.HitByCarrot();
        var health = player.GetComponent<OneLastTime.Player.PlayerHealth>();
        if (health != null) health.TakeCombatHit(5, transform.position, this);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
