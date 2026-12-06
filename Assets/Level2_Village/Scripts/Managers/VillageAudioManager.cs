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
        RefreshMusicMute();
        DontDestroyOnLoad(gameObject);
    }

    public void StopMusic() { if (music != null) music.Stop(); }

    public void RefreshMusicMute()
    {
        if (music != null) music.mute = !OneLastTime.UI.GameMenu.MusicOn;
    }

    public void PlayEffect(AudioClip clip) => effects.PlayOneShot(clip);

    public AudioSource PlayMusic(AudioClip clip, float volume)
    {
        music.clip = clip;
        music.volume = volume;
        RefreshMusicMute();
        music.Play();
        return music;
    }
}
