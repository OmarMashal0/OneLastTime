using UnityEngine;
using UnityEngine.SceneManagement;

namespace OneLastTime
{
    // Remembers the last level scene you played and the furthest level reached (for Continue and Memories).
    public static class GameSave
    {
        const string LastKey = "save_last_scene";
        const string MaxKey = "save_max_build_index";
        const int FirstLevelBuildIndex = 2; // 00_MainMenu and 01_IntroCutscene come before the levels

        public static bool HasSave => !string.IsNullOrEmpty(PlayerPrefs.GetString(LastKey, ""));
        public static string LastScene => PlayerPrefs.GetString(LastKey, "");
        public static int FurthestBuildIndex => PlayerPrefs.GetInt(MaxKey, 0);

        public static void Record(Scene scene)
        {
            if (scene.buildIndex < FirstLevelBuildIndex) return;
            PlayerPrefs.SetString(LastKey, scene.name);
            PlayerPrefs.SetInt(MaxKey, Mathf.Max(FurthestBuildIndex, scene.buildIndex));
            PlayerPrefs.Save();
        }

        public static void ClearLast()
        {
            OneLastTime.Player.PlayerHealing.ResetInventory();
            PlayerProgression.Reset();
            PlayerPrefs.DeleteKey(LastKey);
            PlayerPrefs.Save();
        }
    }
}
