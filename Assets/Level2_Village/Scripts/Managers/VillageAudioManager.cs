using UnityEngine;

public sealed class VillageAudioManager : MonoBehaviour
{
    public static VillageAudioManager Instance { get; private set; }
    [SerializeField] private AudioSource effects;
    [SerializeField] private AudioSource music;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void PlayEffect(AudioClip clip) => effects.PlayOneShot(clip);

    public AudioSource PlayMusic(AudioClip clip, float volume)
    {
        music.clip = clip;
        music.volume = volume;
        music.Play();
        return music;
    }
}
