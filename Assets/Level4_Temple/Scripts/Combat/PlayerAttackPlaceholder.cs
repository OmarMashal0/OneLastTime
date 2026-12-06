using OneLastTime.Systems;
using System.Collections.Generic;
using UnityEngine;

// PLACEHOLDER: delete this object and script when the real attack exists.
public class PlayerAttackPlaceholder : MonoBehaviour
{
    [Header("Temporary Fire1 swing")]
    [SerializeField] float cooldown = .4f;
    [SerializeField] float duration = .3f;
    [SerializeField] float activeTime = .1f;
    [SerializeField] float damage = 1;

    Level4PlayerMovement movement;
    Rigidbody2D body;
    BoxCollider2D swing;
    readonly HashSet<EnemyCombat> hits = new HashSet<EnemyCombat>();
    float swingEndsAt;
    float nextSwingAt;
    int attackID;
    bool locked;

    void Start()
    {
        movement = GetComponentInParent<Level4PlayerMovement>();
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
        if (Time.timeScale == 0 || !movement.isActiveAndEnabled)
        {
            EndSwing();
            return;
        }
        if (locked && (Time.time >= swingEndsAt || !movement.isActiveAndEnabled))
            EndSwing();
        if (locked)
        {
            float remaining = swingEndsAt - Time.time;
            swing.enabled = Mathf.Abs(remaining - duration / 2f) <= activeTime / 2f;
            return;
        }
        if (!movement.canMove || Time.time < nextSwingAt)
            return;
        if (Input.GetButtonDown("Fire1"))
            StartSwing();
    }

    void StartSwing()
    {
        AudioManager.Play(Sfx.SwordSwing);
        hits.Clear();
        attackID = DamageInfo.NewAttackID();
        swingEndsAt = Time.time + duration;
        nextSwingAt = Time.time + cooldown;
        locked = true;
        movement.canMove = false;
        body.velocity = new Vector2(0, body.velocity.y);
        swing.enabled = false;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!locked || !other.isTrigger || other.attachedRigidbody == body)
            return;
        FakeEnemy ghost = other.GetComponentInParent<FakeEnemy>();
        if (ghost && ghost.IsHurtbox(other))
        {
            ghost.TakeHit(attackID);
            return;
        }
        EnemyCombat enemy = other.GetComponentInParent<EnemyCombat>();
        if (!enemy || !enemy.IsHurtbox(other) || hits.Contains(enemy))
            return;
        hits.Add(enemy);
        enemy.TakeDamage(new DamageInfo { amount = damage, sourcePosition = body.position, attackID = attackID });
    }

    void EndSwing()
    {
        if (swing)
            swing.enabled = false;
        if (locked && movement)
            movement.canMove = true;
        locked = false;
    }

    void OnDrawGizmosSelected()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (!box)
            return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(box.offset, box.size);
    }

    void OnDisable()
    {
        EndSwing();
    }
}
