using System.Collections;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public class LevelController : MonoBehaviour
{
    public static LevelController Instance;

    [Header("Temple exit")]
    [SerializeField] EnemyCombat[] requiredGuards;
    [SerializeField] Image screenFade;
    [SerializeField] TMP_Text exitMessage;
    [SerializeField] float fadeDuration = 0.7f;
    [SerializeField] string nextScene = "L4_B_VisionsAndReina";

    bool changingScene;

    void Awake()
    {
        Instance = this;
        if (!screenFade)
            CreateFadeOverlay();
    }

    public void nextSceneTransition()
    {
        if (changingScene)
            return;

        if (!GuardsDefeated())
            return;

        changingScene = true;
        HideMessage();
        StartCoroutine(ChangeScene());
    }

    bool GuardsDefeated()
    {
        if (requiredGuards == null)
            return true;

        foreach (EnemyCombat guard in requiredGuards)
        {
            if (guard == null || guard.IsDead)
                continue;

            if (exitMessage)
            {
                exitMessage.enabled = true;
                CancelInvoke(nameof(HideMessage));
                Invoke(nameof(HideMessage), 2f);
            }
            return false;
        }
        return true;
    }

    void HideMessage()
    {
        if (exitMessage)
            exitMessage.enabled = false;
    }

    IEnumerator ChangeScene()
    {
        // Keep the same black overlay on screen while Unity replaces the scene.
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        yield return Fade(0f, 1f);
        yield return null;
        yield return SceneManager.LoadSceneAsync(SceneToLoad());
        yield return null;
        yield return Fade(1f, 0f);
        Destroy(gameObject);
    }

    string SceneToLoad()
    {
        if (string.IsNullOrEmpty(nextScene))
            return "L4_B_VisionsAndReina";
        return nextScene;
    }

    IEnumerator Fade(float from, float to)
    {
        Color color = Color.black;
        float duration = Mathf.Max(.01f, fadeDuration);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            color.a = Mathf.SmoothStep(from, to, elapsed / duration);
            screenFade.color = color;
            yield return null;
        }
        color.a = to;
        screenFade.color = color;
    }

    // Scenes without a fade image in their UI get a plain black one built at runtime.
    void CreateFadeOverlay()
    {
        GameObject canvasObject = new GameObject("ScreenFadeCanvas");
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;

        GameObject imageObject = new GameObject("ScreenFade");
        imageObject.transform.SetParent(canvasObject.transform, false);
        screenFade = imageObject.AddComponent<Image>();
        screenFade.raycastTarget = false;
        screenFade.color = new Color(0f, 0f, 0f, 0f);

        RectTransform rect = screenFade.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
