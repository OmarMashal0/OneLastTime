using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using NoticeboardRunes;

public class NoticeboardInteraction : MonoBehaviour
{
    [SerializeField] private CanvasGroup promptGroup;
    [SerializeField] private RawImage promptImage;

    private const int SheetColumns = 8;
    private const int SheetRows = 6;
    private const float FramesPerSecond = 24f;
    private float promptTime;

    [SerializeField] private float promptFadeTime = 0.3f;

    [SerializeField] private string nextSceneName = "NextScene";

    [SerializeField] private string playerTag = "Player";

    private bool playerInside = false;
    private bool transitioning = false;
    private Coroutine promptRoutine;

    private void Start()
    {
        if (promptGroup != null)
        {
            promptGroup.alpha = 0f;
            promptGroup.blocksRaycasts = false;
            promptGroup.interactable = false;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!ScrollHotbar.DecodedScrollCollected && other.CompareTag(playerTag))
        {
            playerInside = true;
            StartPromptFade(1f);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag(playerTag))
        {
            playerInside = false;
            StartPromptFade(0f);
        }
    }

    private void Update()
    {
        if (promptImage != null && promptGroup != null && promptGroup.alpha > 0f)
        {
            promptTime = Mathf.Repeat(promptTime + Time.deltaTime, SheetColumns * SheetRows / FramesPerSecond);
            int frame = Mathf.FloorToInt(promptTime * FramesPerSecond);
            promptImage.uvRect = new Rect(
                (frame % SheetColumns) / (float)SheetColumns,
                (SheetRows - 1 - frame / SheetColumns) / (float)SheetRows,
                1f / SheetColumns, 1f / SheetRows);
        }
        else
        {
            promptTime = 0f;
        }

        if (playerInside && !transitioning && !ScrollHotbar.DecodedScrollCollected &&
            (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F)))
        {
            transitioning = true;
            StartPromptFade(0f);
            SceneFader.Instance.FadeToScene(nextSceneName);
        }
    }

    private void StartPromptFade(float target)
    {
        if (promptGroup == null) return;

        if (promptRoutine != null) StopCoroutine(promptRoutine);
        promptRoutine = StartCoroutine(FadePrompt(target));
    }

    private IEnumerator FadePrompt(float target)
    {
        float start = promptGroup.alpha;
        float t = 0f;

        while (t < promptFadeTime)
        {
            t += Time.deltaTime;
            promptGroup.alpha = Mathf.Lerp(start, target, t / promptFadeTime);
            yield return null;
        }

        promptGroup.alpha = target;
    }
}
