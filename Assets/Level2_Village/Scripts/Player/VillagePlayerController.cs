using UnityEngine;
using OneLastTime.Player;

// Keeps village dialogue, checkpoints and enemies connected to the shared Ryu.
[RequireComponent(typeof(PlayerMovement), typeof(PlayerHealth))]
public class VillagePlayerController : MonoBehaviour
{
    [SerializeField] private LevelManager levelManager;
    private PlayerMovement movement;
    private PlayerHealth health;
    private Rigidbody2D body;
    private Vector2 initialSpawn;
    public float Facing => Mathf.Sign(transform.lossyScale.x);
    public bool IsMovementLocked => movement != null && !movement.canMove;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<PlayerHealth>();
        body = GetComponent<Rigidbody2D>();
        initialSpawn = body.position;
        var attack = GetComponent<PlayerAttack>();
        if (attack != null) attack.UnlockAttacks();
        var parry = GetComponent<PlayerParry>();
        if (parry != null) parry.KatanaAvailable = true;
        health.RespawnRequested += Respawn;
    }
    private void Start() => Respawn();
    private void OnDestroy() { if (health != null) health.RespawnRequested -= Respawn; }
    private void OnEnable() { var shared = GetComponent<PlayerMovement>(); if (shared != null) shared.enabled = true; }
    private void OnDisable() { if (movement != null) movement.enabled = false; }
    public void Respawn()
    {
        if (levelManager != null) levelManager.Respawn(initialSpawn);
        else body.position = initialSpawn;
        body.velocity = Vector2.zero;
        body.angularVelocity = 0f;
        health.RestorePlayer();
    }
    public void SetMovementLocked(bool locked)
    {
        movement.canMove = !locked && !health.IsDead;
        if (locked)
        {
            body.velocity = Vector2.zero; body.angularVelocity = 0f;
            var attack = GetComponent<PlayerAttack>(); if (attack != null) attack.CancelAttack();
        }
    }
    public void HitByCarrot()
    {
        var sprite = GetComponent<SpriteRenderer>();
        if (sprite != null) OneLastTime.Effects.ActionFeedback.HitFlash(sprite, 0.15f);
    }
}
