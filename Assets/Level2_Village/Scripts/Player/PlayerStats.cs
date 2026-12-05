using UnityEngine;

public sealed class PlayerStats : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxHealth = 4;
    [SerializeField] private int health;
    private VillagePlayerController movement;

    public float Fraction => (float)health / maxHealth;
    public void Restore() => health = maxHealth;

    private void Awake()
    {
        movement = GetComponent<VillagePlayerController>();
        Restore();
    }

    public bool TakeDamage()
    {
        if (movement != null && movement.IsMovementLocked) return false;

        health = Mathf.Max(0, health - 1);
        return health == 0;
    }
}
