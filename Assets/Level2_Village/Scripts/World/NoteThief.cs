using System.Collections;
using NoticeboardRunes;
using UnityEngine;

public sealed class NoteThief : MonoBehaviour
{
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private SpriteRenderer thief;
    [SerializeField] private Sprite[] runFrames;
    [SerializeField] private BoxCollider2D player;
    [SerializeField] private Collider2D ground;
    [SerializeField] private DialogueManager dialogue;
    [SerializeField, Min(0.1f)] private float runSpeed = 10f;
    [SerializeField] private Camera villageCamera;
    [SerializeField] private RectTransform topBar;
    [SerializeField] private RectTransform bottomBar;
    private bool frozen;
    private float previousTimeScale;
    public bool Escaped => !frozen && !escaping && ScrollHotbar.DecodedScrollCollected && !ScrollHotbar.HasDecodedScroll;
    private bool chasing;
    private bool escaping;
    private float runTime;

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other != player || chasing || escaping || ScrollHotbar.NoteIdentified || !ScrollHotbar.HasDecodedScroll) return;
        if (SceneFader.Instance.IsTransitioning) return;

        thief.transform.position = spawnPoint.position;
        thief.enabled = true;
        chasing = true;
    }

    private void Update()
    {
        if (!chasing && !escaping) return;

        Vector3 position = thief.transform.position;
        float destination = chasing ? player.bounds.center.x : position.x + runSpeed;
        float gap = destination - position.x;
        if (Mathf.Abs(gap) > 0.05f)
        {
            thief.flipX = gap < 0f;
            runTime += Time.deltaTime;
            thief.sprite = runFrames[(int)(runTime * 18f) % runFrames.Length];
            position.x = Mathf.MoveTowards(position.x, destination, runSpeed * Time.deltaTime);
        }

        position.y += ground.bounds.max.y - thief.bounds.min.y;
        thief.transform.position = position;
        if (escaping && villageCamera.WorldToViewportPoint(new Vector3(thief.bounds.min.x, thief.bounds.center.y, position.z)).x > 1.01f)
        {
            escaping = false;
            thief.enabled = false;
        }
        else if (chasing && thief.bounds.max.x >= player.bounds.min.x && thief.bounds.min.x <= player.bounds.max.x && thief.bounds.max.y >= player.bounds.min.y && thief.bounds.min.y <= player.bounds.max.y
            && dialogue.CanSpeak && ScrollHotbar.TryStealDecodedScroll())
        {
            chasing = false;
            StartCoroutine(Impact());
        }
    }

    private IEnumerator Impact()
    {
        frozen = true;
        dialogue.CinematicLock = true;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        float elapsed = 0f;
        while (elapsed < 0.76f)
        {
            elapsed += Time.unscaledDeltaTime;
            float amount = Mathf.Min(elapsed / 0.18f, (0.76f - elapsed) / 0.22f);
            SetBars(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(amount)));
            yield return null;
        }
        ReleaseFreeze();
        escaping = true;
        dialogue.SpeakAsSamurai("Noooo, my noote!");
    }

    private void SetBars(float amount)
    {
        float height = amount * 0.12f;
        topBar.anchorMin = new Vector2(0f, 1f - height);
        bottomBar.anchorMax = new Vector2(1f, height);
    }

    private void ReleaseFreeze()
    {
        if (!frozen) return;
        Time.timeScale = previousTimeScale;
        frozen = false;
        dialogue.CinematicLock = false;
        SetBars(0f);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        ReleaseFreeze();
    }
}
