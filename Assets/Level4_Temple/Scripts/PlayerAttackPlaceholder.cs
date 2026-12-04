using System.Collections.Generic;
using UnityEngine;

public class PlayerAttackPlaceholder : MonoBehaviour
{
    [Header("Temporary Fire1 swing")]
    [SerializeField, Tooltip("Seconds between swing starts.")] float cooldown = .4f;
    [SerializeField, Tooltip("Seconds the swing is active.")] float duration = .14f;
    [SerializeField, Tooltip("Health removed per swing.")] float damage = 1;

    PlayerMovement movement;
    Rigidbody2D body;
    BoxCollider2D swing;
    readonly HashSet<EnemyCombat> hits = new HashSet<EnemyCombat>();
    float swingEndsAt;
    float nextSwingAt;
    int attackID;
    bool locked;

    void Awake()
    {
        movement = GetComponentInParent<PlayerMovement>();
        body = GetComponentInParent<Rigidbody2D>();
        swing = GetComponent<BoxCollider2D>();
        if (!movement || !swing || !body)
        {
            Debug.LogWarning("Temporary swing needs Ryu's movement, body and a trigger box.", this);
            enabled = false;
            return;
        }
        swing.enabled = false;
    }

    void Update()
    {
        if (Time.timeScale == 0) return;
        if (locked && (Time.time >= swingEndsAt || !movement.isActiveAndEnabled)) EndSwing();
        if (!movement.isActiveAndEnabled || !movement.canMove || Time.time < nextSwingAt) return;
        if (Input.GetButtonDown("Fire1")) StartSwing();
    }

    void StartSwing()
    {
        hits.Clear();
        attackID = DamageInfo.NewAttackID();
        swingEndsAt = Time.time + duration;
        nextSwingAt = Time.time + cooldown;
        locked = true;
        movement.canMove = false;
        body.velocity = new Vector2(0, body.velocity.y);
        swing.enabled = true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!locked || !other.isTrigger || other.attachedRigidbody == body) return;
        FakeEnemy ghost = other.GetComponentInParent<FakeEnemy>();
        if (ghost && ghost.IsHurtbox(other))
        {
            ghost.TakeDamage(new DamageInfo { amount = damage, sourcePosition = body.position, attackID = attackID });
            return;
        }
        EnemyCombat enemy = other.GetComponentInParent<EnemyCombat>();
        if (!enemy || !enemy.IsHurtbox(other) || hits.Contains(enemy)) return;
        hits.Add(enemy);
        enemy.TakeDamage(new DamageInfo { amount = damage, sourcePosition = body.position, attackID = attackID });
    }

    void EndSwing()
    {
        if (swing) swing.enabled = false;
        if (locked && movement) movement.canMove = true;
        locked = false;
    }

    void OnDisable()
    {
        EndSwing();
    }
}
