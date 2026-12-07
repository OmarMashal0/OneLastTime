using System.Collections;
using UnityEngine;

namespace OneLastTime.Systems
{
    public enum Sfx
    {
        Jump, Land, WallJump, SwordSwing, SwordHit, Death, Checkpoint,
        DoorOpen, Lever, GateRise, ButtonPress, DrawerOpen, KeyPickup,
        PiecePickup, PiecePlace, PotteryShatter, BarricadeHit, BarricadeBreak,
        WallHit, WallBreak, GuardAlert,
        Footstep, GuardWake, Hide, RaccoonChirp, FloorSlide, BarsRaise, Climb
    }

    public class AudioManager : MonoBehaviour
    {
        [System.Serializable]
        public class SfxEntry
        {
            public Sfx id;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 0.8f;
            [Range(0.5f, 1.5f)] public float pitch = 1f;
        }

        public static AudioManager Instance { get; private set; }

        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource soundSource;
        [SerializeField] private float musicVolume = 0.45f;
        [SerializeField] private float musicFadeDuration = 1.5f;
        [SerializeField] private SfxEntry[] soundEffects;

        private Coroutine musicFade;

        // music follows the menu's music slider and on/off button, not the SFX volume
        float EffectiveMusicVolume => musicVolume * OneLastTime.UI.GameMenu.MasterVolume * OneLastTime.UI.GameMenu.MusicVolume * (OneLastTime.UI.GameMenu.MusicOn ? 1f : 0f);

        public void RefreshMusicVolume()
        {
            if (musicSource == null || musicFade != null) return;
            musicSource.ignoreListenerVolume = true;
            musicSource.ignoreListenerPause = true;
            musicSource.volume = EffectiveMusicVolume;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // the persistent manager keeps the music going but uses this scene's own sound library
                if (soundEffects != null && soundEffects.Length > 0)
                    Instance.soundEffects = soundEffects;
                Destroy(gameObject);
                return;
            }

            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }

        // fades the music out and clears the clip, so the next scene's track starts fresh
        public void StopMusic()
        {
            if (musicSource == null) return;
            if (musicFade != null) StopCoroutine(musicFade);
            musicFade = StartCoroutine(FadeOutAndStop());
        }

        private IEnumerator FadeOutAndStop()
        {
            float start = musicSource.volume;
            const float duration = 0.6f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                musicSource.volume = Mathf.Lerp(start, 0f, t / duration);
                yield return null;
            }
            musicSource.Stop();
            musicSource.clip = null;
            musicFade = null;
        }

        public void PlayMusic(AudioClip clip, float startSeconds = 0f)
        {
            if (clip == null || musicSource == null) return;
            if (musicSource.clip == clip && musicSource.isPlaying) return;

            if (musicFade != null) StopCoroutine(musicFade);
            musicFade = StartCoroutine(CrossfadeMusic(clip, startSeconds));
        }

        private IEnumerator CrossfadeMusic(AudioClip clip, float startSeconds)
        {
            musicSource.loop = true;
            musicSource.ignoreListenerVolume = true;
            float half = musicFadeDuration * 0.5f;
            if (musicSource.isPlaying)
            {
                float start = musicSource.volume;
                for (float t = 0f; t < half; t += Time.unscaledDeltaTime)
                {
                    musicSource.volume = Mathf.Lerp(start, 0f, t / half);
                    yield return null;
                }
            }

            musicSource.clip = clip;
            musicSource.volume = 0f;
            if (startSeconds > 0f && clip.samples > 0)
                musicSource.timeSamples = Mathf.Clamp(Mathf.RoundToInt(startSeconds * clip.frequency), 0, clip.samples - 1);
            musicSource.Play();
            for (float t = 0f; t < musicFadeDuration; t += Time.unscaledDeltaTime)
            {
                musicSource.volume = Mathf.Lerp(0f, EffectiveMusicVolume, t / musicFadeDuration);
                yield return null;
            }
            musicSource.volume = EffectiveMusicVolume;
            musicFade = null;
        }

        public void PlaySFX(AudioClip clip, float volume = 1f)
        {
            if (clip != null && soundSource != null)
                soundSource.PlayOneShot(clip, volume * OneLastTime.UI.GameMenu.SfxVolume);
        }

        public static void Play(Sfx id, float volumeScale = 1f)
        {
            if (Instance == null || Instance.soundEffects == null) return;
            foreach (var entry in Instance.soundEffects)
            {
                if (entry.id != id || entry.clips == null || entry.clips.Length == 0) continue;
                var clip = entry.clips[Random.Range(0, entry.clips.Length)];
                float basePitch = entry.pitch > 0f ? entry.pitch : 1f;
                if (Instance.soundSource != null) Instance.soundSource.pitch = basePitch * Random.Range(0.95f, 1.05f);
                Instance.PlaySFX(clip, entry.volume * volumeScale);
                return;
            }
        }
    }
}
