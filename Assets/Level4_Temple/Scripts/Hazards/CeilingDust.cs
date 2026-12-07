using OneLastTime.Systems;
using UnityEngine;

public class CeilingDust : MonoBehaviour
{
    [SerializeField] private ParticleSystem Dust;
    private bool played;

    public void ResetState()
    {
        if (!played)
            return;

        if (Dust)
            Dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        GetComponent<Collider2D>().enabled = true;
        played = false;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!played && other.CompareTag("Player"))
        {
            played = true;
            if (Dust)
            {
                Dust.Play();
                AudioManager.Play(Sfx.DebrisFall);
            }
            GetComponent<Collider2D>().enabled = false;
        }
    }
}
