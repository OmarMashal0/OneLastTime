using UnityEngine;

namespace OneLastTime.Systems
{
    public enum Sfx
    {
        Jump, Land, WallJump, SwordSwing, SwordHit, Death, Checkpoint,
        DoorOpen, Lever, GateRise, ButtonPress, DrawerOpen, KeyPickup,
        PiecePickup, PiecePlace, PotteryShatter, BarricadeHit, BarricadeBreak,
        WallHit, WallBreak, GuardAlert,
        Footstep, GuardWake, Hide, RaccoonChirp, FloorSlide, BarsRaise, Climb,
        AxeWindUp, AxeSwing, DebrisWarning, DebrisImpact, TempleCollapse, ControlReversal, DialogueCue, DebrisFall, WoodFootstep,
        GuardFootstep, GuardArmor, GuardSwing, Dash
    }

    public class AudioManager : MonoBehaviour
    {
        [System.Serializable]
        public class SfxEntry
        {
            public Sfx id;
            public AudioClip[] clips;
            public AudioClip layer;
            [Range(0f, 1f)] public float layerVolume;
            [Range(0f, 1f)] public float volume = 0.8f;
            [Range(0.5f, 1.5f)] public float pitch = 1f;
        }

        public static AudioManager Instance { get; private set; }

        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource soundSource;
        [SerializeField] private AudioSource ambienceSource;
        [SerializeField] private AudioClip sceneAmbience, sceneAmbienceLayer;
        [SerializeField] private float musicVolume = 0.45f;
        [SerializeField] private float musicFadeDuration = 1.5f;
        [SerializeField] private SfxEntry[] soundEffects;

        private sealed class Loop
        {
            public AudioSource current, previous;
            public float currentGain, previousGain;
        }

        private readonly Loop music = new Loop();
        private readonly Loop musicLayer = new Loop();
        private readonly Loop ambience = new Loop();
        private readonly Loop ambienceLayer = new Loop();
        private float musicLevel, ambienceLevel;
        private float sceneMusicGain = 1f;
        private AudioSource dialogueSource, activeDialogue;
        private float dialogueDuck;
        private float nextDuelSwing, nextDuelImpact;

        private void Update()
        {
            bool speaking = activeDialogue && activeDialogue.isPlaying && activeDialogue.volume > 0f;
            dialogueDuck = Mathf.MoveTowards(dialogueDuck, speaking ? 1f : 0f,
                Time.unscaledDeltaTime * (speaking ? 10f : 3f));
            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, musicFadeDuration);
            StepLoop(music, musicLevel, step);
            StepLoop(musicLayer, musicLevel, step);
            StepLoop(ambience, ambienceLevel, step);
            StepLoop(ambienceLayer, ambienceLevel * 1.4f, step);
            RefreshMusicVolume();
        }

        public void RefreshMusicVolume()
        {
            musicLevel = musicVolume * sceneMusicGain * OneLastTime.UI.GameMenu.MasterVolume *
                OneLastTime.UI.GameMenu.MusicVolume * (OneLastTime.UI.GameMenu.MusicOn ? 1f : 0f) *
                Mathf.Lerp(1f, 0.45f, dialogueDuck);
            ambienceLevel = 0.35f * OneLastTime.UI.GameMenu.SfxVolume * Mathf.Lerp(1f, 0.35f, dialogueDuck);
            ApplyLevel(music, musicLevel);
            ApplyLevel(musicLayer, musicLevel);
            ApplyLevel(ambience, ambienceLevel);
            ApplyLevel(ambienceLayer, ambienceLevel * 1.4f);
        }

        private static void ApplyLevel(Loop loop, float level)
        {
            if (loop.current) loop.current.volume = loop.currentGain * level;
            if (loop.previous) loop.previous.volume = loop.previousGain * level;
        }

        private static void StepLoop(Loop loop, float level, float step)
        {
            if (loop.current)
            {
                loop.currentGain = Mathf.MoveTowards(loop.currentGain, loop.current.clip ? 1f : 0f, step);
                loop.current.volume = loop.currentGain * level;
            }
            if (loop.previous && loop.previous.clip)
            {
                loop.previousGain = Mathf.MoveTowards(loop.previousGain, 0f, step);
                loop.previous.volume = loop.previousGain * level;
                if (loop.previousGain == 0f)
                {
                    loop.previous.Stop();
                    loop.previous.clip = null;
                }
            }
        }

