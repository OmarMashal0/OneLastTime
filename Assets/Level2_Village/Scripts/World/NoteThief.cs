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
    [SerializeField] private Sprite stolenNoteSprite;
    [SerializeField] private Vector2 scrollHandOffset = new Vector2(0.26f, -0.04f);
    private SpriteRenderer displayedNote;
    private bool taunting;
    private bool frozen;
    private Quaternion thiefRestRotation;
    private float previousTimeScale;
    public bool Escaped => !frozen && !taunting && !escaping && ScrollHotbar.DecodedScrollCollected && !ScrollHotbar.HasDecodedScroll;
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
        if (taunting)
        {
            if (!dialogue.CanSpeak) return;
            taunting = false;
            escaping = true;
        }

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
            if (displayedNote != null) displayedNote.enabled = false;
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
        thiefRestRotation = thief.transform.localRotation;
        dialogue.CinematicLock = true;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        Vector3 noteStart = player.bounds.center + Vector3.up * 0.45f;
        if (stolenNoteSprite != null)
        {
            var visual = new GameObject("Stolen note");
            visual.transform.SetParent(thief.transform, true);
            visual.transform.localScale = Vector3.one * (0.43f / stolenNoteSprite.bounds.size.y /
                Mathf.Abs(thief.transform.lossyScale.y));
            displayedNote = visual.AddComponent<SpriteRenderer>();
            displayedNote.sprite = stolenNoteSprite;
            displayedNote.sortingLayerID = thief.sortingLayerID;
            displayedNote.sortingOrder = thief.sortingOrder + 1;
        }

        float elapsed = 0f;
        while (elapsed < 0.76f)
        {
            elapsed += Time.unscaledDeltaTime;
            float amount = Mathf.Min(elapsed / 0.18f, (0.76f - elapsed) / 0.22f);
            SetBars(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(amount)));
            float grab = Mathf.SmoothStep(0f, 1f, elapsed / 0.45f);
            float lean = Mathf.Sin(grab * Mathf.PI) * (thief.flipX ? 12f : -12f);
            thief.transform.localRotation = thiefRestRotation * Quaternion.Euler(0f, 0f, lean);
            if (displayedNote != null)
            {
                Vector3 position = Vector3.Lerp(noteStart, ThiefHandPosition(), grab);
                position.y += Mathf.Sin(grab * Mathf.PI) * 0.55f;
                displayedNote.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, 375f * grab));
            }
            yield return null;
        }
        ReleaseFreeze();
        UpdateHeldNote();
        taunting = true;
        dialogue.BeginTheftDialogue("I will steal this thaaaaaaank youuu ha ha ha", "Noooo, my noote!");
    }

    private Vector3 ThiefHandPosition()
    {
        Bounds bounds = thief.bounds;
        float direction = thief.flipX ? -1f : 1f;
        return bounds.center + new Vector3(bounds.size.x * scrollHandOffset.x * direction,
            bounds.size.y * scrollHandOffset.y, -0.01f);
    }

    private void LateUpdate()
    {
        if (taunting || escaping) UpdateHeldNote();
    }

    private void UpdateHeldNote()
    {
        if (displayedNote == null) return;
        displayedNote.transform.SetPositionAndRotation(ThiefHandPosition(),
            Quaternion.Euler(0f, 0f, thief.flipX ? 28f : -28f));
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
        thief.transform.localRotation = thiefRestRotation;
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
