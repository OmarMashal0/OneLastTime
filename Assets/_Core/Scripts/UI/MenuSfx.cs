using UnityEngine;

namespace OneLastTime.UI
{
    // UI sounds for both menus: a soft koto pluck when the selection moves, a katana "shing" on confirm.
    // Plays on its own source so it still works while the game is paused.
    public static class MenuSfx
    {
        static AudioSource source;
        static AudioClip move, confirm;
        static int quietUntilFrame;

        static AudioSource Source
        {
            get
            {
                if (source != null) return source;
                var go = new GameObject("Menu Sfx");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.ignoreListenerPause = true;
                source.spatialBlend = 0f;
                move = Resources.Load<AudioClip>("Audio/menu_move");
                confirm = Resources.Load<AudioClip>("Audio/menu_confirm");
                return source;
            }
        }

        // the automatic first selection when a page opens should not tick
        public static void QuietThisFrame() { quietUntilFrame = Time.frameCount + 1; }

        public static void Move()
        {
            if (Time.frameCount <= quietUntilFrame) return;
            var s = Source;
            if (move != null) s.PlayOneShot(move, 4.5f * Mathf.Max(0.7f, GameMenu.SfxVolume));
        }

        public static void Confirm()
        {
            var s = Source;
            if (confirm != null) s.PlayOneShot(confirm, 0.8f * GameMenu.SfxVolume);
        }
    }
}