        private void SetLoop(Loop loop, AudioClip clip, bool isMusic, float startSeconds = 0f, bool repeat = true)
        {
            if (loop.current && loop.current.clip == clip &&
                (!clip || (loop.current.isPlaying && loop.current.loop == repeat)))
                return;
            if (!clip && !loop.current)
                return;

            AudioSource next = loop.previous;
            if (!next)
            {
                next = gameObject.AddComponent<AudioSource>();
                next.playOnAwake = false;
                next.loop = true;
                next.ignoreListenerVolume = isMusic;
                next.ignoreListenerPause = isMusic;
            }

            float gain = next.clip == clip && next.isPlaying ? loop.previousGain : 0f;
            next.loop = repeat;
            if (next.clip != clip || !next.isPlaying)
            {
                next.Stop();
                next.clip = clip;
                next.volume = 0f;
                if (clip)
                {
                    if (startSeconds > 0f && clip.samples > 0)
                        next.timeSamples = Mathf.Clamp(Mathf.RoundToInt(startSeconds * clip.frequency), 0, clip.samples - 1);
                    next.Play();
                }
            }

            loop.previous = loop.current;
            loop.previousGain = loop.currentGain;
            loop.current = next;
            loop.currentGain = gain;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // the persistent manager keeps the music going but uses this scene's own sound library
                if (soundEffects != null && soundEffects.Length > 0)
                    Instance.soundEffects = soundEffects;
                if (sceneAmbience)
                    Instance.PlayAmbience(sceneAmbience);
                Instance.PlayAmbienceLayer(sceneAmbienceLayer);
                Destroy(gameObject);
                return;
            }

            Instance = this;
            music.current = musicSource;
            ambience.current = ambienceSource;
            InitializeSource(musicSource, true);
            InitializeSource(ambienceSource, false);
            SetSceneMusicGain(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            RefreshMusicVolume();
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            if (sceneAmbience)
                PlayAmbience(sceneAmbience);
            PlayAmbienceLayer(sceneAmbienceLayer);
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }

        private static void InitializeSource(AudioSource source, bool isMusic)
        {
            if (!source)
                return;
            source.Stop();
            source.clip = null;
            source.loop = true;
            source.ignoreListenerVolume = isMusic;
            source.ignoreListenerPause = isMusic;
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (mode != UnityEngine.SceneManagement.LoadSceneMode.Single)
                return;
            SetSceneMusicGain(scene);
            StopFootstepLayer();
            if (activeDialogue)
                activeDialogue.Stop();
            activeDialogue = null;
            dialogueDuck = 0f;
            nextDuelSwing = nextDuelImpact = 0f;
            PlayMusicLayer(null);
            if (!scene.path.StartsWith("Assets/Level4_Temple/"))
            {
                PlayAmbience(null);
                PlayAmbienceLayer(null);
            }
        }

        private void SetSceneMusicGain(UnityEngine.SceneManagement.Scene scene)
        {
            sceneMusicGain = scene.path.StartsWith("Assets/Level4_Temple/") ? 1.45f : 1f;
        }

        public void PlayAmbience(AudioClip clip) => SetLoop(ambience, clip, false);
        public void PlayAmbienceLayer(AudioClip clip) => SetLoop(ambienceLayer, clip, false);
        public void PlayMusicLayer(AudioClip clip) => SetLoop(musicLayer, clip, true);

        private AudioSource timedCueSource, footstepLayerSource;

        public static double ScheduleCue(AudioClip clip)
        {
            double start = AudioSettings.dspTime;
            if (!Instance || !clip)
                return start;

            if (!Instance.timedCueSource)
                Instance.timedCueSource = Instance.gameObject.AddComponent<AudioSource>();
            AudioSource source = Instance.timedCueSource;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.bypassReverbZones = true;
            source.clip = clip;
            source.volume = OneLastTime.UI.GameMenu.SfxVolume;
            start += 0.1;
            source.PlayScheduled(start);
            return start;
        }

        public static void StopFootstepLayer()
        {
            if (Instance && Instance.footstepLayerSource)
                Instance.footstepLayerSource.Stop();
        }

        public static void CancelScheduledCue(AudioClip clip)
        {
            if (Instance && Instance.timedCueSource && Instance.timedCueSource.clip == clip)
                Instance.timedCueSource.Stop();
        }

        public static void Play(AudioClip clip, float volume = 1f)
        {
            if (Instance && Instance.soundSource && clip)
            {
                Instance.soundSource.pitch = 1f;
                Instance.PlaySFX(clip, volume);
            }
        }

