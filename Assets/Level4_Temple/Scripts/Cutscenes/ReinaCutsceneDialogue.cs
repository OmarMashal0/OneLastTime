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

    PlayableDirector director;
    int lineIndex;
    int lastLine;
    Coroutine typing;
    bool showing;

    void Start()
    {
        director = GetComponent<PlayableDirector>();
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

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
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
        if (lines[lineIndex].Length == 0)
        {
            caption.text = "";
            return;
        }

        AudioManager.Play(Sfx.DialogueCue);
        typing = StartCoroutine(TypeDialogue());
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