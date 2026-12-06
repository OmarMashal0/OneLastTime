using UnityEngine;

public abstract class VillageEnemy : MonoBehaviour
{
    public abstract void TakeHit();
    public virtual void TakeDamage(int amount) { if (amount > 0) TakeHit(); }
}