        public static void PlayDialogue(AudioClip clip, AudioSource source = null)
        {
            if (!clip)
                return;
            if (!source && Instance)
            {
                if (!Instance.dialogueSource)
                    Instance.dialogueSource = Instance.gameObject.AddComponent<AudioSource>();
                source = Instance.dialogueSource;
            }
            if (!source)
                return;

            if (Instance && Instance.activeDialogue && Instance.activeDialogue != source)
                Instance.activeDialogue.Stop();
            source.Stop();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.bypassReverbZones = true;
            source.clip = clip;
            source.volume = OneLastTime.UI.GameMenu.VoiceVolume;
            source.PlayOneShot(clip, 1.25f);
            if (Instance)
                Instance.activeDialogue = source;
        }

        public void StopMusic()
        {
            SetLoop(music, null, true);
            PlayMusicLayer(null);
        }

        public void PlayMusic(AudioClip clip, float startSeconds = 0f)
        {
            if (clip)
                SetLoop(music, clip, true, startSeconds);
        }

        public AudioClip CurrentMusic => music.current ? music.current.clip : null;

        public void PlayMusicImmediately(AudioClip clip)
        {
            if (!clip)
                return;

            PlayMusic(clip);
            if (music.previous)
            {
                music.previous.Stop();
                music.previous.clip = null;
                music.previousGain = 0f;
            }
            music.currentGain = 1f;
            RefreshMusicVolume();
        }

        public void PlayMusicOnce(AudioClip clip)
        {
            if (clip)
                SetLoop(music, clip, true, repeat: false);
        }

        public void PlayMusicAtCurrentPosition(AudioClip clip)
        {
            if (!clip)
                return;

            float position = music.current && music.current.isPlaying && CurrentMusic
                ? (float)music.current.timeSamples / CurrentMusic.frequency
                : 0f;
            PlayMusic(clip, Mathf.Repeat(position, clip.length));
        }

        public void PlaySFX(AudioClip clip, float volume = 1f)
        {
            if (clip != null && soundSource != null)
                soundSource.PlayOneShot(clip, volume * OneLastTime.UI.GameMenu.SfxVolume);
        }

        public static void Play(Sfx id, float volumeScale = 1f)
        {
            // Ryu's sounds come from one shared set so every level sounds the same
            if ((id == Sfx.SwordSwing || id == Sfx.SwordHit) && Instance != null &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "L4_C_Reina" && !Instance.TryPlayDuelSound(id))
                return;
            if (RyuSounds.TryPlay(id, volumeScale)) return;
            if (Instance == null || Instance.soundEffects == null) return;
            foreach (var entry in Instance.soundEffects)
            {
                if (entry.id != id || entry.clips == null || entry.clips.Length == 0) continue;
                if ((id == Sfx.SwordSwing || id == Sfx.SwordHit) &&
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "L4_C_Reina" &&
                    !Instance.TryPlayDuelSound(id))
                    return;
                var clip = entry.clips[Random.Range(0, entry.clips.Length)];
                float basePitch = entry.pitch > 0f ? entry.pitch : 1f;
                if (Instance.soundSource != null)
                    Instance.soundSource.pitch = Instance.ambience.current && Instance.ambience.current.isPlaying
                        ? 1f : basePitch * Random.Range(0.95f, 1.05f);
                Instance.PlaySFX(clip, entry.volume * volumeScale);
                if (entry.layer && !UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Equals("L4_Cutscene"))
                {
                    if (!Instance.footstepLayerSource)
                        Instance.footstepLayerSource = Instance.gameObject.AddComponent<AudioSource>();
                    AudioSource layer = Instance.footstepLayerSource;
                    layer.playOnAwake = false;
                    layer.volume = entry.layerVolume * volumeScale * OneLastTime.UI.GameMenu.SfxVolume;
                    if (!layer.isPlaying)
                    {
                        layer.clip = entry.layer;
                        layer.Play();
                    }
                }
                return;
            }
            // not in this scene's sound list: fall back so the shared moves are never silent
            if (id == Sfx.WoodFootstep || id == Sfx.GuardFootstep) { Play(Sfx.Footstep, volumeScale); return; }
            if (id == Sfx.Dash)
            {
                if (dashClip == null) dashClip = Resources.Load<AudioClip>("Audio/DashWhoosh");
                if (Instance.soundSource != null) Instance.soundSource.pitch = Random.Range(1.05f, 1.2f);
                Instance.PlaySFX(dashClip, 0.55f * volumeScale);
            }
        }
        static AudioClip dashClip;

        private bool TryPlayDuelSound(Sfx id)
        {
            float now = Time.unscaledTime;
            if (id == Sfx.SwordSwing)
            {
                if (now < nextDuelSwing) return false;
                nextDuelSwing = now + 0.08f;
            }
            else
            {
                if (now < nextDuelImpact) return false;
                nextDuelImpact = now + 0.08f;
            }
            return true;
        }
    }
}
