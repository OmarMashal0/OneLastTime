using OneLastTime.Systems;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Playables;

public class ReinaCutsceneDialogue : MonoBehaviour
{
    [Header("Dialogue")]
    [SerializeField] TMP_Text caption;
    [SerializeField, TextArea] string[] lines;
    [SerializeField] AudioClip[] voices;
    [SerializeField] GameObject nameReveal;
    [SerializeField] AudioClip nameVoice;
    [SerializeField] float charactersPerSecond = 35f;

    RyuDialoguePanel ryuDialogue;
    bool showingRyu, showingReina;
    ReinaDialoguePanel reinaDialogue;
    PlayableDirector director;
    int lineIndex;
    int lastLine;
    Coroutine typing;
    bool showing;
    float voiceEndsAt;

    public void RevealName()
    {
        nameReveal.SetActive(true);
        if (nameVoice)
            StartCoroutine(PlayNameVoice());
    }

    IEnumerator PlayNameVoice()
    {
        director.Pause();
        AudioManager.Play(nameVoice);
        yield return new WaitForSecondsRealtime(nameVoice.length + 0.25f);
        director.Resume();
    }

    void Start()
    {
        director = GetComponent<PlayableDirector>();
        ryuDialogue = FindObjectOfType<RyuDialoguePanel>();
        reinaDialogue = FindObjectOfType<ReinaDialoguePanel>();
    }

    public void BeginDialogue()
    {
        PlayThroughLine(lines.Length);
    }

    public void PlayThroughLine(int lineNumber)
    {
        if (showing || lineIndex >= lines.Length || lineNumber <= lineIndex)
            return;

        director.Pause();
        if (nameReveal)
            nameReveal.SetActive(false);
        showing = true;
        caption.enabled = true;
        lastLine = Mathf.Clamp(lineNumber, 1, lines.Length);
        ShowLine();
    }

    void Update()
    {
        if (!showing || Time.timeScale == 0f)
            return;

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || ((showingRyu || showingReina) && RyuDialoguePanel.AdvancePressed))
            Continue();
    }

    public void Continue()
    {
        if (Time.unscaledTime < voiceEndsAt)
            return;
        if (!showing)
            return;

        if (typing != null)
        {
            StopCoroutine(typing);
            typing = null;
            caption.text = lines[lineIndex];
            return;
        }

        if (showingRyu)
            ryuDialogue.Hide();
        if (showingReina)
            reinaDialogue.Hide();
        showingRyu = showingReina = false;
        lineIndex++;
        if (lineIndex < lastLine)
        {
            ShowLine();
            return;
        }

        showing = false;
        caption.enabled = false;
        director.Resume();
    }

    void ShowLine()
    {
        showingRyu = ryuDialogue && lines[lineIndex].StartsWith("Ryu:");
        string line = lines[lineIndex];
        AudioClip voice = voices != null && lineIndex < voices.Length ? voices[lineIndex] : null;
        voiceEndsAt = Time.unscaledTime + (voice ? voice.length : 0f);
        showingReina = reinaDialogue && (line.StartsWith("Reina:") || line.StartsWith("Samurai-lady:"));
        caption.enabled = !showingRyu && !showingReina;
        if (showingReina)
        {
            reinaDialogue.Show(line.Substring(line.IndexOf(':') + 1).TrimStart(), voice: voice, waitForAdvance: true);
            return;
        }
        if (showingRyu)
        {
            ryuDialogue.Show(line.Substring(4).TrimStart(), true, voice);
            return;
        }
        if (lines[lineIndex].Length == 0)
        {
            caption.text = "";
            return;
        }

        AudioManager.Play(Sfx.DialogueCue);
        typing = StartCoroutine(TypeDialogue());
    }

    void OnDisable()
    {
        if (showingReina && reinaDialogue)
            reinaDialogue.Hide();
        if (showingRyu && ryuDialogue)
            ryuDialogue.Hide();
    }

    IEnumerator TypeDialogue()
    {
        caption.text = "";
        WaitForSeconds letterDelay = new WaitForSeconds(1f / charactersPerSecond);

        foreach (char letter in lines[lineIndex])
        {
            caption.text += letter;
            yield return letterDelay;
        }

        typing = null;
    }
}
