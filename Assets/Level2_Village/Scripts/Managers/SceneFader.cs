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
    private int carriedHealth = -1;
    private float carriedSanity = -1f;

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
        FadeToScene(sceneName, false);
    }

    public void FadeToScene(string sceneName, bool jump)
    {
        if (!IsTransitioning) StartCoroutine(TransitionRoutine(sceneName, jump));
    }

    private IEnumerator TransitionRoutine(string sceneName, bool jump)
    {
        group.blocksRaycasts = true;
        OneLastTime.GameInput.Blocked = true;
        if (sceneName == "00_MainMenu")
        {
            carriedHealth = -1;
            carriedSanity = -1f;
        }
        AsyncOperation load = null;
        if (jump)
        {
            load = SceneManager.LoadSceneAsync(sceneName);
            load.allowSceneActivation = false;
            while (load.progress < 0.9f) yield return null;
        }
        var player = FindObjectOfType<PlayerMovement>();
        bool jumped = false;
        if (player != null)
        {
            var health = player.GetComponent<OneLastTime.Player.PlayerHealth>();
            var bamboo = player.GetComponent<Level3Bamboo.BambooPlayerController>();
            var village = FindObjectOfType<VillageHUD>();
            if (sceneName != "00_MainMenu")
            {
                if (bamboo != null)
                {
                    carriedHealth = bamboo.Health;
                    carriedSanity = bamboo.Sanity / (float)Mathf.Max(1, bamboo.maxSanity);
                }
                else if (health != null) carriedHealth = health.CurrentHealth;
                if (village != null) carriedSanity = village.Sanity;
            }
            var attack = player.GetComponent<OneLastTime.Player.PlayerAttack>();
            if (attack != null) attack.CancelAttack();
            var body = player.GetComponent<Rigidbody2D>();
            jumped = jump && body != null && body.simulated;
            if (body != null) body.velocity = jumped ? Vector2.up * 7f : Vector2.zero;
        }

        if (jumped) yield return new WaitForSecondsRealtime(0.16f);
        float duration = jump ? 0.34f : fadeDuration;
        yield return Fade(1f, duration);

        if (!sceneName.StartsWith("L2_") && sceneName != "Hidden_Rabbit_Boss")
        {
            if (VillageAudioManager.Instance != null) VillageAudioManager.Instance.StopMusic();
        }
        if (OneLastTime.Systems.AudioManager.Instance != null) OneLastTime.Systems.AudioManager.Instance.StopMusic();
        if (load == null) load = SceneManager.LoadSceneAsync(sceneName);
        else load.allowSceneActivation = true;
        while (!load.isDone) yield return null;

        yield return null;

        ApplyArrival(jump, jumped);
        yield return Fade(0f, duration);

        group.blocksRaycasts = false;
        OneLastTime.GameInput.Blocked = false;
    }

    private void ApplyArrival(bool jump, bool jumped)
    {
        var player = FindObjectOfType<PlayerMovement>();
        if (player == null) return;
        if (carriedHealth > 0 && player.TryGetComponent(out OneLastTime.Player.PlayerHealth health))
            health.RestoreTransitionHealth(carriedHealth);
        if (player.TryGetComponent(out Level3Bamboo.BambooPlayerController bamboo))
        {
            int sanity = carriedSanity >= 0f ? Mathf.RoundToInt(carriedSanity * bamboo.maxSanity) : bamboo.Sanity;
            bamboo.RestoreCarriedVitals(carriedHealth > 0 ? carriedHealth : bamboo.Health, sanity, 0, 0);
        }
        var village = FindObjectOfType<VillageHUD>();
        if (village != null && carriedSanity >= 0f) village.SetSanity(carriedSanity);
        if (!jump || !player.TryGetComponent(out Rigidbody2D body) || !body.simulated) return;

        if (jumped && player.TryGetComponent(out Collider2D shape))
        {
            const float height = 2.8f;
            Vector2 origin = new Vector2(shape.bounds.center.x, shape.bounds.max.y + 0.02f);
            var roof = Physics2D.Raycast(origin, Vector2.up, height, player.whatIsGround);
            float lift = roof.collider == null ? height : Mathf.Max(0f, roof.distance - 0.08f);
            if (lift < 0.5f) return;
            Vector2 arrival = body.position + Vector2.up * lift;
            body.position = arrival;
            player.transform.position = new Vector3(arrival.x, arrival.y, player.transform.position.z);
            body.velocity = Vector2.down * 4f;
            Physics2D.SyncTransforms();
        }
        else body.velocity = Vector2.up * 7f;

        var camera = FindObjectOfType<OneLastTime.Systems.CameraFollow>();
        if (camera != null) camera.SnapToTarget();
        var bambooCamera = FindObjectOfType<Level3Bamboo.CameraFollow2D>();
        if (bambooCamera != null) bambooCamera.ResetPositionImmediate();
        if (village != null && Camera.main != null && Camera.main.TryGetComponent(out Cam_Follow follow))
            follow.transform.position = new Vector3(body.position.x, body.position.y + follow.yOffSet, follow.transform.position.z);
    }

    private IEnumerator Fade(float target, float duration)
    {
        float start = group.alpha;
        float t = 0f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / duration));
            yield return null;
        }

        group.alpha = target;
    }
}
