using UnityEngine;

namespace OneLastTime.Systems
{
    // Starts this scene's music track; the persistent AudioManager keeps playing it across
    // scenes that share the same clip and crossfades when the clip changes.
    public class SceneMusic : MonoBehaviour
    {
        [SerializeField] private AudioClip music;

        void Start()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayMusic(music);
        }
    }
}
