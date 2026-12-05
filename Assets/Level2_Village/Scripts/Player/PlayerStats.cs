using UnityEngine;

public sealed class PlayerStats : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxHealth = 4;
    [SerializeField] private int health;

    public float Fraction => (float)health / maxHealth;
    public void Restore() => health = maxHealth;

    private void Awake() => health = maxHealth;

    public bool TakeDamage()
    {
        health = Mathf.Max(0, health - 1);
        return health == 0;
    }
}
