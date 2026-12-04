using System.Collections;
using UnityEngine;

public class ParticleTrigger : MonoBehaviour
{
    [SerializeField] ParticleSystem Particle;

    [Header("Temple tremor")]
    [SerializeField] CameraShake shake;
    [SerializeField] float shakePixels, shakeSeconds;
    [SerializeField] float dustRate;
    [SerializeField] Sprite stoneChip;
    [SerializeField] int chipCount;

    [Header("Debris")]
    [SerializeField, Tooltip("Optional second system played with the dust. It is moved onto the dust emitter first, so both fall from the same spot.")]
    ParticleSystem debris;
    [SerializeField, Tooltip("Seconds after the dust starts before the debris falls.")]
    float debrisDelay = .3f;

    bool played;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (played || other.tag != "Player")
            return;
        played = true;
        GetComponent<Collider2D>().enabled = false;
        if (Particle && dustRate > 0f)
        {
            ParticleSystem.EmissionModule emission = Particle.emission;
            emission.rateOverTime = dustRate;
        }
        if (Particle)
            Particle.Play();
        if (debris)
            StartCoroutine(DropDebris());
        if (shake)
            shake.PlayTremor(shakePixels, shakeSeconds);
        if (Particle && stoneChip && chipCount > 0)
            DropChips();
    }

    IEnumerator DropDebris()
    {
        if (debrisDelay > 0f)
            yield return new WaitForSeconds(debrisDelay);
        if (!debris)
            yield break;
        if (Particle)
            debris.transform.position = Particle.transform.position;
        debris.Play();
    }

    void DropChips()
    {
        GameObject host = new GameObject("Falling ceiling chips");
        host.transform.SetParent(Particle.transform, false);
        ParticleSystem chips = host.AddComponent<ParticleSystem>();
        chips.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = chips.main;
        main.loop = false;
        main.duration = .1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        main.gravityModifier = .65f;
        main.maxParticles = chipCount;
        ParticleSystem.EmissionModule emission = chips.emission;
        emission.enabled = false;
        ParticleSystemRenderer source = Particle.GetComponent<ParticleSystemRenderer>();
        ParticleSystemRenderer renderer = chips.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = source.sharedMaterial;
        renderer.sortingLayerID = source.sortingLayerID;
        renderer.sortingOrder = source.sortingOrder + 1;
        MaterialPropertyBlock texture = new MaterialPropertyBlock();
        texture.SetTexture("_BaseMap", stoneChip.texture);
        texture.SetTexture("_MainTex", stoneChip.texture);
        renderer.SetPropertyBlock(texture);
        chips.Play();
        for (int i = 0; i < chipCount; i++)
            EmitChip(chips);
    }

    void EmitChip(ParticleSystem chips)
    {
        ParticleSystem.EmitParams chip = new ParticleSystem.EmitParams();
        chip.position = Particle.transform.position + Vector3.right * Random.Range(-1.8f, 1.8f);
        chip.velocity = new Vector3(Random.Range(-.8f, .8f), Random.Range(-2.6f, -1f));
        chip.rotation = Random.Range(-40f, 40f);
        chip.startSize = Random.Range(.18f, .46f);
        chip.startLifetime = Random.Range(.8f, 1.45f);
        chip.startColor = new Color(.84f, .75f, .78f, .88f);
        chips.Emit(chip, 1);
    }
}
