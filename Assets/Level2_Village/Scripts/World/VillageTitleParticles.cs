using UnityEngine;

public sealed class VillageTitleParticles : MonoBehaviour
{
    [SerializeField] private ParticleSystem particles;
    [SerializeField] private int burstCount = 9999;

    public void Play()
    {
        particles.gameObject.SetActive(true);
        particles.Emit(burstCount);
    }
}
