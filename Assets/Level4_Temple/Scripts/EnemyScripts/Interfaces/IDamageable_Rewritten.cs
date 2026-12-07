using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public interface IDamageable_Rewritten
{
    void Damage(float damageAmount);

    void Die();

    float MaxHealth { get; set; }
    float CurrentHealth {  get; set; }
}
