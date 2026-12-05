using System.Collections;
using UnityEngine;

public sealed class WellRabbitSpawner : MonoBehaviour
{
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Collider2D ground;
    [SerializeField] private WellRabbit rabbitPrefab;
    [SerializeField, Min(0.1f)] private float spawnInterval = 5f;

    private Collider2D target;

    public void Begin(Collider2D player)
    {
        if (target != null) return;
        target = player;
        StartCoroutine(SpawnRabbits());
    }

    private IEnumerator SpawnRabbits()
    {
        var wait = new WaitForSeconds(spawnInterval);
        while (target != null)
        {
            yield return wait;
            if (target != null)
            {
                WellRabbit enemy = Instantiate(rabbitPrefab, spawnPoint.position, Quaternion.identity);
                enemy.transform.SetParent(transform, true);
                enemy.StartCoroutine(enemy.ChasePlayer(target, ground.bounds.max.y));
            }
        }
    }
}
