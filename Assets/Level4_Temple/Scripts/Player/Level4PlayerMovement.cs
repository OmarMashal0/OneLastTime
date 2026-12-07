using OneLastTime.Player;
using UnityEngine;

// Temple sequences keep their existing references; shared Ryu owns movement.
[RequireComponent(typeof(PlayerMovement))]
public class Level4PlayerMovement : MonoBehaviour
{
    private PlayerMovement movement;
    private PlayerHealth health;
    private BoxCollider2D cameraBounds;
    private PlayerMovement Shared => movement != null ? movement : (movement = GetComponent<PlayerMovement>());
    public bool canMove { get => Shared.canMove; set => Shared.canMove = value; }
    public bool controlsInverted { get => Shared.controlsInverted; set => Shared.controlsInverted = value; }
    private void OnEnable() => Shared.enabled = true;
    private void OnDisable() { if (movement != null) movement.enabled = false; }

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        if (health)
            health.Respawned += ResetEncounter;
    }

    private void OnDestroy()
    {
        if (health)
            health.Respawned -= ResetEncounter;
    }

    private void Start()
    {
        Camera camera = Camera.main;
        if (camera && camera.TryGetComponent(out Level3Bamboo.CameraFollow2D follow))
            cameraBounds = follow.bounds;
    }

    private void FixedUpdate()
    {
        if (health && !health.IsDead && cameraBounds &&
            transform.position.y < cameraBounds.bounds.min.y - 2f)
            health.TakeFatalHit(transform.position);
    }

    private void ResetEncounter()
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (Reina boss in root.GetComponentsInChildren<Reina>(true))
                boss.ResetState();
            foreach (AxeTrap axe in root.GetComponentsInChildren<AxeTrap>(true))
                axe.ResetState();
            foreach (FallingDebris debris in root.GetComponentsInChildren<FallingDebris>(true))
                debris.ResetState();
            foreach (ParticleTrigger tremor in root.GetComponentsInChildren<ParticleTrigger>(true))
                tremor.ResetState();
            foreach (CeilingDust dust in root.GetComponentsInChildren<CeilingDust>(true))
                dust.ResetState();
        }
    }
}
