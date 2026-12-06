using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneFader : MonoBehaviour
{
    public static SceneFader Instance { get; private set; }

    [SerializeField] private float fadeDuration = 0.6f;

    [SerializeField] private CanvasGroup group;
    public bool IsTransitioning => group.blocksRaycasts;

    public static SceneFader Ensure()
    {
        if (Instance != null) return Instance;
        var root = new GameObject("Scene Fade", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var image = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(root.transform, false);
        image.color = Color.black;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        root.GetComponent<CanvasGroup>().alpha = 0;
        root.GetComponent<CanvasGroup>().blocksRaycasts = false;
        return root.AddComponent<SceneFader>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (group == null) group = GetComponent<CanvasGroup>();
        DontDestroyOnLoad(gameObject);
    }

    public void FadeToScene(string sceneName)
    {
        if (!IsTransitioning) StartCoroutine(TransitionRoutine(sceneName));
    }

    private IEnumerator TransitionRoutine(string sceneName)
    {
        group.blocksRaycasts = true;
        OneLastTime.GameInput.Blocked = true;
        var player = FindObjectOfType<PlayerMovement>();
        if (player != null)
        {
            var attack = player.GetComponent<OneLastTime.Player.PlayerAttack>();
            if (attack != null) attack.CancelAttack();
            var body = player.GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = Vector2.zero;
        }

        yield return Fade(1f);

        if (!sceneName.StartsWith("L2_") && sceneName != "Hidden_Rabbit_Boss")
        {
            if (VillageAudioManager.Instance != null) VillageAudioManager.Instance.StopMusic();
        }
        if (OneLastTime.Systems.AudioManager.Instance != null) OneLastTime.Systems.AudioManager.Instance.StopMusic();
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        while (!op.isDone) yield return null;

        yield return null;

        yield return Fade(0f);

        group.blocksRaycasts = false;
        OneLastTime.GameInput.Blocked = false;
    }

    private IEnumerator Fade(float target)
    {
        float start = group.alpha;
        float t = 0f;

        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, target, t / fadeDuration);
            yield return null;
        }

        group.alpha = target;
    }
}
