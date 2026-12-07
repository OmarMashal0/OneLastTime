using System.Collections;
using UnityEngine;

// Ryu's first line after the entrance collapses behind him: once the fade from
// the previous scene has lifted, he says the only way left is forward.
public class ArrivalThought : MonoBehaviour
{
    [SerializeField] string thought = "Only way is ahead now.";
    [SerializeField] AudioClip voice;
    [SerializeField] ParticleSystem arrivalDust;
    [SerializeField] SpriteRenderer entranceDoor;
    [SerializeField]
    float delay = 1f;
    [SerializeField] float duration = 2.5f;
    PlayerMovement movement;
    bool canMove, combatLocked;

    IEnumerator Start()
    {
        movement = FindObjectOfType<PlayerMovement>();
        if (movement)
        {
            canMove = movement.canMove;
            combatLocked = movement.CombatActionLocked;
            movement.canMove = false;
            movement.CombatActionLocked = true;
            if (movement.TryGetComponent(out Rigidbody2D body))
                body.velocity = new Vector2(0f, body.velocity.y);
        }
        if (arrivalDust && entranceDoor)
            StartCoroutine(FadeDust());
        yield return new WaitForSeconds(Mathf.Max(0f, delay));
        var dialogue = FindObjectOfType<RyuDialoguePanel>();
        if (dialogue && !dialogue.Showing)
        {
            dialogue.Show(thought, voice: voice);
            yield return new WaitForSeconds(voice ? Mathf.Max(duration, voice.length) : duration);
            dialogue.Hide();
        }
        ReleaseRyu();
    }

    IEnumerator FadeDust()
    {
        var bounds = entranceDoor.bounds;
        var dust = Instantiate(arrivalDust, bounds.center, Quaternion.identity, entranceDoor.transform);
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var shape = dust.shape;
        shape.scale = new Vector3(13f, Mathf.Max(6f, bounds.size.y), 0.01f);
        var main = dust.main;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = Mathf.Max(main.maxParticles, 180);
        var emission = dust.emission;
        float fullRate = Mathf.Max(emission.rateOverTimeMultiplier * 2.5f, 40f);
        emission.rateOverTimeMultiplier = fullRate;
        dust.Play();
        const float fadeSeconds = 5f;
        for (float elapsed = 0f; elapsed < fadeSeconds; elapsed += Time.deltaTime)
        {
            emission.rateOverTimeMultiplier = fullRate * (1f - elapsed / fadeSeconds);
            yield return null;
        }
        dust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        yield return new WaitWhile(() => dust.IsAlive(true));
        Destroy(dust.gameObject);
    }

    void OnDisable() => ReleaseRyu();

    void ReleaseRyu()
    {
        if (!movement)
            return;
        var health = movement.GetComponent<OneLastTime.Player.PlayerHealth>();
        if (!health || !health.IsDead)
            movement.canMove = canMove;
        movement.CombatActionLocked = combatLocked;
        movement = null;
    }
}
