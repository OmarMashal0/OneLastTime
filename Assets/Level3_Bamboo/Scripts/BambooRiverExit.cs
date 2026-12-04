using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Level3Bamboo.River
{
    // The path to the river at the end of the bamboo trail (like Lab 7's EnterLevel2 trigger).
    // With all 5 logs, walking into this trigger carries Ryu's progress over, fades the screen (and the music)
    // to black over fadeSeconds with Ryu standing still, then loads the river scene. The river scene's player
    // starts black and fades back in (BambooPlayerController.fadeInOnStart).
    // Without the logs, a message says more logs are needed.
    public class BambooRiverExit : MonoBehaviour
    {
        public LogCollection collection;
        public BambooPlayerController player;
        public AudioSource music;
        public TMP_Text message;
        public float fadeSeconds = 1f;

        private bool loading;

        void OnTriggerStay2D(Collider2D other)
        {
            if (other.tag != "Player" || loading || player.IsDead || Time.timeScale <= 0f)
                return;

            bool hasAllLogs = collection.CollectedCount >= RiverProgress.RequiredLogs;
            message.gameObject.SetActive(!hasAllLogs);
            if (!hasAllLogs)
                return;

            loading = true;
            RiverProgress.Carry(collection.CollectedIds, player, music != null && music.mute);
            StartCoroutine(FadeOutAndLoad());
        }

        // Time.deltaTime is 0 while paused, so the fade waits for the game to resume.
        private IEnumerator FadeOutAndLoad()
        {
            player.LockControls(true);
            float startVolume = music != null ? music.volume : 0f;
            for (float time = 0f; time < fadeSeconds; time += Time.deltaTime)
            {
                float amount = time / fadeSeconds;
                player.SetFade(amount);
                if (music != null)
                    music.volume = startVolume * (1f - amount);
                yield return null;
            }
            player.SetFade(1f);
            SceneManager.LoadSceneAsync("L3_B_RiverCrossing", LoadSceneMode.Single);
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (other.tag == "Player")
                message.gameObject.SetActive(false);
        }
    }
}
