using UnityEngine;

public interface ILevel4Damageable
{
    void TakeDamage(DamageInfo info);
}

public struct DamageInfo
{
    public float amount;
    public Component attacker;
    public Vector2 sourcePosition;
    public int attackID;
    public bool staggers;

    static int nextID;
    public static int NewAttackID() => ++nextID;
}
