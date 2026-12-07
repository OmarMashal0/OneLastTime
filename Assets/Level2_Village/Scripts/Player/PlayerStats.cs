using UnityEngine;
using OneLastTime.Player;

// Village HUD compatibility: health and upgrades belong to the shared player.
[RequireComponent(typeof(PlayerHealth))]
public sealed class PlayerStats : MonoBehaviour
{
    private PlayerHealth health;
    private PlayerHealth Health => health != null ? health : (health = GetComponent<PlayerHealth>());
    public float Fraction => (float)Health.CurrentHealth / Health.MaxHealth;
    public void Restore() => Health.RestorePlayer();
    public bool TakeDamage()
    {
        Health.TakeCombatHit(25, transform.position, null);
        return Health.IsDead;
    }
}
