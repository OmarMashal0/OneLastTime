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
    [SerializeField] CameraShake exitShake;
    [SerializeField] ParticleSystem exitDust, exitDebris;
    [SerializeField] AudioClip exitRockSound, exitDustSound;

    bool changingScene;
    bool collapseStarted;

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
        SceneManager.sceneLoaded += AttachArrivalFade;
        yield return SceneManager.LoadSceneAsync(SceneToLoad());
        SceneManager.sceneLoaded -= AttachArrivalFade;
        yield return null;
        yield return Fade(1f, 0f);
        Destroy(gameObject);
    }

    void AttachArrivalFade(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneToLoad())
            return;
        var oldFade = screenFade;
        CreateFadeOverlay();
        screenFade.color = Color.black;
        if (oldFade)
            Destroy(oldFade.gameObject);
    }

    void OnDestroy() => SceneManager.sceneLoaded -= AttachArrivalFade;

    public void StartExitCollapse()
    {
        if (collapseStarted || !exitShake || !exitDust || !exitDebris)
            return;
        collapseStarted = true;
        exitShake.Sustain(3f);
        OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.TempleCollapse);
        StartCoroutine(FallDuringCollapse());
    }

    IEnumerator FallDuringCollapse()
    {
        var ryu = FindObjectOfType<PlayerMovement>();
        if (!ryu)
            yield break;

        Vector3 ceiling = ryu.transform.position + new Vector3(0f, 3.4f);
        var particles = GameObject.Find("Particles");
        Transform parent = particles ? particles.transform : null;
        var dust = Instantiate(exitDust, ceiling, Quaternion.identity, parent);
        var debris = Instantiate(exitDebris, ceiling, Quaternion.identity, parent);
        var dustMain = dust.main;
        var debrisMain = debris.main;
        dustMain.simulationSpace = ParticleSystemSimulationSpace.World;
        debrisMain.simulationSpace = ParticleSystemSimulationSpace.World;
        var dustEmission = dust.emission;
        var debrisEmission = debris.emission;
        dustEmission.enabled = false;
        debrisEmission.enabled = false;
        dustMain.loop = true;
        debrisMain.loop = true;
        dust.Play();
        debris.Play();
        float nextRock = Time.time;
        float nextDust = Time.time;
        while (ryu && dust && debris)
        {
            ceiling = ryu.transform.position + new Vector3(0f, 3.4f);
            if (exitRockSound && Time.time >= nextRock)
            {
                OneLastTime.Systems.AudioManager.Play(exitRockSound, 0.6f);
                nextRock = Time.time + Mathf.Max(1.4f, exitRockSound.length + 0.3f);
            }
            if (exitDustSound && Time.time >= nextDust)
            {
                OneLastTime.Systems.AudioManager.Play(exitDustSound, 0.5f);
                nextDust = Time.time + Mathf.Max(1.8f, exitDustSound.length + 0.25f);
            }
            for (int i = 0; i < 14; i++)
            {
                Vector3 position = ceiling + new Vector3(Random.Range(-7f, 7f), Random.Range(0f, 1.8f));
                dust.Emit(new ParticleSystem.EmitParams { position = position, velocity = Vector3.down * 2.2f }, 1);
                if (i < 6)
                    debris.Emit(new ParticleSystem.EmitParams { position = position, velocity = Vector3.down * 4f }, 1);
            }
            yield return new WaitForSeconds(0.25f);
        }
    }

    string SceneToLoad()
    {
        if (string.IsNullOrEmpty(nextScene))
            return "L4_B_VisionsAndReina";
        return nextScene;
    }

    IEnumerator Fade(float from, float to)
    {
        // the fade image can be destroyed with its canvas (scene reload, UI swap); build a fresh one
        if (!screenFade) CreateFadeOverlay();
        if (!screenFade) yield break;
        screenFade.transform.SetAsLastSibling();
        Color color = Color.black;
        float duration = Mathf.Max(.01f, fadeDuration);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            color.a = Mathf.SmoothStep(from, to, elapsed / duration);
            if (!screenFade) yield break;
            screenFade.color = color;
            yield return null;
        }
        color.a = to;
        if (screenFade) screenFade.color = color;
    }

    // Scenes without a fade image in their UI get a plain black one built at runtime.
    void CreateFadeOverlay()
    {
        GameObject canvasObject = GameObject.Find("Canvas");
        if (!canvasObject || !canvasObject.GetComponent<Canvas>())
        {
            canvasObject = new GameObject("Canvas");
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32767;
        }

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
