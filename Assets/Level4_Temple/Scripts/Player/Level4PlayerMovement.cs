using UnityEngine;

// Temple sequences keep their existing references; shared Ryu owns movement.
[RequireComponent(typeof(PlayerMovement))]
public class Level4PlayerMovement : MonoBehaviour
{
    private PlayerMovement movement;
    private PlayerMovement Shared => movement != null ? movement : (movement = GetComponent<PlayerMovement>());
    public bool canMove { get => Shared.canMove; set => Shared.canMove = value; }
    public bool controlsInverted { get => Shared.controlsInverted; set => Shared.controlsInverted = value; }
    private void OnEnable() => Shared.enabled = true;
    private void OnDisable() { if (movement != null) movement.enabled = false; }
}
