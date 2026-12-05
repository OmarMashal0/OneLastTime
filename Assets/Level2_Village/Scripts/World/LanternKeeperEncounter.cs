using System.Collections;
using UnityEngine;
using NoticeboardRunes;

public sealed class LanternKeeperEncounter : MonoBehaviour
{
    [SerializeField] private NoteThief theft;
    [SerializeField] private VillagePlayerController player;
    [SerializeField] private DialogueManager dialogue;
    [SerializeField] private SpriteRenderer keeper;
    [SerializeField] private SpriteRenderer thief;
    [SerializeField] private Collider2D ground;
    [SerializeField] private Sprite[] kick;
    [SerializeField] private Sprite[] hurt;
    [SerializeField] private GameObject talkTrigger;
    private static bool caught;
    private bool playing;
    private bool resting;
    private float restTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => caught = false;

    private void Start()
    {
        if (caught) Rest();
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (caught || playing || !theft.Escaped || !dialogue.CanSpeak ||
            other.attachedRigidbody == null || other.attachedRigidbody.gameObject != player.gameObject)
            return;
        StartCoroutine(KickThief());
    }

    private IEnumerator KickThief()
    {
        playing = true;
        dialogue.CinematicLock = true;
        player.SetMovementLocked(true);
        Animator idle = keeper.GetComponent<Animator>();
        idle.enabled = false;
        thief.enabled = true;
        thief.flipX = false;
        thief.sprite = hurt[0];
        float elapsed = 0f;
        while (elapsed < 0.95f)
        {
            float recoil = Mathf.Clamp01((elapsed - 0.27f) / 0.35f);
            keeper.sprite = kick[elapsed < 0.27f ? 0 : elapsed < 0.46f ? 1 : elapsed < 0.66f ? 2 : 3];
            thief.sprite = hurt[recoil < 0.85f ? 0 : 1];
            PlaceThief(Mathf.Lerp(0.8f, 1.72f, Mathf.SmoothStep(0f, 1f, recoil)), Mathf.Sin(recoil * Mathf.PI) * 0.45f);
            elapsed += Time.deltaTime;
            yield return null;
        }
        caught = true;
        Rest();
        ReleaseActors();
    }

    private void Rest()
    {
        talkTrigger.SetActive(!ScrollHotbar.NoteIdentified);
        resting = true;
        thief.enabled = true;
        thief.flipX = false;
        thief.sprite = hurt[1];
        PlaceThief(1.72f, 0f);
    }

    public void ReturnNote() => ScrollHotbar.ReturnTokyoNote();

    private void Update()
    {
        if (!resting) return;
        restTime += Time.deltaTime;
        int beat = (int)(restTime * 4f) % 4;
        thief.sprite = hurt[beat == 3 ? 2 : beat + 1];
    }

    private void PlaceThief(float offset, float lift)
    {
        thief.transform.position = new Vector3(keeper.transform.position.x + offset,
            ground.bounds.max.y + lift, keeper.transform.position.z);
    }

    private void ReleaseActors()
    {
        if (!playing) return;
        keeper.GetComponent<Animator>().enabled = true;
        player.SetMovementLocked(false);
        dialogue.CinematicLock = false;
        playing = false;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        ReleaseActors();
    }
}
