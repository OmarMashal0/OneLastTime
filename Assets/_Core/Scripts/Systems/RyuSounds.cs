using UnityEngine;

namespace OneLastTime.Systems
{
    // Ryu's own sounds (steps, dash, sword, jump, land), kept in one asset so he sounds the same in
    // every level no matter what each scene's AudioManager list holds. Lives at Resources/Audio/RyuSoundSet.
    [CreateAssetMenu(menuName = "One Last Time/Ryu Sound Set")]
    public sealed class RyuSounds : ScriptableObject
    {
        [System.Serializable]
        public sealed class Set
        {
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 0.5f;
            public float pitchJitter = 0.05f;
        }

        public Set footstep, dash, swordSwing, swordHit, jump, wallJump, land, parry;

        static RyuSounds asset;
        static bool loaded;
        static AudioSource source;

        static RyuSounds Asset
        {
            get
            {
                if (!loaded) { asset = Resources.Load<RyuSounds>("Audio/RyuSoundSet"); loaded = true; }
                return asset;
            }
        }

        static Set For(Sfx id)
        {
            var a = Asset;
            if (a == null) return null;
            switch (id)
            {
                case Sfx.Footstep:
                case Sfx.WoodFootstep: return a.footstep;
                case Sfx.Dash: return a.dash;
                case Sfx.SwordSwing: return a.swordSwing;
                case Sfx.SwordHit: return a.swordHit;
                case Sfx.Jump: return a.jump;
                case Sfx.WallJump: return a.wallJump;
                case Sfx.Land: return a.land;
            }
            return null;
        }

        // true when the sound was Ryu's and has been played here
        public static bool TryPlay(Sfx id, float volumeScale = 1f)
        {
            var set = For(id);
            if (set == null || set.clips == null || set.clips.Length == 0) return false;
            Play(set, volumeScale);
            return true;
        }

        public static void PlayParry(float volumeScale = 1f)
        {
            if (Asset != null && Asset.parry != null) Play(Asset.parry, volumeScale);
        }

        static void Play(Set set, float volumeScale)
        {
            var clip = set.clips[Random.Range(0, set.clips.Length)];
            if (clip == null) return;
            if (source == null)
            {
                var go = new GameObject("Ryu Sounds");
                DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
            }
            source.pitch = 1f + Random.Range(-set.pitchJitter, set.pitchJitter);
            source.PlayOneShot(clip, set.volume * volumeScale * OneLastTime.UI.GameMenu.SfxVolume);
        }
    }
}
