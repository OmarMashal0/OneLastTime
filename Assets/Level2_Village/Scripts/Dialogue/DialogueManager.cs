using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DialogueManager : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private GameObject samuraiPanel;
    [SerializeField] private TMP_Text samuraiLine;
    [SerializeField] private GameObject villagerPanel;
    [SerializeField] private TMP_Text villagerLine;
    [SerializeField] private AudioSource talkingEffect;
    [SerializeField] private RawImage interactPrompt;
    [SerializeField] private GameObject continueHint;
    [SerializeField, Min(0.001f)] private float typingDelay = 0.02f;
    private bool playerNearby;
    private NPCDialogue speaker;
    private bool villagerFirst;
    private bool samuraiMonologue;
    private string samuraiLineBeforeMonologue;
    private string villagerLineBeforeTheft;
    private bool thiefSpeaking;
    private Sprite villagerPortrait;
    [SerializeField] private Sprite thiefDialoguePanel;
    [SerializeField] private Cam_Follow villageCamera;
    public bool CinematicLock { get; set; }
    public bool CanSpeak => isActiveAndEnabled && activeLabel == null && !CinematicLock;

    public void BeginTheftDialogue(string taunt, string response)
    {
        samuraiMonologue = true;
        interactPrompt.gameObject.SetActive(false);
        movement = player.GetComponent<VillagePlayerController>();
        movement.SetMovementLocked(true);
        samuraiLineBeforeMonologue = samuraiLine.text;
        samuraiLine.text = response;
        villagerLineBeforeTheft = villagerLine.text;
        villagerLine.text = taunt;
        var panel = villagerPanel.GetComponent<Image>();
        villagerPortrait = panel.sprite;
        villagerPanel.GetComponent<DialoguePanelAnimation>().enabled = false;
        panel.sprite = thiefDialoguePanel;
        thiefSpeaking = true;
        ShowSpeaker(true);
    }
    private VillagePlayerController movement;
    private TMP_Text activeLabel;
    private string fullLine;
    private Coroutine typing;
    private int lineIndex;
    private int lastInputFrame = -1;
    private float promptTime;

    public void EnterRange(NPCDialogue npc, string question, string warning, RawImage prompt, Sprite[] frames, bool npcFirst)
    {
        if (!isActiveAndEnabled || npc.Completed || activeLabel != null)
            return;

        {
            interactPrompt.gameObject.SetActive(false);
            interactPrompt = prompt;
            speaker = npc;
            villagerFirst = npcFirst;
            villagerPanel.GetComponent<DialoguePanelAnimation>().SetFrames(frames);
            samuraiLine.text = question;
            villagerLine.text = warning;
        }
        playerNearby = true;
        interactPrompt.gameObject.SetActive(activeLabel == null);
    }

    public void ExitRange(NPCDialogue npc)
    {
        if (speaker != npc) return;
        playerNearby = false;
        interactPrompt.gameObject.SetActive(false);
        promptTime = 0f;
    }

    private void Update()
    {
        if (interactPrompt.gameObject.activeSelf)
        {
            promptTime = Mathf.Repeat(promptTime + Time.unscaledDeltaTime, 2f);
            int frame = (int)(promptTime * 24f);
            interactPrompt.uvRect = new Rect(frame % 8 / 8f, (5 - frame / 8) / 6f, 1f / 8f, 1f / 6f);
        }

        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F) ||
            (activeLabel != null && Input.GetKeyDown(KeyCode.Space)))
            Interact();
    }

    public void Interact()
    {
        if (CinematicLock || !isActiveAndEnabled || (!samuraiMonologue && (speaker == null || speaker.Completed)) || lastInputFrame == Time.frameCount)
            return;
        lastInputFrame = Time.frameCount;

        if (activeLabel == null)
        {
            if (!playerNearby)
                return;

            interactPrompt.gameObject.SetActive(false);
            movement = player.GetComponent<VillagePlayerController>();
            if (movement != null) movement.SetMovementLocked(true);
            lineIndex = 0;
            ShowSpeaker(villagerFirst);
            return;
        }

        if (typing != null)
        {
            FinishTyping();
            return;
        }

        if (samuraiMonologue)
        {
            if (thiefSpeaking)
            {
                RestoreThiefPanel();
                ShowSpeaker(false);
                return;
            }
            CloseDialogue();
            return;
        }

        if (lineIndex + 1 < speaker.LineCount)
        {
            activeLabel.transform.parent.gameObject.SetActive(false);
            lineIndex++;
            if (lineIndex == 1)
            {
                ShowSpeaker(!villagerFirst);
            }
            else
            {
                NPCDialogue.Line next = speaker.FollowingLine(lineIndex);
                TMP_Text label = next.villagerSpeaks ? villagerLine : samuraiLine;
                label.text = next.text;
                ShowSpeaker(next.villagerSpeaks);
            }
            return;
        }

        speaker.Complete();
        CloseDialogue();
    }

    private void ShowSpeaker(bool npc)
    {
        ShowLine(npc ? villagerPanel : samuraiPanel, npc ? villagerLine : samuraiLine);
    }

    private void ShowLine(GameObject panel, TMP_Text label)
    {
        if (villageCamera != null) villageCamera.FrameDialogue(true);
        activeLabel = label;
        fullLine = label.text;
        panel.SetActive(true);
        continueHint.SetActive(true);
        if (fullLine.Length == 0)
            return;

        label.maxVisibleCharacters = 0;
        talkingEffect.Play();
        typing = StartCoroutine(TypeLine());
    }

    private IEnumerator TypeLine()
    {
        activeLabel.ForceMeshUpdate();
        int length = activeLabel.textInfo.characterCount;
        var delay = new WaitForSecondsRealtime(typingDelay);
        for (int visible = 1; visible <= length; visible++)
        {
            yield return delay;
            activeLabel.maxVisibleCharacters = visible;
        }

        activeLabel.maxVisibleCharacters = int.MaxValue;
        typing = null;
        talkingEffect.Stop();
    }

    private void FinishTyping()
    {
        StopCoroutine(typing);
        typing = null;
        activeLabel.maxVisibleCharacters = int.MaxValue;
        talkingEffect.Stop();
    }

    private void RestoreThiefPanel()
    {
        if (!thiefSpeaking) return;
        villagerPanel.SetActive(false);
        villagerLine.text = villagerLineBeforeTheft;
        var panel = villagerPanel.GetComponent<Image>();
        panel.sprite = villagerPortrait;
        villagerPanel.GetComponent<DialoguePanelAnimation>().enabled = true;
        thiefSpeaking = false;
    }

    private void CloseDialogue()
    {
        if (typing != null)
            FinishTyping();
        RestoreThiefPanel();
        samuraiPanel.SetActive(false);
        villagerPanel.SetActive(false);
        continueHint.SetActive(false);
        if (samuraiMonologue)
        {
            samuraiLine.text = samuraiLineBeforeMonologue;
            if (playerNearby && speaker != null && !speaker.Completed)
                interactPrompt.gameObject.SetActive(true);
            samuraiMonologue = false;
        }
        if (villageCamera != null) villageCamera.FrameDialogue(false);
        activeLabel = null;
        if (movement != null) movement.SetMovementLocked(false);
        movement = null;
    }

    private void OnDisable()
    {
        if (interactPrompt != null)
            interactPrompt.gameObject.SetActive(false);
        if (activeLabel != null)
            CloseDialogue();
    }
}
