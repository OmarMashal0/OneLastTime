using System.Collections.Generic;
using UnityEngine;

public sealed class LevelManager : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;
    private static readonly Dictionary<string, Vector2> savedPositions = new Dictionary<string, Vector2>();
    [SerializeField] private Transform currentCheckpoint;
    [SerializeField] private Transform noticeboardCheckpoint;
    private static bool returningFromNoticeboard;
    private float checkpointFootOffset;

    public static void ReturnFromNoticeboard() => returningFromNoticeboard = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        savedPositions.Clear();
        returningFromNoticeboard = false;
    }

    public void ActivateCheckpoint(Transform point, float footOffset)
    {
        currentCheckpoint = point;
        checkpointFootOffset = footOffset + 0.1f;
        savedPositions[gameObject.scene.path] = (Vector2)point.position + Vector2.up * checkpointFootOffset;
    }

    public void Respawn(Vector2 initialPosition)
    {
        if (returningFromNoticeboard && noticeboardCheckpoint != null)
        {
            returningFromNoticeboard = false;
            Collider2D hitbox = player.GetComponent<BoxCollider2D>();
            ActivateCheckpoint(noticeboardCheckpoint, player.position.y - hitbox.bounds.min.y);
        }
        if (currentCheckpoint != null)
        {
            player.position = (Vector2)currentCheckpoint.position + Vector2.up * checkpointFootOffset;
            return;
        }
        player.position = savedPositions.TryGetValue(gameObject.scene.path, out Vector2 saved) ? saved : initialPosition;
    }
}
