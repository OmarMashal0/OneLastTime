using System.Collections;
using UnityEngine;

public class VillageTitleTrigger : MonoBehaviour
{
    [Header("Trigger")]
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private WellRabbitSpawner rabbitWell;
    [SerializeField] private AudioClip titleCue;

    [Header("Floating Text")]
    [SerializeField] private GameObject textImage;
    [SerializeField] private Cam_Follow cameraFollow;
    [SerializeField] private float textFadeDuration = 1f;
    [SerializeField] private float textVisibleDuration = 1f;
    [SerializeField] private float textFadeOutDuration = 1f;
    [SerializeField] private int textSortingOrder = 200;

    [Header("Black Fog")]
    [SerializeField] private FogController fog;

    [Header("Dissolve Particles")]
    [SerializeField] private VillageTitleParticles titleParticles;

    private bool hasTriggered;
    private VillagePlayerController lockedPlayer;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggered || !other.CompareTag(playerTag))
        {
            return;
        }

        hasTriggered = true;
        lockedPlayer = other.GetComponentInParent<VillagePlayerController>();
        if (lockedPlayer != null) lockedPlayer.SetMovementLocked(true);
        if (titleCue != null)
        {
            VillageAudioManager.Instance.PlayEffect(titleCue);
        }
        if (rabbitWell != null) rabbitWell.Begin(other);
        StartCoroutine(PlaySequence());
    }

    private IEnumerator PlaySequence()
    {
        if (fog != null)
        {
            fog.FadeIn();
        }

        SetSortingOrder();

        if (cameraFollow != null && textImage != null)
            cameraFollow.SetFocus(textImage.transform);

        yield return FadeText(0f, 1f, textFadeDuration);

        yield return new WaitForSeconds(textVisibleDuration);

        titleParticles.Play();

        yield return FadeText(1f, 0f, textFadeOutDuration);

        if (textImage != null)
        {
            textImage.SetActive(false);
        }

        if (cameraFollow != null && textImage != null)
        {
            yield return new WaitForSeconds(1.2f);
            cameraFollow.SetFocus(null);
        }

        if (lockedPlayer != null)
        {
            lockedPlayer.SetMovementLocked(false);
            lockedPlayer = null;
        }
    }

    private IEnumerator FadeText(float fromAlpha, float toAlpha, float duration)
    {
        if (textImage == null)
        {
            yield break;
        }

        SpriteRenderer[] renderers = textImage.GetComponentsInChildren<SpriteRenderer>(true);
        textImage.SetActive(true);
        SetAlpha(renderers, fromAlpha);

        if (duration <= 0f)
        {
            SetAlpha(renderers, toAlpha);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(fromAlpha, toAlpha, Mathf.Clamp01(elapsed / duration));
            SetAlpha(renderers, alpha);
            yield return null;
        }

        SetAlpha(renderers, toAlpha);
    }

    private void SetSortingOrder()
    {
        if (textImage == null)
        {
            return;
        }

        foreach (SpriteRenderer renderer in textImage.GetComponentsInChildren<SpriteRenderer>(true))
        {
            renderer.sortingOrder = textSortingOrder;
        }
    }

    private void SetAlpha(SpriteRenderer[] renderers, float alpha)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            Color color = renderers[i].color;
            color.a = alpha;
            renderers[i].color = color;
        }
    }
}
