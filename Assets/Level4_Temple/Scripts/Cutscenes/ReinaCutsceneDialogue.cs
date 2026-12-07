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
    [SerializeField] float charactersPerSecond = 35f;

    RyuDialoguePanel ryuDialogue;
    bool showingRyu, showingReina;
    ReinaDialoguePanel reinaDialogue;
    PlayableDirector director;
    int lineIndex;
    int lastLine;
    Coroutine typing;
    bool showing;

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
        showingReina = reinaDialogue && (line.StartsWith("Reina:") || line.StartsWith("Samurai-lady:"));
        caption.enabled = !showingRyu && !showingReina;
        if (showingReina)
        {
            reinaDialogue.Show(line.Substring(line.IndexOf(':') + 1).TrimStart());
            return;
        }
        if (showingRyu)
        {
            ryuDialogue.Show(lines[lineIndex].Substring(4).TrimStart(), true);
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