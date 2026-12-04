using UnityEngine;

public class CeilingDust : MonoBehaviour
{
    [SerializeField] private ParticleSystem Dust;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.tag == "Player")
        {
            Dust.Play();
            GetComponent<Collider2D>().enabled = false;
        }
    }
}
