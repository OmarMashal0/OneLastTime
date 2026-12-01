using System.Collections;
using UnityEngine;

namespace OneLastTime.UI
{
    public class ScreenFader : MonoBehaviour
    {
        public static ScreenFader Instance { get; private set; }

        [SerializeField] private CanvasGroup canvasGroup;

        private static string arrivalScene;
        private static float arrivalDuration;
        private static float arrivalHold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetArrival() => arrivalScene = null;

        public static void PrepareArrival(string sceneName, float duration, float hold)
        {
            arrivalScene = sceneName;
            arrivalDuration = duration;
            arrivalHold = hold;
        }

        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            if (canvasGroup != null)
            {
                bool arriving = gameObject.scene.name == arrivalScene;
                canvasGroup.alpha = arriving ? 1f : 0f;
                canvasGroup.blocksRaycasts = arriving;
                if (arriving)
                {
                    arrivalScene = null;
                    StartCoroutine(RevealArrival());
                }
            }
        }

        public bool IsVisible => canvasGroup != null && canvasGroup.alpha > 0.01f;

        private IEnumerator RevealArrival()
        {
            var player = FindObjectOfType<PlayerMovement>();
            bool restoreMovement = player != null && player.canMove;
            if (restoreMovement) player.canMove = false;
            if (arrivalHold > 0f) yield return new WaitForSecondsRealtime(arrivalHold);
            yield return FadeFromBlack(arrivalDuration);
            if (restoreMovement && player != null)
            {
                var health = player.GetComponent<OneLastTime.Player.PlayerHealth>();
                if (health == null || !health.IsDead) player.canMove = true;
            }
        }

        public IEnumerator FadeToBlack(float duration)
        {
            if (canvasGroup == null) yield break;

            canvasGroup.blocksRaycasts = true;
            float elapsed = 0f;
            float startAlpha = canvasGroup.alpha;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Clamp01(Mathf.Lerp(startAlpha, 1f, elapsed / duration));
                yield return null;
            }

            canvasGroup.alpha = 1f;
        }

        public IEnumerator FadeFromBlack(float duration)
        {
            if (canvasGroup == null) yield break;

            float elapsed = 0f;
            float startAlpha = canvasGroup.alpha;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Clamp01(Mathf.Lerp(startAlpha, 0f, elapsed / duration));
                yield return null;
            }

            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
        }
    }
}
