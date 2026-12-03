using System.Collections;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public class LevelController : MonoBehaviour
{
    public static LevelController Instance;

    [Header("Temple exit")]
    [SerializeField] EnemyCombat[] requiredGuards;
    [SerializeField] Image screenFade;
    [SerializeField] Text exitMessage;
    [SerializeField] float fadeDuration = 0.7f;

    bool changingScene;
    void Awake()
    {
        Instance = this;
    }

    public void nextSceneTransition()
    {
        if (changingScene)
            return;

        foreach (EnemyCombat guard in requiredGuards)
        {
            if (!guard.IsDead)
            {
                exitMessage.enabled = true;
                CancelInvoke(nameof(HideMessage));
                Invoke(nameof(HideMessage), 2f);
                return;
            }
        }

        changingScene = true;
        HideMessage();
        StartCoroutine(ChangeScene());
    }

    void HideMessage()
    {
        exitMessage.enabled = false;
    }

    IEnumerator ChangeScene()
    {
        // Keep the same black overlay on screen while Unity replaces the scene.
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        yield return Fade(0f, 1f);
        yield return null;
        yield return SceneManager.LoadSceneAsync("L4_B_VisionsAndReina");
        yield return null;
        yield return Fade(1f, 0f);
        Destroy(gameObject);
    }

    IEnumerator Fade(float from, float to)
    {
        Color color = Color.black;
        for (float elapsed = 0f; elapsed < fadeDuration; elapsed += Time.unscaledDeltaTime)
        {
            color.a = Mathf.SmoothStep(from, to, elapsed / fadeDuration);
            screenFade.color = color;
            yield return null;
        }
        color.a = to;
        screenFade.color = color;
    }
}
