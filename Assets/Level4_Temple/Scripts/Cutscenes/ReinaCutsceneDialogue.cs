using System.Collections;
using OneLastTime.Systems;
using UnityEngine;
using UnityEngine.Playables;

public class ReinaCutsceneDialogue : MonoBehaviour
{
    [SerializeField, TextArea] string[] lines;
    [SerializeField] AudioClip[] voices;
    [SerializeField] GameObject nameReveal;
    [SerializeField] AudioClip nameVoice;
    [SerializeField] GameObject memoryArtwork;
    [SerializeField] GameObject skipButton;
    [SerializeField] SpriteRenderer reinaActor;
    [SerializeField] AnimationClip armedIdle;
    [SerializeField] AnimationClip sheathedIdle;

    RyuDialoguePanel ryuDialogue;
    ReinaDialoguePanel reinaDialogue;
    PlayableDirector director;
    AudioSource voiceSource;
    int lineIndex, lastLine;
    bool showing, skipped;
    AnimationClip speakingIdle;
    float speakingIdleStart;

    void Awake()
    {
        director = GetComponent<PlayableDirector>();
        voiceSource = gameObject.AddComponent<AudioSource>();
        voiceSource.playOnAwake = false;
    }

    void Start()
    {
        ryuDialogue = FindObjectOfType<RyuDialoguePanel>();
        reinaDialogue = FindObjectOfType<ReinaDialoguePanel>();
    }

    public void RevealName()
    {
        nameReveal.SetActive(true);
        if (nameVoice)
            StartCoroutine(PlayNameVoice());
    }

    IEnumerator PlayNameVoice()
    {
        director.Pause();
        AudioManager.PlayDialogue(nameVoice, voiceSource);
        yield return new WaitForSecondsRealtime(nameVoice.length + 0.25f);
        director.Resume();
    }

    public void BeginDialogue() => PlayThroughLine(lines.Length);

    public void PlayThroughLine(int lineNumber)
    {
        if (skipped || showing || lineNumber <= lineIndex)
            return;

        director.Pause();
        showing = true;
        lastLine = Mathf.Clamp(lineNumber, 1, lines.Length);
        ShowLine();
    }

    void Update()
    {
        if (showing && Time.timeScale > 0f &&
            (RyuDialoguePanel.AdvancePressed || Input.GetKeyDown(KeyCode.KeypadEnter)))
            Continue();
    }

    public void Continue()
    {
        if (!showing)
            return;

        voiceSource.Stop();
        HideDialogue();
        if (++lineIndex < lastLine)
        {
            ShowLine();
            return;
        }

        showing = false;
        director.Resume();
    }

    void LateUpdate()
    {
        // Dialogue pauses the Timeline so the player can advance at their own pace.
        if (showing && speakingIdle && reinaActor && Time.timeScale > 0f)
            speakingIdle.SampleAnimation(reinaActor.gameObject, Mathf.Repeat(Time.time - speakingIdleStart, speakingIdle.length));
    }

    public void Skip()
    {
        if (skipped)
            return;

        skipped = true;
        showing = false;
        StopAllCoroutines();
        voiceSource.Stop();
        HideDialogue();
        nameReveal.SetActive(false);
        memoryArtwork.SetActive(false);
        skipButton.SetActive(false);
        director.Stop();
    }

    void ShowLine()
    {
        string line = lines[lineIndex];
        AudioClip voice = voices != null && lineIndex < voices.Length ? voices[lineIndex] : null;
        string text = line.Substring(line.IndexOf(':') + 1).TrimStart();
        if (line.StartsWith("Ryu:"))
        {
            speakingIdle = null;
            ryuDialogue.Show(text, true, voice, voiceSource);
        }
        else
        {
            speakingIdle = lineIndex < 10 ? armedIdle : sheathedIdle;
            speakingIdleStart = Time.time;
            reinaDialogue.Show(text, voice: voice, waitForAdvance: true, voiceSource: voiceSource);
        }
    }

    void HideDialogue()
    {
        if (ryuDialogue)
            ryuDialogue.Hide();
        if (reinaDialogue)
            reinaDialogue.Hide();
    }

    void OnDisable() => HideDialogue();
}
