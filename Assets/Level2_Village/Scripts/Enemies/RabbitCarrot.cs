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
        if (!other.CompareTag("Player")) return;
        var player = other.GetComponentInParent<VillagePlayerController>();
        if (player == null) return;
        player.HitByCarrot();
        PlayerStats stats = player.GetComponent<PlayerStats>();
        if (stats.TakeDamage())
        {
            player.Respawn();
            stats.Restore();
        }
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
