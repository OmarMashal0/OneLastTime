using OneLastTime.Systems;
using UnityEngine;

public class CeilingDust : MonoBehaviour
{
    [SerializeField] private ParticleSystem Dust;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.tag == "Player")
        {
            if (Dust)
            {
                Dust.Play();
                AudioManager.Play(Sfx.DebrisFall);
            }
            GetComponent<Collider2D>().enabled = false;
        }
    }
}
